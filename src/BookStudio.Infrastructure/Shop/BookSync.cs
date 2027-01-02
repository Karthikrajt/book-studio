using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Shop;

/// <summary>Brings finished Book Studio books to the shop's admin, who decides which ones the shop sells. Book Studio is
/// only read. A book gets here only after the owner's approval at all three gates.</summary>
public sealed class BookSync(ShopDbContext db, BookStudioDbContext studio, IFileStore files, ShopImages images, ShopLog log, TimeProvider clock, ILogger<BookSync> logger)
{
    public static readonly IReadOnlyList<BookStatus> Finished = BookStatusRules.Finished;

    /// <summary>Looks at every finished book once. One book's trouble is written on that book and doesn't stop the rest.</summary>
    public async Task SyncAsync(CancellationToken cancellationToken = default)
    {
        var ids = await studio.Books.AsNoTracking().Where(b => Finished.Contains(b.Status)).Select(b => b.Id).ToListAsync(cancellationToken);
        ids = [.. ids.Union(await db.BookOffers.AsNoTracking().Select(o => o.BookId).ToListAsync(cancellationToken))];
        foreach (var id in ids)
        {
            try
            {
                await db.InTransactionAsync(() => OneAsync(id, cancellationToken), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Book {BookId} couldn't be brought to the shop", id);
                await db.BookOffers.Where(o => o.BookId == id).ExecuteUpdateAsync(s => s.SetProperty(o => o.SyncError, ShopDb.Short(ex.Message, 300)), cancellationToken);
            }
        }
    }

    private async Task OneAsync(Guid id, CancellationToken cancellationToken)
    {
        var book = await studio.Books.AsNoTracking().Include(b => b.Versions).Include(b => b.Approvals).FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        var ready = book is { ArchivedAt: null } && Finished.Contains(book.Status) && book.HasPassedAllGates();
        var offer = await db.BookOffers.FirstOrDefaultAsync(o => o.BookId == id, cancellationToken);
        if (offer is null)
        {
            if (!ready)
            {
                return;
            }

            offer = new BookOffer { BookId = id, FirstSeenAt = clock.GetUtcNow() };
            db.BookOffers.Add(offer);
            log.Notice("New book", $"“{book!.Title}” is finished in Book Studio. Decide whether the shop sells it.", "#/books");
        }

        if (book is { ArchivedAt: null, UpdatesFinishedBook: true })
        {
            // Open for an update: the shop goes on selling the version that passed all three gates, in its own saved file.
            (offer.BookStatus, offer.SyncError, offer.SyncedAt) = (book.Status.ToString(), null, clock.GetUtcNow());
            return;
        }

        var version = book?.CurrentVersion?.Number ?? offer.VersionNumber;
        if (offer.Decision == BookDecision.Approved && version > offer.ApprovedVersion && version > offer.VersionNumber)
        {
            log.Notice("Book changed", $"“{offer.Title}” has a newer version in Book Studio. The shop still sells the version you approved.", "#/books");
        }

        if (offer.Published && !ready)
        {
            // Off sale, but nothing is deleted: orders keep their own copy of what was bought.
            var stopped = offer.ProductId is { } product
                ? await db.Products.Where(p => p.Id == product && p.Status == ProductStatus.Active).ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, ProductStatus.Inactive).SetProperty(p => p.UpdatedAt, clock.GetUtcNow()), cancellationToken)
                : 0;
            log.Notice("Book no longer finished", $"“{offer.Title}” is {(book is null ? "gone from" : book.ArchivedAt is not null ? "in the archive of" : $"“{book.Status}” in")} Book Studio.{(stopped > 0 ? " The shop took it off sale." : "")}", "#/books");
        }

        offer.Published = ready;
        offer.BookStatus = book is { ArchivedAt: null } ? book.Status.ToString() : "Deleted";
        if (book is not null)
        {
            (offer.Title, offer.Subtitle, offer.BookType, offer.Language, offer.AgeRange, offer.VersionNumber) =
                (ShopDb.Short(book.Title, 300), book.Subtitle is null ? null : ShopDb.Short(book.Subtitle, 300), book.TypeLabel, book.Language, book.AgeRange, version);
        }

        (offer.SyncError, offer.SyncedAt) = (null, clock.GetUtcNow());
    }

    /// <summary>The admin wants the shop to sell this book: makes its product as a draft. The price and the go-ahead to
    /// sell come after that. A second approval finds the same product again.</summary>
    public async Task<Guid> ApproveAsync(Guid bookId, string by, CancellationToken cancellationToken = default)
    {
        var (offer, book, version) = await ReadyAsync(bookId, cancellationToken);
        var pictures = await PicturesAsync(book.Id, version.Number, cancellationToken);
        return await db.InTransactionAsync(async () =>
        {
            await LockAsync(bookId, cancellationToken);
            await db.Entry(offer).ReloadAsync(cancellationToken);
            var product = await db.Products.Include(p => p.Images).Include(p => p.Variants).FirstOrDefaultAsync(p => p.BookId == bookId, cancellationToken);
            if (product is null)
            {
                var text = ListingOf(book);
                product = new Product
                {
                    BookId = bookId, Name = ShopDb.Short(book.Title, 200), Type = TypeOf(book.Type), Status = ProductStatus.Draft,
                    Slug = await SlugAsync(book.Title, null, cancellationToken),
                    ShortDescription = ShopDb.Short(book.Subtitle, 300), Description = text?.Description ?? "",
                    CategoryId = await db.Categories.Where(c => c.Slug == "books").Select(c => c.Id).FirstAsync(cancellationToken),
                    Brand = "Dhi-Ruv’s Adventure", AgeRange = book.AgeRange, Language = book.Language, Theme = ShopDb.Short(book.Theme, 100),
                    CreatedAt = clock.GetUtcNow(),
                };
                db.Products.Add(product);
            }
            else if (product.Status == ProductStatus.Archived)
            {
                (product.Status, product.DeletedAt) = (ProductStatus.Draft, null);
            }

            Fill(product, book, version, pictures);
            (offer.Decision, offer.DecidedBy, offer.DecidedAt, offer.DecisionNote, offer.ProductId, offer.ApprovedVersion) =
                (BookDecision.Approved, by, clock.GetUtcNow(), null, product.Id, version.Number);
            log.Audit(by, "Book approved for the shop", book.Title, $"Version {version.Number}");
            await db.SaveChangesAsync(cancellationToken);
            return product.Id;
        }, cancellationToken);
    }

    public async Task RejectAsync(Guid bookId, string note, string by, CancellationToken cancellationToken = default)
    {
        var offer = await db.BookOffers.FirstOrDefaultAsync(o => o.BookId == bookId, cancellationToken) ?? throw new ShopRuleException("There is no such book.");
        await db.InTransactionAsync(async () =>
        {
            await LockAsync(bookId, cancellationToken);
            (offer.Decision, offer.DecidedBy, offer.DecidedAt, offer.DecisionNote) = (BookDecision.Rejected, by, clock.GetUtcNow(), ShopDb.Short(note, 300));
            await db.Products.Where(p => p.BookId == bookId && p.Status == ProductStatus.Active).ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, ProductStatus.Inactive), cancellationToken);
            log.Audit(by, "Book turned down for the shop", offer.Title, note);
        }, cancellationToken);
    }

    private Task LockAsync(Guid bookId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT 1 FROM shop.\"BookOffers\" WHERE \"BookId\" = {bookId} FOR UPDATE", cancellationToken);

    private async Task<(BookOffer Offer, Book Book, BookVersion Version)> ReadyAsync(Guid bookId, CancellationToken cancellationToken)
    {
        var offer = await db.BookOffers.FirstOrDefaultAsync(o => o.BookId == bookId, cancellationToken) ?? throw new ShopRuleException("There is no such book.");
        var book = await studio.Books.AsNoTracking().Include(b => b.Versions).Include(b => b.Approvals).Include(b => b.Listings).FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken);
        return book is { ArchivedAt: null, CurrentVersion: { } version } && Finished.Contains(book.Status) && book.HasPassedAllGates()
            ? (offer, book, version)
            : throw new ShopRuleException("This book isn't finished in Book Studio.");
    }

    // The file and the pictures of the approved version. The admin's own words and prices stay as they are.
    private void Fill(Product product, Book book, BookVersion version, List<string> pictures)
    {
        product.AiDisclosure = Disclosure(ListingOf(book)?.AiDisclosure);
        var a4 = BookFiles.Printable(book.Id, version.Number, PrintableSize.A4);
        var pdf = files.Exists(a4) ? a4 : version.PrintablePdfPath is { } letter && files.Exists(letter) ? letter : null;
        if (pdf is not null)
        {
            var variant = product.Variants.Find(v => v.IsDigital);
            if (variant is null)
            {
                variant = new ProductVariant { ProductId = product.Id, Name = "PDF to print", Sku = $"BK-{book.Id.ToString("N")[^10..].ToUpperInvariant()}-PDF", IsDigital = true };
                db.Variants.Add(variant);
            }

            variant.DigitalFile = pdf;
        }

        if (pictures.Count > 0)
        {
            var old = product.Images.Where(i => i.Alt.StartsWith(FromBook(product.Name, ""), StringComparison.Ordinal)).ToList();
            db.ProductImages.RemoveRange(old);
            db.ProductImages.AddRange(pictures.Select((name, i) => new ProductImage { ProductId = product.Id, Url = name, Sort = i, Alt = FromBook(product.Name, i == 0 ? "front cover" : $"inside page {i}") }));
        }

        product.UpdatedAt = clock.GetUtcNow();
    }

    private static string FromBook(string title, string what) => $"{title}: {what}";

    private async Task<List<string>> PicturesAsync(Guid bookId, int version, CancellationToken cancellationToken)
    {
        var names = new List<string>();
        if (files.Exists(BookFiles.FrontCover(bookId, version)))
        {
            names.Add(await images.SaveAsync(await files.ReadAsync(BookFiles.FrontCover(bookId, version), cancellationToken), cancellationToken));
        }

        foreach (var page in await files.ReadPreviewsAsync(bookId, version, cancellationToken))
        {
            names.Add(await images.SaveAsync(page, cancellationToken));
        }

        return names;
    }

    /// <summary>The words the owner approved at Gate 3, best the printable's.</summary>
    private static Listing? ListingOf(Book book) => book.Listings.OrderBy(l => l.Format == BookFormat.PrintablePdf ? 0 : 1).FirstOrDefault();

    private static string? Disclosure(AiDisclosure? ai) => ai is null ? null
        : ai.Statement.Length > 0 ? ai.Statement
        : $"Words: {AiDisclosure.Describe(ai.Text)}. Pictures: {AiDisclosure.Describe(ai.Images)}. Translation: {AiDisclosure.Describe(ai.Translation)}.";

    private static ProductType TypeOf(BookType type) =>
        BookTypes.IsStory(type) ? ProductType.StoryBook : type is BookType.Activity or BookType.HowToDraw ? ProductType.ActivityBook : ProductType.DigitalBook;

    private Task<string> SlugAsync(string name, Guid? except, CancellationToken cancellationToken) => CatalogService.FreeSlugAsync(db, name, except, cancellationToken);
}
