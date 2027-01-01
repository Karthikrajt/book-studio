using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Comics;
using BookStudio.Core.Kids;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Kids;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Kids;

/// <summary>Finished books with real pictures, and the short way from there into the app.</summary>
public static class KidsBooks
{
    private static readonly BookStatus[] ToGate3 = [BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady, BookStatus.ListingApproved];

    /// <summary>A plain picture whose colour depends on <paramref name="seed"/>.</summary>
    public static byte[] Picture(int seed, int width = 1700, int height = 2200)
    {
        var rgb = new byte[width * height * 3];
        for (var i = 0; i < rgb.Length; i++) rgb[i] = (byte)((seed * 53 + i % 3 * 40 + i / (width * 3) / 16) % 256);
        return PngWriter.WriteRgb(width, height, rgb, 200);
    }

    public static async Task<Guid> BookAsync(IServiceProvider sp, BookType type = BookType.PictureStory, int pages = 3, int gates = 3, string title = "Bear's Lost Button", Action<Book>? change = null)
    {
        var db = sp.GetRequiredService<BookStudioDbContext>();
        var files = sp.GetRequiredService<IFileStore>();
        var book = new Book { Title = title, Type = type, AgeRange = "3-6", Subtitle = "A story about looking twice", Idea = "secret idea" };
        foreach (var status in ToGate3) book.MoveTo(status);
        for (var gate = 1; gate <= gates; gate++) book.Approvals.Add(new Approval { Gate = gate, Decision = ApprovalDecision.Approved, By = "owner@studio.test" });
        var version = new BookVersion { Number = 1 };
        for (var n = 1; n <= pages; n++)
        {
            var image = new Asset { BookId = book.Id, Kind = AssetKind.Illustration, FilePath = $"books/{book.Id:N}/pages/{n}.png", Prompt = "secret prompt", Model = "secret model" };
            await files.SaveAsync(image.FilePath, Picture(n));
            version.Pages.Add(new Page { Number = n, Subject = "secret subject", Name = $"Bear {n}", Fact = $"Bears like honey {n}.", Image = image, Text = type switch
            {
                BookType.Comic => new ComicPageSpec { Layout = ComicLayouts.Four, Panels = [.. Enumerable.Range(1, 4).Select(i => new ComicPanel { Scene = "a bear", Narration = $"Part {i}" })] }.ToJson(),
                _ when BookTypes.IsStory(type) => $"Bear looked under the mat {n}.",
                _ => "",
            } });
        }

        book.Versions.Add(version);
        book.Listings.Add(new Listing { Store = Store.Kdp, Title = title, Description = "<p>Bear looks for a <b>button</b> &amp; finds a friend.</p><p>Buy it now.</p>", AiDisclosure = new AiDisclosure { Statement = "Made with the help of AI." } });
        await files.SaveAsync(BookFiles.FrontCover(book.Id, 1), Picture(99));
        change?.Invoke(book);
        db.Books.Add(book);
        await db.SaveChangesAsync();
        return book.Id;
    }

    /// <summary>Has a copy made, as the worker does.</summary>
    public static async Task<KidsShelfBook> PrepareAsync(IServiceProvider sp, Guid bookId, string? name = null)
    {
        var titles = sp.GetRequiredService<TitleService>();
        var title = await titles.AddAsync(bookId, "owner@studio.test");
        await titles.PrepareAsync(title.Id, name ?? title.Name, title.Blurb, title.AgeFrom, title.AgeTo, "owner@studio.test");
        var asked = await sp.GetRequiredService<KidsDbContext>().Titles.AsNoTracking().Where(t => t.Id == title.Id).Select(t => t.PreparingSince).FirstAsync();
        await sp.GetRequiredService<KidsJobs>().Prepare(title.Id, asked!.Value, "owner@studio.test", default);
        return (await titles.FindAsync(bookId))!;
    }

    public static async Task<Release> PublishAsync(IServiceProvider sp, Guid bookId, string? name = null)
    {
        var shelf = await PrepareAsync(sp, bookId, name);
        await sp.GetRequiredService<TitleService>().PublishAsync(shelf.Waiting!.Id, notInKdpSelect: true, "owner@studio.test");
        return (await sp.GetRequiredService<TitleService>().FindAsync(bookId))!.InApp!;
    }
}
