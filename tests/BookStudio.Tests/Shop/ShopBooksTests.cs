using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Shop;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Shop;

/// <summary>Books on their way from Book Studio to the shop, and the emails that wait for a mail service.</summary>
public sealed class ShopBooksTests(ShopWorld shop) : IClassFixture<ShopWorld>
{
    private static readonly BookStatus[] Path = [BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady, BookStatus.ListingApproved];

    /// <summary>A book past Gate 3, with approvals for as many gates as asked and a file to print.</summary>
    private Task<Guid> BookAsync(int gates = 3) => shop.RunAsync(async sp =>
    {
        var db = sp.GetRequiredService<BookStudioDbContext>();
        var book = new Book { Title = "Kite " + Guid.NewGuid().ToString("N")[..6], AgeRange = "4-8" };
        foreach (var status in Path) book.MoveTo(status);
        for (var gate = 1; gate <= gates; gate++) book.Approvals.Add(new Approval { Gate = gate, Decision = ApprovalDecision.Approved, By = "owner" });
        book.Versions.Add(new BookVersion { Number = 1, PrintablePdfPath = BookFiles.Printable(book.Id, 1) });
        book.Listings.Add(new Listing { Store = Store.Etsy, Format = BookFormat.PrintablePdf, Title = book.Title, Description = "Pages to colour.", Price = 3, AiDisclosure = new AiDisclosure { Statement = "Made with the help of AI." } });
        await sp.GetRequiredService<IFileStore>().SaveAsync(BookFiles.Printable(book.Id, 1), [.. "%PDF-"u8, .. new byte[200]], default);
        db.Books.Add(book);
        await db.SaveChangesAsync();
        return book.Id;
    });

    private Task SyncAsync() => shop.RunAsync(sp => sp.GetRequiredService<BookSync>().SyncAsync());

    private Task<Guid> ApproveAsync(Guid book) => shop.RunAsync(sp => sp.GetRequiredService<BookSync>().ApproveAsync(book, "admin"));

    private Task MoveAsync(Guid book, params BookStatus[] steps) => shop.RunAsync(async sp =>
    {
        var db = sp.GetRequiredService<BookStudioDbContext>();
        var found = await db.Books.Include(b => b.Approvals).FirstAsync(b => b.Id == book);
        foreach (var step in steps) found.MoveTo(step);
        await db.SaveChangesAsync();
    });

    private Task<Product> ProductAsync(Guid id) => shop.DbAsync(db => db.Products.AsNoTracking().Include(p => p.Variants).FirstAsync(p => p.Id == id));

    [Fact]
    public async Task An_approved_book_becomes_one_draft_with_its_file_and_its_AI_statement()
    {
        var book = await BookAsync();
        await SyncAsync();
        await SyncAsync();
        Assert.Equal(1, await shop.DbAsync(db => db.BookOffers.CountAsync(o => o.BookId == book)));
        var id = await ApproveAsync(book);
        Assert.Equal(id, await ApproveAsync(book)); // A second approval finds the same product.
        var product = await ProductAsync(id);
        Assert.Equal((ProductStatus.Draft, "Pages to colour.", "Made with the help of AI."), (product.Status, product.Description, product.AiDisclosure));
        Assert.Equal(BookFiles.Printable(book, 1), Assert.Single(product.Variants).DigitalFile);
    }

    [Fact]
    public async Task A_book_without_all_three_approvals_never_reaches_the_shop()
    {
        var book = await BookAsync(gates: 2);
        await SyncAsync();
        Assert.False(await shop.DbAsync(db => db.BookOffers.AnyAsync(o => o.BookId == book)));
        await Assert.ThrowsAsync<ShopRuleException>(() => ApproveAsync(book));
    }

    [Fact]
    public async Task A_book_open_for_an_update_stays_on_sale_in_its_approved_version()
    {
        var book = await BookAsync();
        await SyncAsync();
        var id = await ApproveAsync(book);
        await shop.DbAsync(db => db.Products.Where(p => p.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, ProductStatus.Active)));
        await shop.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<BookStudioDbContext>();
            (await db.Books.FirstAsync(b => b.Id == book)).OpenForUpdate();
            db.BookVersions.Add(new BookVersion { BookId = book, Number = 2 });
            await db.SaveChangesAsync();
        });
        await SyncAsync();

        var product = await ProductAsync(id);
        Assert.Equal((ProductStatus.Active, BookFiles.Printable(book, 1)), (product.Status, product.Variants[0].DigitalFile));
        await Assert.ThrowsAsync<ShopRuleException>(() => ApproveAsync(book)); // The new version isn't approved yet.
    }

    [Fact]
    public async Task A_book_deleted_in_Book_Studio_goes_off_sale()
    {
        var book = await BookAsync();
        await SyncAsync();
        var id = await ApproveAsync(book);
        await shop.DbAsync(db => db.Products.Where(p => p.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, ProductStatus.Active)));
        await shop.RunAsync(sp => sp.GetRequiredService<BookWorkflow>().ArchiveAsync(book, "owner"));
        await SyncAsync();
        Assert.Equal(ProductStatus.Inactive, (await ProductAsync(id)).Status);
        await Assert.ThrowsAsync<ShopRuleException>(() => ApproveAsync(book));

        await shop.RunAsync(sp => sp.GetRequiredService<BookWorkflow>().BringBackAsync(book));
        await SyncAsync();
        Assert.True(await shop.DbAsync(db => db.BookOffers.AnyAsync(o => o.BookId == book && o.Published)));
    }

    [Fact]
    public async Task A_book_turned_down_later_goes_off_sale_and_its_orders_stay()
    {
        var book = await BookAsync();
        await SyncAsync();
        var id = await ApproveAsync(book);
        var variant = (await ProductAsync(id)).Variants[0].Id;
        // The price and the picture are the admin's: here they are put in directly.
        await shop.DbAsync(db => db.Variants.Where(v => v.Id == variant).ExecuteUpdateAsync(s => s.SetProperty(v => v.Price, 60m)));
        await shop.DbAsync(db => db.Products.Where(p => p.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, ProductStatus.Active)));
        var order = await shop.PaidOrderAsync(variant);

        await MoveAsync(book, BookStatus.Queued, BookStatus.Publishing, BookStatus.InStoreReview, BookStatus.Rejected);
        await SyncAsync();

        Assert.Equal(ProductStatus.Inactive, (await ProductAsync(id)).Status);
        await Assert.ThrowsAsync<ShopRuleException>(() => shop.OrderAsync(variant));
        Assert.Equal((60m, variant), ((await shop.ReadAsync(order.Id)).Items[0].UnitPrice, (await shop.ReadAsync(order.Id)).Items[0].VariantId));
        Assert.True(await shop.DbAsync(db => db.Notices.AnyAsync(n => n.Kind == "Book no longer finished")));
    }

    [Fact]
    public async Task A_copy_of_a_product_has_every_kind_but_starts_as_a_draft_without_the_file()
    {
        var variant = await shop.ProductAsync(digital: true);
        var id = await shop.DbAsync(db => db.Variants.Where(v => v.Id == variant).Select(v => v.ProductId).FirstAsync());
        var copy = await ProductAsync((await shop.RunAsync(sp => sp.GetRequiredService<CatalogService>().CopyAsync(id, "admin"))).Id);
        var kind = Assert.Single(copy.Variants);
        Assert.Equal((ProductStatus.Draft, true, null), (copy.Status, kind.IsDigital, kind.DigitalFile));
    }

    [Fact]
    public async Task An_email_waits_for_the_mail_service_and_a_private_link_never_goes_out_late()
    {
        var (news, link) = (ShopWorld.NewEmail(), ShopWorld.NewEmail());
        await shop.RunAsync(async sp =>
        {
            var mailer = sp.GetRequiredService<Mailer>();
            await mailer.WriteAsync("welcome", news, new Dictionary<string, string> { ["name"] = "<b>Asha</b>" }, "https://shop.test/", null);
            await mailer.WriteAsync("reset", link, new Dictionary<string, string> { ["name"] = "Asha" }, "https://shop.test/secret-link", null);
            await sp.GetRequiredService<ShopDbContext>().SaveChangesAsync();
        });
        Task SendAsync() => shop.RunAsync(sp => sp.GetRequiredService<MailSender>().SendWaitingAsync());
        Task<EmailMessage> ReadAsync(string to) => shop.DbAsync(db => db.Emails.AsNoTracking().FirstAsync(e => e.To == to));

        await SendAsync(); // Email isn't set up: nothing is tried.
        Assert.Equal(0, (await ReadAsync(news)).Attempts);
        Assert.DoesNotContain("<b>Asha", (await ReadAsync(news)).Html);

        // A mail server that doesn't answer: the email waits for its next try.
        await shop.RunAsync(sp => sp.GetRequiredService<IntegrationStore>().SaveAsync(IntegrationStore.Email, true, true, new Dictionary<string, string?> { ["Provider"] = "smtp", ["SenderName"] = "Shop", ["SenderEmail"] = "hello@shop.test", ["SmtpHost"] = "localhost", ["SmtpPort"] = "1" }));
        await SendAsync();
        var waiting = await ReadAsync(news);
        Assert.Equal((EmailStatus.Waiting, 1), (waiting.Status, waiting.Attempts));
        Assert.True(waiting.NextTryAt > shop.Services.Clock.GetUtcNow());

        await shop.DbAsync(db => db.Emails.Where(e => e.To == link).ExecuteUpdateAsync(s => s.SetProperty(e => e.CreatedAt, shop.Services.Clock.GetUtcNow().AddDays(-2)).SetProperty(e => e.NextTryAt, shop.Services.Clock.GetUtcNow())));
        await SendAsync();
        Assert.Equal((EmailStatus.Failed, ""), ((await ReadAsync(link)).Status, (await ReadAsync(link)).Html));
    }
}
