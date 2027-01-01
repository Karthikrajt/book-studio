using System.Text.Json;
using BookStudio.Core.Common;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Kids;
using BookStudio.Infrastructure.Shop;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Web.Shop;

/// <summary>The customers' side of the shop's API: /api/v1. Documented in docs/ecommerce/ECOMMERCE_API_DOCUMENTATION.md.</summary>
public static class ShopApi
{
    public sealed record Register(string? Name, string? Email, string? Password);
    public sealed record SignIn(string? Email, string? Password, bool Remember = true);
    public sealed record LinkToken(string? User, string? Token, string? Password = null);
    public sealed record ProfileInput(string? Name, string? Phone);
    public sealed record PasswordInput(string? Current, string? New);
    public sealed record AddressInput(string? Label, bool IsDefault, PostalAddress Address);
    public sealed record FindOrder(string? Number, string? Contact);
    public sealed record PaidInput(string? RazorpayOrderId, string? RazorpayPaymentId, string? RazorpaySignature);
    public sealed record ReasonInput(string? Reason);
    public sealed record ReviewInput(int Stars, string? Text);
    public sealed record EnquiryInput(string? Kind, string? Name, string? Contact, string? Text, bool WantsNews, JsonElement? Details);

    public static void MapShopApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").AllowAnonymous().WithTags("Shop");
        Catalogue(api);
        Accounts(api);
        Buying(api);
        Webhooks(api);
        var mine = app.MapGroup("/api/v1/account").RequireAuthorization(ShopAccess.Customer).RequireRateLimiting(ShopAccess.WriteLimit).WithTags("Account");
        Mine(mine);
        app.MapGet("/api/{**rest}", () => ShopAccess.Problem(StatusCodes.Status404NotFound, "There is nothing here.")).AllowAnonymous().ExcludeFromDescription();
    }

    private static void Catalogue(RouteGroupBuilder api)
    {
        api.MapGet("/shop", async (HttpContext http, ShopSettingsStore settings, IntegrationStore integrations, ShopDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var s = await settings.GetAsync(ct);
            var newYear = await settings.GetNewYearAsync(ct);
            var team = newYear.OnlyCountdown && await http.IsTeamAsync();
            return new
            {
                s.Open, s.LegalName, s.Address, s.City, State = IndianStates.Name(s.StateCode), s.Pin, s.Email, s.Phone, s.WhatsApp, s.GuestCheckout, s.ReturnDays, s.FreeDeliveryFrom, s.DeliveryCharge, SendsParcels = s.DeliveryCharge is not null || s.LiveRatesFrom is { Length: > 0 },
                s.GiftCharges, s.HomeSections, s.HiddenSections, s.Policies, s.Questions, GstRegistered = s.GstRegistered, Google = (await integrations.GetAsync(IntegrationStore.Google, ct)).Ready, Payments = (await integrations.GetAsync(IntegrationStore.Razorpay, ct)).Ready,
                States = IndianStates.All.Select(x => new { Code = x.Key, Name = x.Value }), HasProducts = await db.Products.AnyAsync(p => p.Status == ProductStatus.Active, ct),
                Categories = await db.Categories.AsNoTracking().Where(c => c.Active).OrderBy(c => c.Sort).Select(c => new { c.Id, c.Name, c.Slug, c.Description, c.ParentId }).ToListAsync(ct),
                NewYear = ShopViews.NewYear(newYear, clock.GetUtcNow()), OnlyCountdown = newYear.OnlyCountdown && !team, OnlyTeam = team,
            };
        });

        api.MapGet("/products", async (ShopDbContext db, StockService stock, [AsParameters] Paging paging, string? category, string? age, string? language, decimal? from, decimal? to, string? sort, CancellationToken ct) =>
        {
            var tree = await TreeAsync(db, ct);
            var query = Shown(db);
            if (paging.Like is { } like)
            {
                query = query.Where(p => EF.Functions.ILike(p.Name, like, "\\") || EF.Functions.ILike(p.ShortDescription, like, "\\") || EF.Functions.ILike(p.Description, like, "\\") || (p.Theme != null && EF.Functions.ILike(p.Theme, like, "\\")));
            }

            if (category is { Length: > 0 })
            {
                var ids = tree.Where(c => Up(tree, c.Key).Contains(category)).Select(c => c.Key).ToList();
                query = query.Where(p => ids.Contains(p.CategoryId));
            }

            if (age is { Length: > 0 }) query = query.Where(p => p.AgeRange == age);
            if (language is { Length: > 0 }) query = query.Where(p => p.Language == language);
            if (from is not null) query = query.Where(p => p.Variants.Any(v => v.Active && (v.SalePrice ?? v.Price) >= from));
            if (to is not null) query = query.Where(p => p.Variants.Any(v => v.Active && (v.SalePrice ?? v.Price) <= to));
            query = sort switch
            {
                "price" => query.OrderBy(p => p.Variants.Where(v => v.Active).Min(v => v.SalePrice ?? v.Price)).ThenBy(p => p.Id),
                "price-down" => query.OrderByDescending(p => p.Variants.Where(v => v.Active).Min(v => v.SalePrice ?? v.Price)).ThenBy(p => p.Id),
                "name" => query.OrderBy(p => p.Name).ThenBy(p => p.Id),
                _ => query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id),
            };
            var page = await paging.ReadAsync(query, p => p, ct);
            return new { Items = await ViewsAsync(db, stock, tree, page.Items, ct), page.Total, page.Page, page.Size };
        }).ClosedWithTheShop();

        api.MapGet("/products/{slug}", async (string slug, ShopDbContext db, StockService stock, CancellationToken ct) =>
        {
            var product = await Shown(db).FirstOrDefaultAsync(p => p.Slug == slug, ct);
            if (product is null)
            {
                return ShopAccess.Problem(StatusCodes.Status404NotFound, "This is no longer in the shop.");
            }

            var reviews = await db.Reviews.AsNoTracking().Where(r => r.ProductId == product.Id && r.Status == ReviewStatus.Shown).OrderByDescending(r => r.CreatedAt).Take(50).Select(r => new { r.AuthorName, r.Stars, r.Text, r.Reply, r.CreatedAt }).ToListAsync(ct);
            return Results.Ok(new { Product = (await ViewsAsync(db, stock, await TreeAsync(db, ct), [product], ct))[0], Reviews = reviews });
        }).ClosedWithTheShop();

        api.MapGet("/images/{name}", (string name, IFileStore files, HttpContext http) =>
        {
            if (!ShopImages.IsName(name) || !files.Exists(ShopImages.Path(name)))
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "public, max-age=31536000, immutable"; // A new picture gets a new name.
            return Results.Stream(files.OpenRead(ShopImages.Path(name)), "image/webp");
        });

        api.MapPost("/enquiries", async (EnquiryInput input, ShopDbContext db, ShopLog log, Mailer mailer, ShopSettingsStore settings, TimeProvider clock, CancellationToken ct) =>
        {
            var name = ShopDb.Short(input.Name, 100);
            var contact = ShopDb.Short(input.Contact, 200);
            var digits = Digits(contact);
            var mail = contact.Contains('@') ? CheckoutService.Email(contact) : null;
            if (name.Length < 2) throw new ShopRuleException("Type your name.", "name");
            if (mail is null && digits.Length is < 10 or > 13) throw new ShopRuleException("Type a phone number or email address, so we can answer.", "contact");
            if (input.Kind is not ("gift" or "back" or "product" or "other" or "help")) throw new ShopRuleException("Choose what it is about.", "kind");
            var details = input.Details?.GetRawText() ?? "{}";
            if (details.Length > 20_000) throw new ShopRuleException("This is too long.", "text");
            var enquiry = new Enquiry { Number = ShopDb.Reference("EN"), Kind = input.Kind, Name = name, Contact = mail ?? contact, Text = ShopDb.Short(input.Text, 1900), WantsNews = input.WantsNews, DetailsJson = details, CreatedAt = clock.GetUtcNow() };
            await db.InTransactionAsync(async () =>
            {
                db.Enquiries.Add(enquiry);
                log.Notice("New enquiry", $"{enquiry.Number} from {enquiry.Name}", "#/enquiries");
                await mailer.TeamAsync(Permissions.CustomersEdit, $"New enquiry {enquiry.Number}", $"{enquiry.Name} ({enquiry.Contact}): {enquiry.Text}", "#/enquiries", ct);
                if (mail is not null)
                {
                    await mailer.WriteAsync("enquiry", mail, new Dictionary<string, string> { ["name"] = name, ["number"] = enquiry.Number }, $"{(await settings.GetAsync(ct)).SiteUrl}/#/track", null, ct);
                }
            }, ct);
            return new { enquiry.Number };
        }).RequireRateLimiting(ShopAccess.StrictLimit).ClosedWithTheShop();
    }

    private static void Accounts(RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth").RequireRateLimiting(ShopAccess.StrictLimit).WithTags("Sign-in");
        auth.MapPost("/register", async (Register input, HttpContext http, ShopAccounts accounts, CancellationToken ct) =>
        {
            var user = await accounts.RegisterAsync(input.Name, input.Email, input.Password, ct);
            await ShopAccess.SignInAsync(http, ShopAccess.Customer, user);
            return Me(user, hasPassword: true, google: false);
        }).ClosedWithTheShop();
        auth.MapPost("/login", async (SignIn input, HttpContext http, ShopAccounts accounts, UserManager<ShopUser> users, CancellationToken ct) =>
        {
            var user = await accounts.CheckAsync(input.Email, input.Password, admin: false, http.Ip(), ct);
            await accounts.SignedInAsync(user, http.Ip(), admin: false, "Password", ct);
            await ShopAccess.SignInAsync(http, ShopAccess.Customer, user, remember: input.Remember);
            return await MeAsync(user, users);
        });
        auth.MapPost("/logout", async (HttpContext http) => { await http.SignOutAsync(ShopAccess.Customer); return Results.NoContent(); });
        auth.MapPost("/forgot", async (Register input, ShopAccounts accounts, CancellationToken ct) => { await accounts.ForgotAsync(input.Email, admin: false, ct); return Results.NoContent(); });
        auth.MapPost("/reset", async (LinkToken input, HttpContext http, ShopAccounts accounts, CancellationToken ct) => { await accounts.ResetAsync(input.User, input.Token, input.Password, http.Ip(), ct); return Results.NoContent(); });
        auth.MapPost("/verify", async (LinkToken input, ShopAccounts accounts, CancellationToken ct) => { await accounts.VerifyAsync(input.User, input.Token, ct); return Results.NoContent(); });

        // Asked at every page load, so it has no strict limit. Null for a guest.
        api.MapGet("/auth/me", async (HttpContext http, UserManager<ShopUser> users) =>
            await http.CustomerIdAsync() is { } id && await users.FindByIdAsync(id) is { } user ? Results.Ok(await MeAsync(user, users)) : Results.Text("null", "application/json"));

        // The browser itself goes to these two; every answer is a redirect back to a page.
        auth.MapGet("/google/start", async (HttpContext http, GoogleSignIn google, string? @for, CancellationToken ct) =>
        {
            var purpose = @for switch { "admin" => GoogleSignIn.Purpose.Admin, "mailbox" => GoogleSignIn.Purpose.Mailbox, _ => GoogleSignIn.Purpose.Customer };
            if (purpose == GoogleSignIn.Purpose.Mailbox && !await MayConnectMailAsync(http))
            {
                return Back(purpose, "not-allowed");
            }

            try
            {
                return Results.Redirect(await google.BeginAsync(http, purpose, ct));
            }
            catch (Exception ex) when (ex is ShopRuleException or IntegrationException)
            {
                return Back(purpose, "failed");
            }
        });
        auth.MapGet("/google/callback", async (HttpContext http, GoogleSignIn google, ShopAccounts accounts, IntegrationStore integrations, ShopLog log, ShopDbContext db, ShopSettingsStore settings, string? code, string? state, string? error, CancellationToken ct) =>
        {
            try
            {
                var (purpose, person) = await google.FinishAsync(http, code, state, error, ct);
                switch (purpose)
                {
                    case GoogleSignIn.Purpose.Customer:
                        var user = await google.CustomerAsync(person, await http.CustomerIdAsync(), ct);
                        await accounts.SignedInAsync(user, http.Ip(), admin: false, "Google", ct);
                        await ShopAccess.SignInAsync(http, ShopAccess.Customer, user);
                        return Back(purpose, null);
                    case GoogleSignIn.Purpose.Admin:
                        var staff = await google.StaffAsync(person, http.Ip(), ct);
                        await ShopAccess.SignInAsync(http, ShopAccess.Admin, staff, codeNeeded: staff.TwoFactorEnabled);
                        await accounts.SignedInAsync(staff, http.Ip(), admin: true, staff.TwoFactorEnabled ? "Google, code still to come" : "Google", ct);
                        return Back(purpose, null);
                    default:
                        if (!await MayConnectMailAsync(http) || person.RefreshToken is null || !person.EmailVerified)
                        {
                            return Back(purpose, "failed");
                        }

                        var name = (await settings.GetAsync(ct)).LegalName;
                        await integrations.SaveAsync(IntegrationStore.Email, enabled: true, live: true, new Dictionary<string, string?> { ["Provider"] = "gmail", ["SenderEmail"] = person.Email, ["SenderName"] = name.Length > 0 ? name : "Dhi-Ruv’s Adventure", ["GmailRefreshToken"] = person.RefreshToken }, ct);
                        log.Audit((await http.AuthenticateAsync(ShopAccess.Admin)).Principal!.FindFirst(System.Security.Claims.ClaimTypes.Email)!.Value, "Gmail connected", person.Email, "May send only", http.Ip());
                        await db.SaveChangesAsync(ct);
                        return Back(purpose, null);
                }
            }
            catch (GoogleProblem problem)
            {
                return Back(problem.Purpose, problem.Message);
            }
        });
    }

    private static async Task<bool> MayConnectMailAsync(HttpContext http) =>
        (await http.AuthenticateAsync(ShopAccess.Admin)).Principal is { } admin && !admin.HasClaim(ShopAccess.CodeNeeded, "yes") && admin.HasClaim(ShopRole.PermissionClaim, Permissions.Integrations);

    private static IResult Back(GoogleSignIn.Purpose purpose, string? problem) => Results.LocalRedirect(purpose switch
    {
        GoogleSignIn.Purpose.Admin => "/admin/#/" + (problem is null ? "" : $"login?google={problem}"),
        GoogleSignIn.Purpose.Mailbox => $"/admin/#/integrations?mailbox={problem ?? "connected"}",
        _ => "/#/" + (problem is null ? "account" : $"login?google={problem}"),
    });

    private static void Mine(RouteGroupBuilder mine)
    {
        mine.MapPut("/profile", async (ProfileInput input, HttpContext http, UserManager<ShopUser> users) =>
        {
            var user = await UserAsync(http, users);
            var phone = Digits(input.Phone);
            user.DisplayName = ShopDb.Short(input.Name, 100) is { Length: >= 2 } name ? name : throw new ShopRuleException("Type your name.", "name");
            user.PhoneNumber = phone.Length is 0 or (>= 10 and <= 13) ? phone : throw new ShopRuleException("Type a 10-digit mobile number.", "phone");
            ShopAccounts.Ensure(await users.UpdateAsync(user));
            return await MeAsync(user, users);
        });
        mine.MapPost("/password", async (PasswordInput input, HttpContext http, UserManager<ShopUser> users) =>
        {
            var user = await UserAsync(http, users);
            ShopAccounts.Ensure(await users.HasPasswordAsync(user) ? await users.ChangePasswordAsync(user, input.Current ?? "", input.New ?? "") : await users.AddPasswordAsync(user, input.New ?? ""));
            await ShopAccess.SignInAsync(http, ShopAccess.Customer, user); // Other devices are signed out, this one stays.
            return Results.NoContent();
        }).RequireRateLimiting(ShopAccess.StrictLimit);
        mine.MapPost("/verify", async (HttpContext http, UserManager<ShopUser> users, ShopAccounts accounts, CancellationToken ct) =>
        {
            if (await UserAsync(http, users) is { EmailConfirmed: false } user) await accounts.SendVerifyAsync(user, ct);
            return Results.NoContent();
        }).RequireRateLimiting(ShopAccess.StrictLimit);
        mine.MapPost("/google/unlink", async (HttpContext http, UserManager<ShopUser> users) =>
        {
            var user = await UserAsync(http, users);
            if (!await users.HasPasswordAsync(user)) throw new ShopRuleException("Set a password first, or you couldn't sign in any more.");
            foreach (var login in await users.GetLoginsAsync(user)) await users.RemoveLoginAsync(user, login.LoginProvider, login.ProviderKey);
            await ShopAccess.SignInAsync(http, ShopAccess.Customer, user);
            return await MeAsync(user, users);
        });
        mine.MapPost("/delete", async (HttpContext http, UserManager<ShopUser> users, KidsSessions kids, CancellationToken ct) =>
        {
            var user = await UserAsync(http, users);
            if (user.IsStaff) throw new ShopRuleException("A team member's account can only be removed in the admin portal.");
            await kids.ForgetAsync(user.Id, ct); // The same account opens the kids' app.
            ShopAccounts.Ensure(await users.DeleteAsync(user)); // Orders stay without the account: the law asks for their papers.
            await http.SignOutAsync(ShopAccess.Customer);
            return Results.NoContent();
        });

        mine.MapGet("/addresses", async (HttpContext http, ShopDbContext db, CancellationToken ct) => (await db.Addresses.AsNoTracking().Where(a => a.UserId == http.Id()).OrderByDescending(a => a.IsDefault).ThenBy(a => a.Label).ToListAsync(ct)).Select(a => new { a.Id, a.Label, a.IsDefault, Address = ShopViews.Address(a.Address) }));
        mine.MapPost("/addresses", (AddressInput input, HttpContext http, ShopDbContext db, CancellationToken ct) => SaveAddressAsync(null, input, http, db, ct));
        mine.MapPut("/addresses/{id:guid}", (Guid id, AddressInput input, HttpContext http, ShopDbContext db, CancellationToken ct) => SaveAddressAsync(id, input, http, db, ct));
        mine.MapDelete("/addresses/{id:guid}", async (Guid id, HttpContext http, ShopDbContext db, CancellationToken ct) => { await db.Addresses.Where(a => a.Id == id && a.UserId == http.Id()).ExecuteDeleteAsync(ct); return Results.NoContent(); });

        mine.MapGet("/wishlist", async (HttpContext http, ShopDbContext db, CancellationToken ct) => await db.WishlistItems.AsNoTracking().Where(w => w.UserId == http.Id()).OrderByDescending(w => w.AddedAt).Select(w => w.ProductId).ToListAsync(ct));
        mine.MapPut("/wishlist/{productId:guid}", async (Guid productId, HttpContext http, ShopDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (!await db.WishlistItems.AnyAsync(w => w.UserId == http.Id() && w.ProductId == productId, ct) && await db.WishlistItems.CountAsync(w => w.UserId == http.Id(), ct) < 200)
            {
                db.WishlistItems.Add(new WishlistItem { UserId = http.Id(), ProductId = productId, AddedAt = clock.GetUtcNow() });
                await db.SaveChangesAsync(ct);
            }

            return Results.NoContent();
        });
        mine.MapDelete("/wishlist/{productId:guid}", async (Guid productId, HttpContext http, ShopDbContext db, CancellationToken ct) => { await db.WishlistItems.Where(w => w.UserId == http.Id() && w.ProductId == productId).ExecuteDeleteAsync(ct); return Results.NoContent(); });

        mine.MapGet("/cart", async (HttpContext http, ShopDbContext db, CancellationToken ct) => await db.CartItems.AsNoTracking().Where(c => c.UserId == http.Id()).Select(c => new CartLine(c.VariantId, c.Quantity)).ToListAsync(ct));
        mine.MapPut("/cart", async (List<CartLine> items, HttpContext http, ShopDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var ids = items.Take(50).Select(i => i.VariantId).ToList();
            var real = await db.Variants.Where(v => ids.Contains(v.Id)).Select(v => v.Id).ToListAsync(ct);
            await db.InTransactionAsync(async () =>
            {
                await db.Database.ExecuteSqlAsync($"SELECT 1 FROM shop.\"Users\" WHERE \"Id\" = {http.Id()} FOR UPDATE", ct); // Two tabs saving at once wait for each other.
                await db.CartItems.Where(c => c.UserId == http.Id()).ExecuteDeleteAsync(ct);
                db.CartItems.AddRange(items.Take(50).Where(i => real.Contains(i.VariantId) && i.Quantity > 0).GroupBy(i => i.VariantId).Select(g => new CartItem { UserId = http.Id(), VariantId = g.Key, Quantity = Math.Min(200, g.Max(i => i.Quantity)), UpdatedAt = clock.GetUtcNow() }));
            }, ct);
            return Results.NoContent();
        });

        mine.MapGet("/orders", async (HttpContext http, ShopDbContext db, UserManager<ShopUser> users, [AsParameters] Paging paging, CancellationToken ct) =>
        {
            var user = await UserAsync(http, users);
            return await paging.ReadAsync(Theirs(db, user).OrderByDescending(o => o.CreatedAt), o => new { o.Number, o.Status, o.CreatedAt, o.Total, Items = o.Items.Select(i => new { i.Name, i.VariantName, i.Quantity, Image = ShopViews.Picture(i.ImageUrl) }) }, ct);
        });
        mine.MapPost("/reviews/{productId:guid}", async (Guid productId, ReviewInput input, HttpContext http, ShopDbContext db, UserManager<ShopUser> users, ShopLog log, TimeProvider clock, CancellationToken ct) =>
        {
            var user = await UserAsync(http, users);
            if (input.Stars is < 1 or > 5) throw new ShopRuleException("Choose one to five stars.", "stars");
            var order = await Theirs(db, user).Where(o => o.DeliveredAt != null && o.Items.Any(i => i.ProductId == productId)).Select(o => (Guid?)o.Id).FirstOrDefaultAsync(ct) ?? throw new ShopRuleException("You can write a review when you have bought this and it has arrived.");
            var review = await db.Reviews.FirstOrDefaultAsync(r => r.ProductId == productId && r.UserId == user.Id, ct);
            if (review is null)
            {
                review = new ProductReview { ProductId = productId, UserId = user.Id };
                db.Reviews.Add(review);
            }

            (review.OrderId, review.AuthorName, review.Stars, review.Text, review.Status, review.CreatedAt) = (order, user.DisplayName.Split(' ')[0], input.Stars, ShopDb.Short(input.Text, 1900), ReviewStatus.Waiting, clock.GetUtcNow());
            log.Notice("New review", $"{input.Stars} stars from {review.AuthorName}. Look at it before customers see it.", "#/reviews");
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    private static void Buying(RouteGroupBuilder api)
    {
        api.MapPost("/checkout/quote", async (CheckoutRequest input, HttpContext http, CheckoutService checkout, UserManager<ShopUser> users, CancellationToken ct) =>
            await checkout.QuoteAsync(input, (await CustomerAsync(http, users))?.Email ?? input.Email, ct)).RequireRateLimiting(ShopAccess.WriteLimit).ClosedWithTheShop();

        api.MapPost("/checkout", async (CheckoutRequest input, HttpContext http, CheckoutService checkout, PaymentService payments, IntegrationStore integrations, ShopSettingsStore settings, OrderLinks links, UserManager<ShopUser> users, CancellationToken ct) =>
        {
            var user = await CustomerAsync(http, users);
            if (user is null && !(await settings.GetAsync(ct)).GuestCheckout)
            {
                return ShopAccess.Problem(StatusCodes.Status401Unauthorized, "Please sign in to order.");
            }

            input = input with { Email = user?.Email ?? input.Email };
            if (!(await integrations.GetAsync(IntegrationStore.Razorpay, ct)).Ready && (await checkout.QuoteAsync(input, input.Email, ct)).Total > 0)
            {
                throw new ShopRuleException("Paying online isn't set up yet, so the shop can't take orders.");
            }

            var order = await checkout.PlaceAsync(input, user?.Id, ct);
            var (pay, problem) = await PayAsync(payments, order.Id, ct);
            return Results.Ok(new { order.Number, Token = links.Token(order), Pay = pay, Problem = problem });
        }).RequireRateLimiting(ShopAccess.StrictLimit).ClosedWithTheShop();

        var orders = api.MapGroup("/orders").RequireRateLimiting(ShopAccess.WriteLimit).WithTags("Orders");

        // An order opens for its signed-in buyer or with the key from the confirmation email. The number alone isn't enough.
        orders.MapGet("/{number}", async (string number, string? t, HttpContext http, OrderDoor door, ShopDbContext db, ShopSettingsStore settings, OrderLinks links, TimeProvider clock, CancellationToken ct) =>
        {
            var order = await door.OpenAsync(http, number, t, ct);
            return ShopViews.Order(order,
                await db.Shipments.AsNoTracking().Include(s => s.Events).Where(s => s.OrderId == order.Id).ToListAsync(ct), await db.Returns.AsNoTracking().Where(r => r.OrderId == order.Id).ToListAsync(ct), await db.Refunds.AsNoTracking().Where(r => r.OrderId == order.Id).ToListAsync(ct),
                await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.OrderId == order.Id && i.Kind == InvoiceKind.Invoice, ct), await settings.GetAsync(ct), links.Token(order), clock.GetUtcNow());
        });
        orders.MapPost("/track", async (FindOrder input, ShopDbContext db, OrderLinks links, CancellationToken ct) =>
        {
            var number = ShopDb.Short(input.Number, 20).ToUpperInvariant();
            if (number.StartsWith("EN-", StringComparison.Ordinal))
            {
                var enquiry = await db.Enquiries.AsNoTracking().FirstOrDefaultAsync(e => e.Number == number, ct);
                if (enquiry is not null && SameContact(input.Contact, enquiry.Contact, enquiry.Contact))
                {
                    var offer = enquiry.OrderId is null ? null : await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == enquiry.OrderId, ct);
                    return Results.Ok(new { Enquiry = ShopViews.Enquiry(enquiry, offer?.Number, offer is null ? null : links.Token(offer)) });
                }
            }
            else if (await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Number == number, ct) is { } order && SameContact(input.Contact, order.Email, order.Address.Phone))
            {
                return Results.Ok(new { order.Number, Token = links.Token(order) });
            }

            return ShopAccess.Problem(StatusCodes.Status404NotFound, "We found nothing with this number and this phone or email.");
        }).RequireRateLimiting(ShopAccess.StrictLimit);
        orders.MapPost("/{number}/pay", async (string number, string? t, HttpContext http, OrderDoor door, PaymentService payments, CancellationToken ct) =>
        {
            var (pay, problem) = await PayAsync(payments, (await door.OpenAsync(http, number, t, ct)).Id, ct);
            return pay is null ? throw new ShopRuleException(problem!) : pay;
        });
        orders.MapPost("/{number}/verify", async (string number, string? t, PaidInput input, HttpContext http, OrderDoor door, PaymentService payments, CancellationToken ct) =>
        {
            await payments.VerifyAsync((await door.OpenAsync(http, number, t, ct)).Id, input.RazorpayOrderId ?? "", input.RazorpayPaymentId ?? "", input.RazorpaySignature ?? "", ct);
            return Results.NoContent();
        });
        orders.MapPost("/{number}/cancel", async (string number, string? t, ReasonInput input, HttpContext http, OrderDoor door, PaymentService payments, CancellationToken ct) =>
        {
            await payments.CancelAsync((await door.OpenAsync(http, number, t, ct)).Id, "customer", ShopDb.Short(input.Reason, 400) is { Length: > 0 } reason ? reason : "Cancelled by the customer", byCustomer: true, ct);
            return Results.NoContent();
        });
        orders.MapPost("/{number}/return", async (string number, string? t, ReasonInput input, HttpContext http, OrderDoor door, OrderService service, CancellationToken ct) =>
        {
            await service.AskReturnAsync((await door.OpenAsync(http, number, t, ct)).Id, input.Reason ?? "", ct);
            return Results.NoContent();
        });
        orders.MapGet("/{number}/invoice", async (string number, string? t, HttpContext http, OrderDoor door, ShopDbContext db, CancellationToken ct) =>
        {
            var order = await door.OpenAsync(http, number, t, ct);
            var invoice = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.OrderId == order.Id && i.Kind == InvoiceKind.Invoice, ct) ?? throw new ShopRuleException("The invoice comes when the order is paid.");
            return Results.File(InvoiceService.Pdf(invoice), "application/pdf", $"{invoice.Number.Replace('/', '-')}.pdf");
        });
        orders.MapGet("/{number}/files/{item:guid}", async (string number, Guid item, string? t, HttpContext http, OrderDoor door, IFileStore files, CancellationToken ct) =>
        {
            var order = await door.OpenAsync(http, number, t, ct);
            var line = order.Items.Find(i => i.Id == item && i.IsDigital);
            if (line?.DigitalFile is not { } path || !ShopViews.MayDownload(order.Status) || !files.Exists(path))
            {
                throw new ShopRuleException("This file isn't ready to download.");
            }

            return Results.File(files.OpenRead(path), "application/pdf", $"{CatalogService.Slug(line.Name)}.pdf", enableRangeProcessing: true);
        });
    }

    private static void Webhooks(RouteGroupBuilder api)
    {
        const int most = 1024 * 1024;
        api.MapPost("/payments/webhooks/razorpay", async (HttpContext http, PaymentService payments, CancellationToken ct) =>
            await BodyAsync(http, most, ct) is { } body && await payments.WebhookAsync(body, http.Request.Headers["X-Razorpay-Signature"].ToString(), http.Request.Headers["x-razorpay-event-id"], ct) ? Results.Ok() : Results.Unauthorized()).WithTags("Webhooks");
        api.MapPost("/shipping/webhooks/{name:regex(^(parcel|express)$)}", async (string name, HttpContext http, ShippingService shipping, CancellationToken ct) =>
            await BodyAsync(http, most, ct) is { } body && await shipping.WebhookAsync(name == "parcel" ? IntegrationStore.Shiprocket : IntegrationStore.Delhivery, body, http.Request.Headers["x-api-key"], ct) ? Results.Ok() : Results.Unauthorized()).WithTags("Webhooks");
    }

    private static async Task<byte[]?> BodyAsync(HttpContext http, int most, CancellationToken ct)
    {
        using var memory = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await http.Request.Body.ReadAsync(buffer, ct)) > 0)
        {
            if (memory.Length + read > most) return null;
            memory.Write(buffer, 0, read);
        }

        return memory.Length == 0 ? null : memory.ToArray();
    }

    private static async Task<(PayStart? Pay, string? Problem)> PayAsync(PaymentService payments, Guid orderId, CancellationToken ct)
    {
        try
        {
            return (await payments.StartAsync(orderId, ct), null);
        }
        catch (IntegrationException)
        {
            return (null, "The payment company doesn't answer right now. Your order is kept: try again in a minute.");
        }
    }

    /// <summary>The products on sale, with everything a view needs.</summary>
    public static IQueryable<Product> Shown(ShopDbContext db) =>
        db.Products.AsNoTracking().Include(p => p.Images).Include(p => p.Category).Include(p => p.Variants).ThenInclude(v => v.Parts).AsSplitQuery().Where(p => p.Status == ProductStatus.Active && p.Category!.Active);

    private static Task<Dictionary<Guid, (string Slug, Guid? Parent)>> TreeAsync(ShopDbContext db, CancellationToken ct) => db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => (c.Slug, c.ParentId), ct);

    // This category's short name and those of all above it, up to the shelf.
    private static List<string> Up(Dictionary<Guid, (string Slug, Guid? Parent)> tree, Guid id)
    {
        var way = new List<string>();
        for (Guid? at = id; at is { } now && tree.TryGetValue(now, out var c) && way.Count < 10; at = c.Parent) way.Add(c.Slug);
        return way;
    }

    private static async Task<List<object>> ViewsAsync(ShopDbContext db, StockService stock, Dictionary<Guid, (string Slug, Guid? Parent)> tree, IReadOnlyList<Product> products, CancellationToken ct)
    {
        var free = await stock.AvailableAsync([.. products.SelectMany(p => p.Variants).Where(v => !v.IsDigital).Select(v => v.Id)], ct);
        var ids = products.Select(p => p.Id).ToList();
        var stars = await db.Reviews.AsNoTracking().Where(r => ids.Contains(r.ProductId) && r.Status == ReviewStatus.Shown).GroupBy(r => r.ProductId).Select(g => new { g.Key, Average = g.Average(r => r.Stars), Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => (Math.Round(g.Average, 1), g.Count), ct);
        return [.. products.Select(p => ShopViews.Product(p, Up(tree, p.CategoryId).LastOrDefault() ?? "", free, stars.TryGetValue(p.Id, out var s) ? s : null))];
    }

    /// <summary>A customer's own orders. Orders made as a guest count too, once the email address is proven.</summary>
    public static IQueryable<Order> Theirs(ShopDbContext db, ShopUser user) =>
        db.Orders.AsNoTracking().Include(o => o.Items).Where(o => o.UserId == user.Id || (user.EmailConfirmed && o.UserId == null && o.Email == user.Email));

    private static async Task<object> SaveAddressAsync(Guid? id, AddressInput input, HttpContext http, ShopDbContext db, CancellationToken ct)
    {
        var address = CheckoutService.Address(input.Address, needsDelivery: true);
        return await db.InTransactionAsync(async () =>
        {
            var all = await db.Addresses.Where(a => a.UserId == http.Id()).ToListAsync(ct);
            var row = all.Find(a => a.Id == id);
            if (row is null)
            {
                if (id is not null) throw new ShopRuleException("There is no such address.");
                if (all.Count >= 20) throw new ShopRuleException("You can save up to 20 addresses.");
                row = new CustomerAddress { UserId = http.Id() };
                db.Addresses.Add(row);
            }

            (row.Label, row.Address) = (ShopDb.Short(input.Label, 40), address);
            row.IsDefault = input.IsDefault || all.TrueForAll(a => !a.IsDefault || a.Id == row.Id);
            foreach (var other in all.Where(a => a.Id != row.Id && row.IsDefault)) other.IsDefault = false;
            return new { row.Id };
        }, ct);
    }

    private static async Task<ShopUser> UserAsync(HttpContext http, UserManager<ShopUser> users) => await users.FindByIdAsync(http.Id()) ?? throw new ShopRuleException("Please sign in again.");

    private static async Task<ShopUser?> CustomerAsync(HttpContext http, UserManager<ShopUser> users) => await http.CustomerIdAsync() is { } id ? await users.FindByIdAsync(id) : null;

    private static async Task<object> MeAsync(ShopUser user, UserManager<ShopUser> users) => Me(user, await users.HasPasswordAsync(user), (await users.GetLoginsAsync(user)).Any(l => l.LoginProvider == GoogleSignIn.Provider));

    private static object Me(ShopUser user, bool hasPassword, bool google) => new { user.Email, Name = user.DisplayName, Phone = user.PhoneNumber, user.EmailConfirmed, HasPassword = hasPassword, Google = google, user.PictureUrl };

    private static bool SameContact(string? typed, string email, string phone)
    {
        typed = typed?.Trim() ?? "";
        var (a, b) = (Digits(typed), Digits(phone));
        return typed.Contains('@') ? typed.Equals(email, StringComparison.OrdinalIgnoreCase) : a.Length >= 10 && b.Length >= 10 && a[^10..] == b[^10..];
    }

    private static string Digits(string? text) => new([.. (text ?? "").Where(char.IsAsciiDigit)]);
}

/// <summary>Finds an order for someone who may see it.</summary>
public sealed class OrderDoor(ShopDbContext db, OrderLinks links, UserManager<ShopUser> users)
{
    public async Task<Order> OpenAsync(HttpContext http, string number, string? token, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.Events).FirstOrDefaultAsync(o => o.Number == number, cancellationToken);
        if (order is not null && !links.Fits(order, token))
        {
            var user = await http.CustomerIdAsync() is { } id ? await users.FindByIdAsync(id) : null;
            if (user is null || (order.UserId != user.Id && !(order.UserId is null && user.EmailConfirmed && order.Email == user.Email)))
            {
                order = null;
            }
        }

        return order ?? throw new ShopRuleException("We can't show this order. Open the link in your email, or use “Track an order”.");
    }
}
