using System.Text.Json.Nodes;
using BookStudio.Core.Activities;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Prompts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Listings;

/// <summary>After Gate 2: writes the description, 7 keywords and categories, and makes one listing per
/// store and format with its price and AI-disclosure answers. The book then waits at Gate 3.</summary>
public sealed class ListingBuilder(
    BookStudioDbContext db,
    AiGateway ai,
    PromptLibrary prompts,
    BookStudio.Infrastructure.Settings.BookDefaultsStore defaults,
    IOptions<StoreRulesOptions> stores,
    BookStudio.Infrastructure.Publishing.GumroadConnection gumroad,
    TimeProvider clock)
{
    public async Task BuildAsync(Guid bookId, string? note = null, CancellationToken cancellationToken = default)
    {
        var book = await db.Books
            .Include(b => b.Listings)
            .Include(b => b.Versions).ThenInclude(v => v.Pages)
            .AsSplitQuery()
            .FirstAsync(b => b.Id == bookId, cancellationToken);
        if (book.Status is not (BookStatus.DraftApproved or BookStatus.ListingReady))
        {
            return;
        }

        var pages = book.CurrentVersion?.Pages.OrderBy(p => p.Number).ToList() ?? [];
        var template = await prompts.GetAsync("listing.write", book, cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["title"] = book.Title,
            ["type"] = book.Type == BookType.ColourByExample
                ? "Colouring book with a coloured example: at the top right of each page a small finished picture in colour, beside it the names of its colours, and below it the same picture, large, to colour; each page has a blank back"
                : MadeBook.Of(book) == MadeBookKind.Learning
                    ? $"Learning book to write in, printed on both sides: the child practises {string.Join(", ", MadeBook.Choices(book.StoryKind))} by tracing and writing; small pictures to colour; say what the child practises and never promise a result at school"
                    : book.TypeLabel,
            ["theme"] = book.Theme,
            ["ageRange"] = book.AgeRange,
            ["pageCount"] = pages.Count.ToString(),
            ["subjects"] = string.Join("; ", pages.Take(40).Select(p => p.Subject)),
            ["Language"] = book.Language,
        };

        JsonNode answer;
        try
        {
            var result = await ai.PromptJsonAsync(book.Id, "listing text", template, values, string.IsNullOrWhiteSpace(note) ? null : $"\nOwner's note: {note}", cancellationToken);
            answer = JsonNode.Parse(result.Text) ?? new JsonObject();
        }
        catch (SpendLimitException ex)
        {
            book.StatusNote = "Waiting: " + ex.Message;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }
        catch (AiServiceException ex)
        {
            book.StatusNote = BookStudio.Infrastructure.Colouring.ColouringGenerator.StoppedNote(ex);
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var description = answer["description"]?.GetValue<string>() ?? "";
        var keywords = Strings(answer["keywords"]).Take(7).ToList();
        var categories = Strings(answer["categories"]).Take(3).ToList();
        var tags = Strings(answer["etsyTags"]).Select(t => t.Length > 20 ? t[..20] : t).Take(13).ToList();
        var settings = await defaults.GetAsync(cancellationToken);
        var disclosure = settings.Disclosure;
        var onGumroad = await gumroad.TokenAsync(cancellationToken) is not null;

        foreach (var (store, format, price, currency, words) in Products(settings, book.Type, keywords, tags, book.StoryKind))
        {
            if (!stores.Value.Rules.Any(r => r.Store == store && r.Offers(format)) || (store == Store.Gumroad && !onGumroad))
            {
                continue;
            }

            var listing = book.Listings.FirstOrDefault(l => l.Store == store && l.Format == format);
            if (listing is null)
            {
                listing = new Listing { BookId = book.Id, Store = store, Format = format, Price = price, Currency = currency };
                db.Listings.Add(listing);
                book.Listings.Add(listing);
            }

            listing.Title = book.Title;
            listing.Subtitle = book.Subtitle;
            listing.Description = format == BookFormat.PrintablePdf
                ? description + "\n\n" + settings.EtsyDownloadNote + "\n\n" + disclosure.Statement
                : description;
            listing.Keywords = FitKeywords(words, stores.Value.For(store).Listing);
            listing.Categories = categories;
            listing.AiDisclosure = new AiDisclosure
            {
                Text = disclosure.Text,
                Images = disclosure.Images,
                Translation = disclosure.Translation,
                Tools = disclosure.Tools,
                Statement = disclosure.Statement,
            };
            listing.UpdatedAt = clock.GetUtcNow();
        }

        if (book.Status == BookStatus.DraftApproved)
        {
            book.MoveTo(BookStatus.ListingReady);
            db.Alerts.Add(new Alert { Level = AlertLevel.Info, BookId = book.Id, At = clock.GetUtcNow(), Message = $"Listing ready for Gate 3: {book.Title}" });
        }
        else
        {
            book.StatusNote = "Listing text rewritten";
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Keeps the keywords within the store's limits: too-long ones are shortened at a word break, and
    /// only as many as the store takes are kept.</summary>
    public static List<string> FitKeywords(IEnumerable<string> words, ListingLimits limits)
    {
        var fitted = new List<string>();
        foreach (var word in words.Select(w => w.Trim()).Where(w => w.Length > 0))
        {
            var text = word;
            if (limits.MaxKeywordLength > 0 && text.Length > limits.MaxKeywordLength)
            {
                var cut = text[..limits.MaxKeywordLength];
                var space = cut.LastIndexOf(' ');
                text = (space > 0 ? cut[..space] : cut).Trim();
            }

            if (!fitted.Contains(text, StringComparer.OrdinalIgnoreCase))
            {
                fitted.Add(text);
            }
        }

        return limits.Keywords > 0 ? fitted.Take(limits.Keywords).ToList() : fitted;
    }

    /// <summary>The products a kind of book is sold as, with the prices from Settings.</summary>
    public static IEnumerable<(Store Store, BookFormat Format, decimal Price, string Currency, List<string> Keywords)> Products(BookStudio.Infrastructure.Settings.BookDefaults settings, BookType type, List<string> keywords, List<string> tags, string? storyKind = null)
    {
        if (type is BookType.Colouring or BookType.Activity or BookType.HowToDraw)
        {
            yield return (Store.Kdp, BookFormat.Paperback, MadeBook.Of(type, storyKind) == MadeBookKind.Learning ? settings.LearningPaperbackPriceUsd : settings.KdpPaperbackPriceUsd, "USD", keywords);
        }
        else if (type == BookType.ColourByExample)
        {
            yield return (Store.Kdp, BookFormat.Paperback, settings.ExamplePaperbackPriceUsd, "USD", keywords);
        }
        else if (type == BookType.Comic)
        {
            // A comic has no Kindle edition yet.
            yield return (Store.Kdp, BookFormat.Paperback, settings.StoryPaperbackPriceUsd, "USD", keywords);
        }
        else
        {
            // The Kindle listing is used only once "Ebook" is in the store's formats: the app makes no Kindle file yet.
            yield return (Store.Kdp, BookFormat.Ebook, settings.StoryEbookPriceUsd, "USD", keywords);
            yield return (Store.Kdp, BookFormat.Paperback, settings.StoryPaperbackPriceUsd, "USD", keywords);
        }

        // Every kind of book is also a printable (Letter and A4). The Gumroad one is used only when Gumroad is connected.
        var words = tags.Count > 0 ? tags : keywords;
        var etsyPrice = type == BookType.ColourByExample ? settings.ExamplePrintablePriceUsd : settings.EtsyPrintablePriceUsd;
        yield return (Store.Etsy, BookFormat.PrintablePdf, etsyPrice, "USD", words);
        yield return (Store.Gumroad, BookFormat.PrintablePdf, settings.GumroadPrintablePriceUsd, "USD", words);
    }

    private static IEnumerable<string> Strings(JsonNode? node) =>
        (node as JsonArray ?? []).Select(n => n?.GetValue<string>()?.Trim() ?? "").Where(s => s.Length > 0);
}
