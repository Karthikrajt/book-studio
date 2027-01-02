using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Listings;
using BookStudio.Infrastructure.Settings;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>Adds Gumroad to a book that already passed all three gates. The owner sees the listing and approves it, as at
/// Gate 3; the book's other listings and its status stay as they are.</summary>
public sealed class SellOnGumroad(
    BookStudioDbContext db,
    GumroadConnection gumroad,
    StoreRelease release,
    Publisher publisher,
    BookDefaultsStore defaults,
    IFileStore files,
    IOptions<StoreRulesOptions> stores,
    IBackgroundJobClient jobs,
    TimeProvider clock)
{
    private static readonly BookStatus[] Ready = [BookStatus.Queued, BookStatus.Publishing, BookStatus.InStoreReview, BookStatus.Live];

    /// <summary>Whether the book can be added now. The book needs its listings, approvals and versions loaded.</summary>
    public async Task<bool> CanAddAsync(Book book, CancellationToken cancellationToken = default) =>
        book.ArchivedAt is null && Ready.Contains(book.Status) && book.HasPassedAllGates()
        && book.Listings.All(l => l.Store != Store.Gumroad)
        && stores.Value.Rules.Any(r => r.Store == Store.Gumroad && r.Offers(BookFormat.PrintablePdf))
        && book.CurrentVersion?.PrintablePdfPath is { } pdf && files.Exists(pdf)
        && await gumroad.TokenAsync(cancellationToken) is not null;

    /// <summary>The listing to show the owner, from the words already approved for the other stores. Nothing is saved.</summary>
    public async Task<(Listing Listing, ReleasePlan Plan)?> PrepareAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (!await CanAddAsync(book, cancellationToken))
        {
            return null;
        }

        var settings = await defaults.GetAsync(cancellationToken);
        var source = book.Listings.OrderByDescending(l => l.Format == BookFormat.PrintablePdf).FirstOrDefault();
        var answers = source?.AiDisclosure ?? settings.Disclosure;
        var description = source?.Description ?? book.Title;
        if (source?.Format != BookFormat.PrintablePdf)
        {
            description += "\n\n" + settings.EtsyDownloadNote;
        }

        if (!description.Contains(answers.Statement.Trim(), StringComparison.Ordinal))
        {
            description += "\n\n" + answers.Statement;
        }

        var listing = new Listing
        {
            BookId = book.Id,
            Store = Store.Gumroad,
            Format = BookFormat.PrintablePdf,
            Title = book.Title,
            Subtitle = book.Subtitle,
            Description = description,
            Keywords = ListingBuilder.FitKeywords(source?.Keywords ?? [], stores.Value.For(Store.Gumroad).Listing),
            Categories = [.. source?.Categories ?? []],
            Price = settings.GumroadPrintablePriceUsd,
            AiDisclosure = new AiDisclosure { Text = answers.Text, Images = answers.Images, Translation = answers.Translation, Tools = answers.Tools, Statement = answers.Statement },
        };
        return (listing, await release.PlanAsync(book, Store.Gumroad, cancellationToken));
    }

    /// <summary>The owner approved the listing on the page. It gets the first free slot.</summary>
    /// <param name="bookId">The book.</param>
    /// <param name="description">The description as the owner left it.</param>
    /// <param name="tags">The tags as the owner left them.</param>
    /// <param name="price">The price in US dollars.</param>
    /// <param name="goesLive">Whether the page said that the book goes on sale by itself.</param>
    /// <param name="by">Who approves.</param>
    /// <param name="seconds">How long the page was open, for the record of the owner's edits.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task ApproveAsync(Guid bookId, string description, List<string> tags, decimal price, bool goesLive, string by, int seconds = 0, CancellationToken cancellationToken = default)
    {
        var (listing, plan) = await PrepareAsync(bookId, cancellationToken)
            ?? throw new InvalidOperationException("This book can't be added to Gumroad now. Go back to the book and look at its publishing list.");
        if (plan.GoesLive != goesLive)
        {
            throw new InvalidOperationException("What happens on Gumroad has changed since this page was opened. Open it again and check it before you approve.");
        }

        var version = await db.BookVersions.Where(v => v.BookId == bookId).OrderByDescending(v => v.Number).Select(v => v.Id).FirstAsync(cancellationToken);
        void Edit(string field, string before, string after)
        {
            if (before != after)
            {
                db.HumanEdits.Add(new HumanEdit { BookId = bookId, BookVersionId = version, Field = $"Gumroad {field}", Before = before, After = after, By = by, Seconds = seconds });
            }
        }

        Edit("description", listing.Description, description.Trim());
        Edit("tags", string.Join("\n", listing.Keywords), string.Join("\n", tags));
        listing.Description = description.Trim();
        listing.Keywords = tags;
        listing.Price = price;
        if (ListingRules.Problems(listing, stores.Value.For(Store.Gumroad)) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException(string.Join(" ", problems));
        }

        if (!Publisher.HasAiStatement(listing))
        {
            throw new InvalidOperationException($"Keep the AI statement in the description: \"{listing.AiDisclosure.Statement}\"");
        }

        db.Listings.Add(listing);
        db.Approvals.Add(new Approval
        {
            BookId = bookId, Gate = 3, Decision = ApprovalDecision.Approved, By = by, At = clock.GetUtcNow(),
            VersionNumber = await db.BookVersions.Where(v => v.Id == version).Select(v => v.Number).FirstAsync(cancellationToken),
            Note = goesLive ? "Gumroad added. Gumroad goes live by itself." : "Gumroad added, as a draft.",
        });
        await publisher.ScheduleOneAsync(listing, goesLive, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<Jobs.BookJobs>(j => j.PublishDue());
    }

    private Task<Book> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        db.Books.AsNoTracking().Include(b => b.Listings).Include(b => b.Approvals).Include(b => b.Versions).AsSplitQuery().FirstAsync(b => b.Id == id, cancellationToken);
}
