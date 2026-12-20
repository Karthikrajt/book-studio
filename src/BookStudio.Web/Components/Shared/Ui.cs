using System.Globalization;
using BookStudio.Core.Books;
using BookStudio.Core.Publishing;

namespace BookStudio.Web.Components.Shared;

/// <summary>Small formatting helpers shared by the screens.</summary>
public static class Ui
{
    private static readonly TimeZoneInfo India = FindIndia();
    private static readonly CultureInfo IndianCulture = new("en-IN");

    public static string Rupees(decimal amount) => "₹" + amount.ToString(amount < 100 ? "N2" : "N0", IndianCulture);

    public static string Money(decimal amount, string currency) => currency switch
    {
        "USD" => "$" + amount.ToString("0.00", CultureInfo.InvariantCulture),
        "INR" => Rupees(amount),
        _ => $"{amount.ToString("0.00", CultureInfo.InvariantCulture)} {currency}",
    };

    /// <summary>A time in India, such as "Wed 23 Dec, 3:30 PM".</summary>
    public static string When(DateTimeOffset at) =>
        TimeZoneInfo.ConvertTime(at, India).ToString("ddd d MMM, h:mm tt", CultureInfo.InvariantCulture);

    public static string Day(DateTimeOffset at) =>
        TimeZoneInfo.ConvertTime(at, India).ToString("ddd d MMM", CultureInfo.InvariantCulture);

    public static DateTimeOffset ToIndia(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, India);

    /// <summary>The chip colour and words for a status, matching the design's status colours.</summary>
    public static (string Css, string Label) Status(BookStatus status) => status switch
    {
        BookStatus.Idea => ("chip-review", "Gate 1: idea"),
        BookStatus.DraftReady => ("chip-review", "Gate 2: draft"),
        BookStatus.ListingReady => ("chip-review", "Gate 3: listing"),
        BookStatus.IdeaApproved => ("chip-making", "Waiting to make"),
        BookStatus.Generating => ("chip-making", "Making"),
        BookStatus.ChecksFailed => ("chip-making", "Fixing checks"),
        BookStatus.DraftApproved => ("chip-making", "Writing listing"),
        BookStatus.ListingApproved => ("chip-listing", "Approved"),
        BookStatus.Queued => ("chip-listing", "Queued"),
        BookStatus.Publishing => ("chip-listing", "Publishing"),
        BookStatus.InStoreReview => ("chip-listing", "Store review"),
        BookStatus.Live => ("chip-live", "Live"),
        BookStatus.Rejected => ("chip-rejected", "Rejected"),
        BookStatus.Retired => ("chip-idle", "Retired"),
        _ => ("chip-idle", status.ToString()),
    };

    /// <summary>Where the owner should go next for a book.</summary>
    public static string NextLink(Book book) => book.Status switch
    {
        BookStatus.Idea => $"books/{book.Id}/idea",
        BookStatus.DraftReady => $"books/{book.Id}/review",
        BookStatus.ListingReady => $"books/{book.Id}/listing",
        BookStatus.Queued or BookStatus.Publishing => $"books/{book.Id}/kdp",
        _ => $"books/{book.Id}",
    };

    public static string StoreName(Store store) => store switch
    {
        Store.Kdp => "Amazon KDP",
        Store.GooglePlay => "Google Play",
        _ => store.ToString(),
    };

    public static string FormatName(BookFormat format) => format switch
    {
        BookFormat.PrintablePdf => "Printable PDF",
        _ => format.ToString(),
    };

    /// <summary>The picture to show for a book: its laid-out front cover, else its first drawing, else null.</summary>
    public static string? CoverPath(Book book)
    {
        var version = book.Versions.Where(v => v.InteriorPdfPath != null).OrderByDescending(v => v.Number).FirstOrDefault();
        if (version is not null)
        {
            return BookStudio.Infrastructure.Books.BookFiles.FrontCover(book.Id, version.Number);
        }

        return book.CurrentVersion?.Pages.OrderBy(p => p.Number).FirstOrDefault(p => p.Image != null)?.Image?.FilePath;
    }

    /// <summary>Which of the three gates a status is at or past: (gate the book is at, gates passed).</summary>
    public static (int Now, int Passed) GateProgress(BookStatus status) => status switch
    {
        BookStatus.Idea => (1, 0),
        BookStatus.IdeaApproved or BookStatus.Generating or BookStatus.ChecksFailed => (0, 1),
        BookStatus.DraftReady => (2, 1),
        BookStatus.DraftApproved => (0, 2),
        BookStatus.ListingReady => (3, 2),
        BookStatus.Rejected or BookStatus.Retired => (0, 0),
        _ => (0, 3),
    };

    public static string BookName(Book book) => string.IsNullOrWhiteSpace(book.Title) ? book.Idea : book.Title;

    public static string FileUrl(string? path, bool download = false) =>
        path is null ? "" : "files/" + path + (download ? "?download=true" : "");

    private static TimeZoneInfo FindIndia()
    {
        foreach (var id in new[] { "Asia/Kolkata", "India Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            {
                return zone;
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone("IST", TimeSpan.FromHours(5.5), "India", "India");
    }
}
