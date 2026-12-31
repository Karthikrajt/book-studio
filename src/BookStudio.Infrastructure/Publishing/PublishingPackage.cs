using System.IO.Compression;
using System.Text;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Layout;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>A zip with everything the owner needs to publish a book by hand on one store: the print files, the
/// listing fields (with the AI-disclosure answers) and a checklist. Building it uploads nothing; only books that
/// passed all three gates get a package (hard rule 1).</summary>
public sealed class PublishingPackage(BookStudioDbContext db, IFileStore files, PrintChecker print, IOptions<StoreRulesOptions> stores)
{
    private static readonly BookStatus[] Approved = [BookStatus.ListingApproved, BookStatus.Queued, BookStatus.Publishing, BookStatus.InStoreReview, BookStatus.Live];

    public async Task<(string FileName, byte[] Zip)> BuildAsync(Guid bookId, Store store, CancellationToken cancellationToken = default)
    {
        var book = await db.Books.Include(b => b.Listings).Include(b => b.Versions).ThenInclude(v => v.Pages)
            .AsSplitQuery().FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
            ?? throw new InvalidOperationException("The book was not found.");
        if (!Approved.Contains(book.Status))
        {
            throw new InvalidOperationException("A publishing package is made only after all three gates are approved.");
        }

        var listing = book.Listings.Where(l => l.Store == store).OrderBy(l => l.Format).FirstOrDefault()
            ?? throw new InvalidOperationException($"The book has no {store} listing.");
        var version = book.CurrentVersion ?? throw new InvalidOperationException("The book has no pages.");
        var slug = Slug(book.Title);

        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            if (store == Store.Kdp)
            {
                await AddFileAsync(zip, version.InteriorPdfPath, $"{slug}-interior.pdf", cancellationToken);
                await AddFileAsync(zip, version.CoverPdfPath, $"{slug}-cover.pdf", cancellationToken);
            }
            else if (version.PrintablePdfPath is { } letter)
            {
                // Home printers: one printable per paper size (US Letter, A4), as the listing's digital files.
                foreach (var size in PrintableSize.All)
                {
                    await AddFileAsync(zip, BookFiles.PrintableBeside(letter, size), $"{slug}-{size.Key}.pdf", cancellationToken);
                }
            }
            else
            {
                await AddFileAsync(zip, version.InteriorPdfPath, $"{slug}-interior.pdf", cancellationToken);
            }

            AddText(zip, "listing.txt", ListingText(listing));
            var printChecks = await print.CheckAsync(version, cancellationToken, book.Type, book.StoryKind);
            AddText(zip, "checklist.txt", Checklist(store, listing, stores.Value.For(store), printChecks));
        }

        return ($"{slug}-{store.ToString().ToLowerInvariant()}-package.zip", memory.ToArray());
    }

    public static string ListingText(Listing listing)
    {
        var d = listing.AiDisclosure;
        var text = new StringBuilder();
        text.AppendLine($"Store: {listing.Store} ({listing.Format})");
        text.AppendLine($"Title: {listing.Title}");
        text.AppendLine($"Subtitle: {listing.Subtitle}");
        text.AppendLine($"Price: {listing.Price:0.00} {listing.Currency}");
        text.AppendLine();
        text.AppendLine("Keywords:");
        listing.Keywords.ForEach(k => text.AppendLine("- " + k));
        text.AppendLine();
        text.AppendLine("Categories:");
        listing.Categories.ForEach(c => text.AppendLine("- " + c));
        text.AppendLine();
        text.AppendLine("Description:");
        text.AppendLine(listing.Description);
        text.AppendLine();
        text.AppendLine("AI disclosure (always answer):");
        text.AppendLine($"- Text: {AiDisclosure.Describe(d.Text)}");
        text.AppendLine($"- Images: {AiDisclosure.Describe(d.Images)}");
        text.AppendLine($"- Translation: {AiDisclosure.Describe(d.Translation)}");
        text.AppendLine($"- Tools: {d.Tools}");
        text.AppendLine($"- Statement: {d.Statement}");
        return text.ToString();
    }

    public static string Checklist(Store store, Listing listing, StoreRule rule, IReadOnlyList<PageCheck> printChecks)
    {
        var text = new StringBuilder();
        text.AppendLine($"Before you publish on {store}:");
        foreach (var problem in ListingRules.Problems(listing, rule))
        {
            text.AppendLine($"[ ] FIX: {problem}");
        }

        foreach (var check in printChecks)
        {
            text.AppendLine($"[{(check.Passed ? "x" : " ")}] {check.Name}: {check.Detail}");
        }

        text.AppendLine("[ ] Answer the AI-disclosure questions exactly as in listing.txt");
        text.AppendLine(store == Store.Kdp
            ? "[ ] Upload the interior and cover PDFs, open the previewer, and check every page"
            : $"[ ] Add the printable PDFs ({string.Join(" and ", PrintableSize.All.Select(s => s.Name))}) as the digital files and check the listing preview");
        text.AppendLine("[ ] Press Publish yourself, then mark the book in Book Studio");
        if (rule.CapFor(listing.Format) is { } cap)
        {
            text.AppendLine($"Weekly limit: {cap} new {listing.Format} titles (the app's publishing slots never go over it).");
        }

        return text.ToString();
    }

    private async Task AddFileAsync(ZipArchive zip, string? path, string name, CancellationToken cancellationToken)
    {
        if (path is null || !files.Exists(path))
        {
            return;
        }

        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        await using var stream = await entry.OpenAsync(cancellationToken);
        await stream.WriteAsync(await files.ReadAsync(path, cancellationToken), cancellationToken);
    }

    private static void AddText(ZipArchive zip, string name, string text)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        var bytes = Encoding.UTF8.GetBytes(text);
        stream.Write(bytes);
    }

    internal static string Slug(string title)
    {
        var slug = new string(title.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray());
        while (slug.Contains("--", StringComparison.Ordinal))
        {
            slug = slug.Replace("--", "-", StringComparison.Ordinal);
        }

        slug = slug.Trim('-');
        return slug.Length == 0 ? "book" : slug[..Math.Min(slug.Length, 60)];
    }
}
