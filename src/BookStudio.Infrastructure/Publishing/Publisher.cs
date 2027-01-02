using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>Schedules approved books into publishing slots that never pass a store's weekly cap, and
/// works through due slots: Etsy drafts are created through the API; KDP gets an upload pack for the owner.</summary>
public sealed class Publisher(
    BookStudioDbContext db,
    IOptions<StoreRulesOptions> stores,
    IEnumerable<IStoreClient> clients,
    IFileStore files,
    TimeProvider clock,
    ILogger<Publisher> logger)
{
    /// <summary>Gives each of the book's listings a slot. Only books that passed all three gates (status Queued) are scheduled.</summary>
    /// <param name="bookId">The book.</param>
    /// <param name="goesLive">The stores where the owner's Gate 3 approval said the listing goes live by itself.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task ScheduleAsync(Guid bookId, IReadOnlyCollection<Store>? goesLive = null, CancellationToken cancellationToken = default)
    {
        var book = await db.Books.Include(b => b.Listings).Include(b => b.Approvals).FirstAsync(b => b.Id == bookId, cancellationToken);
        if (book.Status != BookStatus.Queued || !book.HasPassedAllGates())
        {
            throw new InvalidOperationException("Only books approved at all three gates can be scheduled.");
        }

        var listingIds = book.Listings.Select(l => l.Id).ToList();
        var alreadyScheduled = await db.PublishJobs.Where(j => listingIds.Contains(j.ListingId) && j.Status != PublishJobStatus.Cancelled)
            .Select(j => j.ListingId).ToListAsync(cancellationToken);
        var now = clock.GetUtcNow();

        // Slots given out in this call aren't saved yet, so they are added to what the database already holds.
        var planned = new List<(Store Store, BookFormat Format, DateTimeOffset Slot)>();
        foreach (var listing in book.Listings.Where(l => !alreadyScheduled.Contains(l.Id)))
        {
            var rule = stores.Value.For(listing.Store);
            if (!rule.Offers(listing.Format))
            {
                continue; // An older listing for a format the app has no file for (Kindle).
            }

            var taken = await TakenSlotsAsync(listing.Store, listing.Format, cancellationToken);
            taken.AddRange(planned.Where(p => p.Store == listing.Store && p.Format == listing.Format).Select(p => p.Slot));
            var slot = PublishScheduler.NextSlot(rule, listing.Format, now, taken);
            db.PublishJobs.Add(new PublishJob { ListingId = listing.Id, ScheduledFor = slot, CreatedAt = now, AutoRelease = goesLive?.Contains(listing.Store) == true });
            planned.Add((listing.Store, listing.Format, slot));
            await CountQuotaAsync(rule, listing.Format, slot, taken, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Gives one more listing of an already approved book its slot (see <see cref="SellOnGumroad"/>). The caller
    /// saves, together with the listing and the owner's approval of it.</summary>
    public async Task ScheduleOneAsync(Listing listing, bool goesLive, CancellationToken cancellationToken = default)
    {
        var rule = stores.Value.For(listing.Store);
        var now = clock.GetUtcNow();
        var taken = await TakenSlotsAsync(listing.Store, listing.Format, cancellationToken);
        var slot = PublishScheduler.NextSlot(rule, listing.Format, now, taken);
        db.PublishJobs.Add(new PublishJob { ListingId = listing.Id, ScheduledFor = slot, CreatedAt = now, AutoRelease = goesLive });
        await CountQuotaAsync(rule, listing.Format, slot, taken, cancellationToken);
    }

    /// <summary>After an updated book is approved again: slots that passed meanwhile move to the next free one, and the book goes
    /// back to where its stores already are. A store that has the book keeps its earlier files until the owner replaces them.</summary>
    public async Task SettleUpdateAsync(Guid bookId, BookStatus before, IReadOnlyCollection<Store> goesLive, CancellationToken cancellationToken = default)
    {
        var book = await db.Books.FirstAsync(b => b.Id == bookId, cancellationToken);
        var jobs = await JobsOfAsync(bookId, cancellationToken);
        foreach (var job in jobs.Where(j => j.Status == PublishJobStatus.Scheduled))
        {
            // Gate 3 showed the owner what happens on each store now, so that is what counts.
            job.AutoRelease = goesLive.Contains(job.Listing!.Store);
        }

        foreach (var job in jobs.Where(j => j.Status == PublishJobStatus.InProgress))
        {
            job.StepsDone = null; // The pack has new files, so its steps start again.
        }

        await MoveMissedSlotsAsync(bookId, cancellationToken);
        if (jobs.Any(j => j.Status != PublishJobStatus.Scheduled))
        {
            book.MoveTo(BookStatus.Publishing);
            await MoveToReviewIfAllSubmittedAsync(book, cancellationToken);
            if (before == BookStatus.Live && book.Status == BookStatus.InStoreReview)
            {
                book.MoveTo(BookStatus.Live);
            }

            var atStores = jobs.Where(j => j.Status is PublishJobStatus.Submitted or PublishJobStatus.Live).Select(j => StoreName(j.Listing!.Store)).Distinct().ToList();
            if (atStores.Count > 0)
            {
                book.StatusNote = $"The new files are ready. {string.Join(" and ", atStores)} still {(atStores.Count == 1 ? "has" : "have")} the earlier ones: open the book there and upload the new files.";
                db.Alerts.Add(new Alert { Level = AlertLevel.Info, BookId = book.Id, At = clock.GetUtcNow(), Message = $"{book.Title}: {book.StatusNote}" });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Gives a book's slots that passed while it was open for an update the next free ones, so a store's weekly cap holds.</summary>
    public async Task MoveMissedSlotsAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        foreach (var job in (await JobsOfAsync(bookId, cancellationToken)).Where(j => j.Status == PublishJobStatus.Scheduled && j.HeldAt is null && j.ScheduledFor < now))
        {
            await RescheduleAsync(job, job.Listing!, now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A store upload of this book that began but isn't finished: the files must not change under it.</summary>
    public async Task<bool> IsUploadingAsync(Guid bookId, CancellationToken cancellationToken = default) =>
        (await JobsOfAsync(bookId, cancellationToken)).Any(j => j is { Status: PublishJobStatus.Scheduled, StoreId: not null });

    private Task<List<PublishJob>> JobsOfAsync(Guid bookId, CancellationToken cancellationToken) =>
        db.PublishJobs.Include(j => j.Listing).Where(j => j.Listing!.BookId == bookId && j.Status != PublishJobStatus.Cancelled).ToListAsync(cancellationToken);

    /// <summary>The first time one more new title fits under the store's weekly cap.</summary>
    public async Task<DateTimeOffset> NextFreeSlotAsync(Store store, BookFormat format, CancellationToken cancellationToken = default) =>
        PublishScheduler.NextSlot(stores.Value.For(store), format, clock.GetUtcNow(), await TakenSlotsAsync(store, format, cancellationToken));

    /// <summary>Runs every slot that is due. Called every 15 minutes by the worker.</summary>
    public async Task RunDueAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var due = await db.PublishJobs.Include(j => j.Listing)
            .Where(j => j.Status == PublishJobStatus.Scheduled && j.ScheduledFor <= now && j.HeldAt == null)
            .OrderBy(j => j.ScheduledFor)
            .ToListAsync(cancellationToken);

        foreach (var job in due)
        {
            var listing = job.Listing!;
            var book = await db.Books.Include(b => b.Versions).FirstAsync(b => b.Id == listing.BookId, cancellationToken);
            if (book.ArchivedAt is not null)
            {
                continue; // Deleted after this round began.
            }

            if (book.UpdatingFrom is not null)
            {
                continue; // Open for an update: the slot waits until the owner has approved the book again.
            }

            if (book.Status == BookStatus.Queued)
            {
                book.MoveTo(BookStatus.Publishing);
            }

            job.Attempts++;
            var client = clients.FirstOrDefault(c => c.Store == listing.Store);
            if (client is null)
            {
                // No API (KDP): the upload pack is ready; the owner pastes it into the store and marks it submitted.
                job.Status = PublishJobStatus.InProgress;
                db.Alerts.Add(new Alert { Level = AlertLevel.Info, BookId = book.Id, At = now, Message = $"Ready for {StoreName(listing.Store)}: {book.Title}" });
                await db.SaveChangesAsync(cancellationToken);
                continue;
            }

            try
            {
                var version = book.CurrentVersion;
                var pdf = version?.PrintablePdfPath is { } p && files.Exists(p) ? await files.ReadAsync(p, cancellationToken) : null;
                // The other paper sizes (A4) go up as extra digital files on the same listing.
                var extra = new List<(byte[] Pdf, string Name)>();
                foreach (var size in PrintableSize.All.Where(s => s != PrintableSize.Letter))
                {
                    if (version?.PrintablePdfPath is { } letter && BookFiles.PrintableBeside(letter, size) is var sp && files.Exists(sp))
                    {
                        extra.Add((await files.ReadAsync(sp, cancellationToken), $"{PublishingPackage.Slug(book.Title)}-{size.Key}.pdf"));
                    }
                }

                var coverPath = version is null ? null : BookFiles.FrontCover(book.Id, version.Number);
                var cover = coverPath is not null && files.Exists(coverPath) ? await files.ReadAsync(coverPath, cancellationToken) : null;
                var fileName = $"{PublishingPackage.Slug(book.Title)}-letter.pdf";
                var previews = version is null ? [] : await files.ReadPreviewsAsync(book.Id, version.Number, cancellationToken);
                EnsureFits(stores.Value.For(listing.Store), pdf is null ? extra : [(pdf, fileName), .. extra]);
                var draft = await client.CreateDraftAsync(
                    listing,
                    new ListingFiles(pdf, fileName, cover) { ExtraPdfs = extra, Previews = previews },
                    job.StoreId,
                    async id =>
                    {
                        // Saved before the uploads: a later try finishes this listing instead of making another.
                        job.StoreId = id;
                        listing.StoreListingId = id;
                        await db.SaveChangesAsync(cancellationToken);
                    },
                    new UploadProgress(job.StepsDone, async done =>
                    {
                        job.StepsDone = done;
                        await db.SaveChangesAsync(cancellationToken);
                    }),
                    cancellationToken);
                var store = StoreName(listing.Store);
                if (!draft.Live && job.AutoRelease)
                {
                    // Tried again and then reported, so an approved release isn't lost behind a pretend draft.
                    throw new InvalidOperationException($"{store} isn't connected. Connect it again in Settings → {store}.");
                }

                var storeId = draft.StoreId;
                job.StoreId = storeId;
                listing.StoreListingId = storeId;
                if (job.AutoRelease)
                {
                    if (await db.PublishJobs.AsNoTracking().Where(j => j.Id == job.Id).Select(j => j.HeldAt).FirstAsync(cancellationToken) is not null)
                    {
                        // The owner pressed Hold while the files were going up: the draft waits, finished.
                        await db.SaveChangesAsync(cancellationToken);
                        continue;
                    }

                    var missing = Missing(listing, pdf, cover, previews);
                    if (missing.Count == 0)
                    {
                        listing.StoreUrl = await client.ReleaseAsync(storeId, cancellationToken) ?? listing.StoreUrl;
                        job.Status = PublishJobStatus.Live;
                        job.Error = null;
                        db.Alerts.Add(new Alert { Level = AlertLevel.Info, BookId = book.Id, At = now, Message = $"{book.Title} is live on {store}: {listing.StoreUrl}" });
                    }
                    else
                    {
                        job.Status = PublishJobStatus.Submitted;
                        job.AutoRelease = false;
                        job.Error = $"Left as a draft: {string.Join(", ", missing)} missing.";
                        db.Alerts.Add(new Alert { Level = AlertLevel.Warning, BookId = book.Id, At = now, Message = $"{book.Title} did not go live on {store}. {job.Error} Fix it in {store} and press Publish there." });
                    }

                    await MoveToReviewIfAllSubmittedAsync(book, cancellationToken);
                    await db.SaveChangesAsync(cancellationToken);
                    continue;
                }

                job.Status = PublishJobStatus.Submitted;
                job.Error = draft.Live ? null : $"{store} isn't connected yet, so no real draft was made.";
                db.Alerts.Add(new Alert
                {
                    Level = draft.Live ? AlertLevel.Info : AlertLevel.Warning,
                    BookId = book.Id,
                    At = now,
                    Message = draft.Live
                        ? $"{store} draft listing created for {book.Title}. Check it and press Publish in {store}."
                        : $"{store} isn't connected yet: no real draft was made for {book.Title}.",
                });
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or TaskCanceledException)
            {
                logger.LogWarning(ex, "Publishing {Store} listing {ListingId} failed", listing.Store, listing.Id);
                job.Error = ex.Message;
                if (job.Attempts >= 3)
                {
                    job.Status = PublishJobStatus.Failed;
                    await RecountQuotaAsync(listing.Store, listing.Format, job.Id, cancellationToken);
                    db.Alerts.Add(new Alert { Level = AlertLevel.Warning, BookId = book.Id, At = now, Message = $"{StoreName(listing.Store)} upload failed for {book.Title}: {ex.Message}" });
                }
                else
                {
                    await RescheduleAsync(job, listing, now.AddHours(1), cancellationToken);
                }
            }

            await MoveToReviewIfAllSubmittedAsync(book, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>Tries a failed upload again, in the first slot that stays within the store's weekly limit.</summary>
    public async Task RetryAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await db.PublishJobs.Include(j => j.Listing).FirstAsync(j => j.Id == jobId, cancellationToken);
        if (job.Status != PublishJobStatus.Failed)
        {
            throw new InvalidOperationException("Only a failed upload can be tried again.");
        }

        job.Status = PublishJobStatus.Scheduled;
        job.Attempts = 0;
        job.Error = null;
        await RescheduleAsync(job, job.Listing!, clock.GetUtcNow(), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>What a listing needs before it may go live: the AI statement (hard rule 4), what the buyer gets, and
    /// pictures that show it.</summary>
    private static List<string> Missing(Listing listing, byte[]? pdf, byte[]? cover, List<byte[]> previews)
    {
        var missing = new List<string>();
        if (!HasAiStatement(listing))
        {
            missing.Add("the AI statement in the description");
        }

        if (pdf is null)
        {
            missing.Add("the PDF");
        }

        if (cover is null)
        {
            missing.Add("the cover picture");
        }

        if (previews.Count == 0)
        {
            missing.Add("the page previews");
        }

        return missing;
    }

    /// <summary>Whether buyers can read the AI statement in the listing's description.</summary>
    public static bool HasAiStatement(Listing listing) =>
        !string.IsNullOrWhiteSpace(listing.AiDisclosure.Statement) && listing.Description.Contains(listing.AiDisclosure.Statement.Trim(), StringComparison.Ordinal);

    /// <summary>The page buyers see, or null when the store hasn't given one.</summary>
    public static string? ListingUrl(Listing listing) =>
        listing.StoreUrl ?? (listing is { Store: Store.Etsy, StoreListingId: { } id } ? EtsyClient.PageUrl(id) : null);

    /// <summary>Stops an automatic release before its slot. The slot stays counted in the week.</summary>
    public async Task HoldAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await db.PublishJobs.FirstAsync(j => j.Id == jobId, cancellationToken);
        if (job.Status != PublishJobStatus.Scheduled || !job.AutoRelease)
        {
            throw new InvalidOperationException("Only a release that hasn't happened yet can be put on hold.");
        }

        job.HeldAt ??= clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Lets a held release go on, in its own slot or, when that has passed, in the first free one.</summary>
    public async Task ReleaseHoldAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await db.PublishJobs.Include(j => j.Listing).FirstAsync(j => j.Id == jobId, cancellationToken);
        if (job.Status != PublishJobStatus.Scheduled || job.HeldAt is null)
        {
            throw new InvalidOperationException("This release isn't on hold.");
        }

        job.HeldAt = null;
        var now = clock.GetUtcNow();
        if (job.ScheduledFor < now)
        {
            await RescheduleAsync(job, job.Listing!, now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Takes a listing that went live by itself off sale. It isn't deleted, and the other stores stay as they are.</summary>
    public async Task TakeOffAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await db.PublishJobs.Include(j => j.Listing).FirstAsync(j => j.Id == jobId, cancellationToken);
        if (job is not { Status: PublishJobStatus.Live, AutoRelease: true, HeldAt: null, StoreId: { } storeId }
            || clients.FirstOrDefault(c => c.Store == job.Listing!.Store) is not { } client)
        {
            throw new InvalidOperationException("Only a listing the app put on sale can be taken off here.");
        }

        try
        {
            await client.TakeOffAsync(storeId, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException($"It is still on sale. {ex.Message}", ex);
        }

        job.HeldAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Moves a job to the first slot from <paramref name="earliest"/> that fits the store's weekly limit.</summary>
    private async Task RescheduleAsync(PublishJob job, Listing listing, DateTimeOffset earliest, CancellationToken cancellationToken)
    {
        var rule = stores.Value.For(listing.Store);
        var taken = await TakenSlotsAsync(listing.Store, listing.Format, cancellationToken, except: job.Id);
        job.ScheduledFor = PublishScheduler.NextSlot(rule, listing.Format, earliest, taken);
        await RecountQuotaAsync(listing.Store, listing.Format, job.Id, cancellationToken);
        if (rule.CapFor(listing.Format) is { } cap)
        {
            (await QuotaRowAsync(listing.Store, listing.Format, rule.WeekStart(job.ScheduledFor), cap, cancellationToken)).Used++;
        }
    }

    private static void EnsureFits(StoreRule rule, IEnumerable<(byte[] Pdf, string Name)> pdfs)
    {
        if (rule.MaxFileMegabytes > 0 && pdfs.FirstOrDefault(f => f.Pdf.Length > rule.MaxFileMegabytes * 1024L * 1024L) is { Name: { } name } big)
        {
            throw new InvalidOperationException($"{name} is {big.Pdf.Length / (1024 * 1024)} MB; {rule.Store} takes at most {rule.MaxFileMegabytes} MB a file.");
        }
    }

    /// <summary>The owner pasted the KDP pack and pressed Publish in KDP.</summary>
    public async Task MarkSubmittedAsync(Guid jobId, string? storeId, CancellationToken cancellationToken = default)
    {
        var job = await db.PublishJobs.Include(j => j.Listing).FirstAsync(j => j.Id == jobId, cancellationToken);
        if (job.Status is PublishJobStatus.Live or PublishJobStatus.Cancelled)
        {
            return;
        }

        if (job.ScheduledFor > clock.GetUtcNow())
        {
            throw new InvalidOperationException("This book's slot isn't open yet. Publishing now would go over the store's weekly limit.");
        }

        var book = await db.Books.FirstAsync(b => b.Id == job.Listing!.BookId, cancellationToken);
        if (book.Status == BookStatus.Queued)
        {
            book.MoveTo(BookStatus.Publishing);
        }

        job.Status = PublishJobStatus.Submitted;
        if (!string.IsNullOrWhiteSpace(storeId))
        {
            job.StoreId = storeId.Trim();
            job.Listing!.StoreListingId = storeId.Trim();
        }

        await MoveToReviewIfAllSubmittedAsync(book, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Ticks or unticks one step of the KDP page, so the owner can stop halfway and come back.</summary>
    public async Task SetStepAsync(Guid jobId, string step, bool done, CancellationToken cancellationToken = default)
    {
        if (!KdpSteps.All.Contains(step))
        {
            throw new ArgumentException($"There is no step \"{step}\".", nameof(step));
        }

        var job = await db.PublishJobs.FirstAsync(j => j.Id == jobId, cancellationToken);
        var ticked = KdpSteps.Done(job);
        job.StepsDone = string.Join(',', KdpSteps.All.Where(s => s == step ? done : ticked.Contains(s)));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Cancels a slot for a format the app doesn't sell on that store (older story books have a Kindle slot
    /// but no Kindle file). Its place in the weekly limit is free again and the book can move on.</summary>
    public async Task SkipAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await db.PublishJobs.Include(j => j.Listing).FirstAsync(j => j.Id == jobId, cancellationToken);
        var listing = job.Listing!;
        if (stores.Value.For(listing.Store).Offers(listing.Format))
        {
            throw new InvalidOperationException("Only a slot for a format the app can't make yet can be skipped.");
        }

        if (job.Status is PublishJobStatus.Submitted or PublishJobStatus.Live or PublishJobStatus.Cancelled)
        {
            return;
        }

        job.Status = PublishJobStatus.Cancelled;
        await RecountQuotaAsync(listing.Store, listing.Format, job.Id, cancellationToken);
        // Saved first: the check below reads the jobs' statuses from the database.
        await db.SaveChangesAsync(cancellationToken);
        var book = await db.Books.FirstAsync(b => b.Id == listing.BookId, cancellationToken);
        await MoveToReviewIfAllSubmittedAsync(book, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A deleted book gives up its slots, so other books can use them. What a store already has stays as it is.
    /// A release that goes live by itself is also put on hold: it stops an upload that is running now, and the owner lets
    /// it go again after bringing the book back.</summary>
    public async Task GiveUpSlotsAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var jobs = await db.PublishJobs.Include(j => j.Listing).Where(j => j.Listing!.BookId == bookId).ToListAsync(cancellationToken);
        if (jobs.Find(j => j is { Status: PublishJobStatus.Live, AutoRelease: true, HeldAt: null, StoreId: not null }) is { } onSale)
        {
            throw new InvalidOperationException($"This book is on sale on {StoreName(onSale.Listing!.Store)}. Take it off sale first, under Publishing on the book's page.");
        }

        foreach (var job in jobs.Where(j => j.Status is PublishJobStatus.Scheduled or PublishJobStatus.InProgress))
        {
            job.Status = PublishJobStatus.Cancelled;
            job.HeldAt = job.AutoRelease ? job.HeldAt ?? clock.GetUtcNow() : job.HeldAt;
            await RecountQuotaAsync(job.Listing!.Store, job.Listing.Format, job.Id, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>A book that came back from the archive gets new slots, the first free ones within each store's weekly limit.
    /// The same jobs are used again, so a draft that a store already has is finished instead of made twice.</summary>
    public async Task TakeSlotsAgainAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        foreach (var job in await db.PublishJobs.Include(j => j.Listing).Where(j => j.Listing!.BookId == bookId && j.Status == PublishJobStatus.Cancelled).ToListAsync(cancellationToken))
        {
            if (!stores.Value.For(job.Listing!.Store).Offers(job.Listing.Format))
            {
                continue; // Skipped by the owner: the app has no file for this format.
            }

            (job.Status, job.Attempts, job.Error) = (PublishJobStatus.Scheduled, 0, null);
            await RescheduleAsync(job, job.Listing, clock.GetUtcNow(), cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>The store accepted the book.</summary>
    public async Task MarkLiveAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await db.Books.Include(b => b.Listings).FirstAsync(b => b.Id == bookId, cancellationToken);
        book.MoveTo(BookStatus.Live);
        var ids = book.Listings.Select(l => l.Id).ToList();
        foreach (var job in await db.PublishJobs.Where(j => ids.Contains(j.ListingId) && j.Status == PublishJobStatus.Submitted).ToListAsync(cancellationToken))
        {
            job.Status = PublishJobStatus.Live;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task MoveToReviewIfAllSubmittedAsync(Book book, CancellationToken cancellationToken)
    {
        if (book.Status != BookStatus.Publishing)
        {
            return;
        }

        var listingIds = await db.Listings.Where(l => l.BookId == book.Id).Select(l => l.Id).ToListAsync(cancellationToken);
        var jobs = await db.PublishJobs.Where(j => listingIds.Contains(j.ListingId) && j.Status != PublishJobStatus.Cancelled).ToListAsync(cancellationToken);
        if (jobs.Count > 0 && jobs.All(j => j.Status is PublishJobStatus.Submitted or PublishJobStatus.Live))
        {
            book.MoveTo(BookStatus.InStoreReview);
        }
    }

    /// <summary>The slots that use up a store's cap: every job for that store and format except failed and
    /// cancelled ones, which never reached the store.</summary>
    private Task<List<DateTimeOffset>> TakenSlotsAsync(Store store, BookFormat format, CancellationToken cancellationToken, Guid? except = null) =>
        db.PublishJobs
            .Where(j => j.Id != except && j.Listing!.Store == store && j.Listing.Format == format && j.Status != PublishJobStatus.Cancelled && j.Status != PublishJobStatus.Failed)
            .Select(j => j.ScheduledFor)
            .ToListAsync(cancellationToken);

    /// <summary>Records the new slot against the week's cap. The count is worked out again from the jobs that
    /// use the cap (<paramref name="taken"/>), so a failed or cancelled upload never leaves the week looking full.</summary>
    private async Task CountQuotaAsync(StoreRule rule, BookFormat format, DateTimeOffset slot, IReadOnlyCollection<DateTimeOffset> taken, CancellationToken cancellationToken)
    {
        if (rule.CapFor(format) is not { } cap)
        {
            return;
        }

        var week = rule.WeekStart(slot);
        var used = taken.Count(t => rule.WeekStart(t) == week);
        if (used >= cap)
        {
            throw new InvalidOperationException($"{rule.Store} {format} cap of {cap} for the week of {week:d MMM} is already used.");
        }

        var quota = await QuotaRowAsync(rule.Store, format, week, cap, cancellationToken);
        quota.Used = used + 1;
        quota.Limit = cap;
    }

    /// <summary>After a job fails, every week's count for that store and format is worked out again, so the
    /// slot it held can be used. (A retry can move a job into a later week, so all rows are checked.)</summary>
    private async Task RecountQuotaAsync(Store store, BookFormat format, Guid failedJobId, CancellationToken cancellationToken)
    {
        var rule = stores.Value.For(store);
        var taken = await db.PublishJobs
            .Where(j => j.Id != failedJobId && j.Listing!.Store == store && j.Listing.Format == format && j.Status != PublishJobStatus.Cancelled && j.Status != PublishJobStatus.Failed)
            .Select(j => j.ScheduledFor)
            .ToListAsync(cancellationToken);
        var rows = await db.PlatformQuotas.Where(q => q.Store == store && q.Format == format).ToListAsync(cancellationToken);
        foreach (var quota in rows)
        {
            quota.Used = taken.Count(t => rule.WeekStart(t) == quota.WeekStart);
        }
    }

    private async Task<PlatformQuota> QuotaRowAsync(Store store, BookFormat format, DateTimeOffset week, int cap, CancellationToken cancellationToken)
    {
        var quota = db.PlatformQuotas.Local.FirstOrDefault(q => q.Store == store && q.Format == format && q.WeekStart == week)
            ?? await db.PlatformQuotas.FirstOrDefaultAsync(q => q.Store == store && q.Format == format && q.WeekStart == week, cancellationToken);
        if (quota is null)
        {
            quota = new PlatformQuota { Store = store, Format = format, WeekStart = week, Limit = cap };
            db.PlatformQuotas.Add(quota);
        }

        return quota;
    }

    public static string StoreName(Store store) => store switch
    {
        Store.Kdp => "KDP",
        Store.GooglePlay => "Google Play",
        _ => store.ToString(),
    };
}
