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

    /// <summary>An amount that can be below zero, with the minus in front: "−₹120".</summary>
    public static string Balance(decimal amount) => amount < 0 ? "−" + Rupees(-amount) : Rupees(amount);

    public static string Money(decimal amount, string currency) => currency switch
    {
        "USD" => "$" + amount.ToString("0.00", CultureInfo.InvariantCulture),
        "INR" => Rupees(amount),
        _ => $"{amount.ToString("0.00", CultureInfo.InvariantCulture)} {currency}",
    };

    /// <summary>The text with a capital first letter.</summary>
    public static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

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
        _ when book.ArchivedAt is not null => $"books/{book.Id}",
        BookStatus.Idea => $"books/{book.Id}/idea",
        BookStatus.DraftReady => $"books/{book.Id}/review",
        BookStatus.ListingReady => $"books/{book.Id}/listing",
        BookStatus.Queued or BookStatus.Publishing => $"books/{book.Id}/kdp",
        _ => $"books/{book.Id}",
    };

    /// <summary>True when the owner can decide now. An idea without its page list is still being prepared.</summary>
    public static bool CanDecide(Book book) => book.Status switch
    {
        BookStatus.Idea => book.CurrentVersion is not null,
        BookStatus.DraftReady or BookStatus.ListingReady => true,
        _ => false,
    };

    /// <summary>Which of the three decisions a waiting book is at, and the words on its button.</summary>
    public static (string Step, string Action) Decision(Book book) => book.Status switch
    {
        BookStatus.Idea when !CanDecide(book) => ("Preparing the page list…", "Open"),
        BookStatus.Idea => ("Decision 1 of 3", "Check the plan"),
        BookStatus.DraftReady => ("Decision 2 of 3", "Check the pages"),
        BookStatus.ListingReady => ("Decision 3 of 3", "Check the listing"),
        _ => (Status(book.Status).Label, "Open"),
    };

    /// <summary>How one sale in a store stands, in words.</summary>
    public static string JobText(PublishJob job) => job switch
    {
        { Status: PublishJobStatus.Scheduled, AutoRelease: true, HeldAt: not null } => "On hold",
        { Status: PublishJobStatus.Scheduled, AutoRelease: true } => "Goes live by itself",
        { Status: PublishJobStatus.Live, HeldAt: not null } => "Taken off sale",
        { Status: PublishJobStatus.Scheduled } => "Waiting for its slot",
        { Status: PublishJobStatus.InProgress, Listing.Store: Store.Kdp } => "Ready for you to paste into KDP",
        { Status: PublishJobStatus.InProgress } => "Being sent to the store",
        { Status: PublishJobStatus.Submitted } => "The store is reviewing it",
        { Status: PublishJobStatus.Live } => "On sale",
        { Status: PublishJobStatus.Failed } => "It didn't work",
        _ => job.Status.ToString(),
    };

    /// <summary>The chip colour that goes with <see cref="JobText"/>.</summary>
    public static string JobChip(PublishJob job) => job switch
    {
        { Status: PublishJobStatus.Failed } => "chip-rejected",
        { Status: PublishJobStatus.Cancelled } or { HeldAt: not null } => "chip-idle",
        { Status: PublishJobStatus.Live } => "chip-live",
        { Status: PublishJobStatus.InProgress } when NeedsOwner(job) => "chip-review",
        { Status: PublishJobStatus.InProgress } => "chip-making",
        _ => "chip-listing",
    };

    /// <summary>True when a sale stands still until the owner does something: paste it into KDP, or look at a failure.</summary>
    public static bool NeedsOwner(PublishJob job) =>
        job is { Status: PublishJobStatus.Failed } or { Status: PublishJobStatus.InProgress, Listing.Store: Store.Kdp };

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
