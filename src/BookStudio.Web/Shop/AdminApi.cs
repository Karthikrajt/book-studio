using System.Security.Claims;
using System.Text.Json;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Push;
using BookStudio.Infrastructure.Shop;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace BookStudio.Web.Shop;

/// <summary>The team's side of the shop's API: /api/v1/admin. Every address names the permission it needs. The other half,
/// for goods and stock, is in <see cref="AdminGoodsApi"/>.</summary>
public static class AdminApi
{
    public sealed record CodeInput(string? Code);
    public sealed record PushInput(string? Endpoint, string? PublicKey, string? AuthSecret);
    public sealed record MoveInput(OrderStatus To, string? Note);
    public sealed record ReturnInput(bool Approve, string? Answer);
    public sealed record ReceiveInput(Dictionary<Guid, int>? Damaged);
    public sealed record RefundInput(decimal Amount, string? Reason);
    public sealed record AwbInput(string? CourierId);
    public sealed record PickupInput(DateTimeOffset At);
    public sealed record SayInput(ShipmentStatus Status);
    public sealed record ReviewInput(ReviewStatus Status, string? Reply);
    public sealed record AnswerInput(EnquiryStatus Status, string? Note, string? Answer);
    public sealed record OfferInput(string Email, PostalAddress Address, List<OfferLine> Lines, decimal Delivery, int DaysToPay, string? Note);
    public sealed record StaffInput(string? Email, string? Name, List<string> Roles);
    public sealed record RoleInput(string? Name, List<string> Permissions);
    public sealed record ConnectionInput(bool Enabled, bool Live, Dictionary<string, string?> Values);
    public sealed record TemplateInput(string? Subject, string? Body, bool Enabled);
    public sealed record TestMail(string? To);
    public sealed record ContentInput(Dictionary<string, string> Policies, List<ShopQuestion> Questions, List<string> HomeSections, List<string> HiddenSections);

    public static void MapAdminApi(this IEndpointRouteBuilder app)
    {
        SignIn(app.MapGroup("/api/v1/admin/auth").AllowAnonymous().RequireRateLimiting(ShopAccess.StrictLimit).WithTags("Admin sign-in"));
        app.MapGet("/api/v1/admin/me", MeAsync).RequireAuthorization(ShopAccess.CodeNeeded).WithTags("Admin sign-in");
        var api = app.MapGroup("/api/v1/admin").RequireAuthorization(ShopAccess.Admin);
        // An admin who still has to set up the authenticator can do only that.
        api.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var own = http.Request.Path.StartsWithSegments("/api/v1/admin/own");
            return !own && await MustSetUpCodeAsync(http) ? ShopAccess.Problem(StatusCodes.Status403Forbidden, "Set up your authenticator app first.") : await next(context);
        });
        Own(api.MapGroup("/own").WithTags("Admin sign-in"));
        Front(api);
        Orders(api);
        Money(api);
        Shipping(api);
        People(api);
        Setup(api);
        api.MapAdminGoods();
    }

    private static async Task<bool> MustSetUpCodeAsync(HttpContext http)
    {
        var settings = await http.RequestServices.GetRequiredService<ShopSettingsStore>().GetAsync(http.RequestAborted);
        return settings.AdminsNeedCode && !await http.RequestServices.GetRequiredService<ShopDbContext>().Users.AnyAsync(u => u.Id == http.Id() && u.TwoFactorEnabled, http.RequestAborted);
    }

    private static async Task<object> MeAsync(HttpContext http, ShopDbContext db, IntegrationStore integrations, ShopSettingsStore settings, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == http.Id(), ct);
        var pending = http.User.HasClaim(ShopAccess.CodeNeeded, "yes");
        return new
        {
            user.Email, Name = user.DisplayName, user.TwoFactorEnabled, CodeNeeded = pending, MustSetUpCode = !pending && await MustSetUpCodeAsync(http), HasPassword = user.PasswordHash is not null,
            Permissions = pending ? [] : http.User.FindAll(ShopRole.PermissionClaim).Select(c => c.Value).ToList(), Google = (await integrations.GetAsync(IntegrationStore.Google, ct)).Ready,
            BuysFromSuppliers = !pending && (await settings.GetAsync(ct)).BuysFromSuppliers,
        };
    }

    private static void SignIn(RouteGroupBuilder auth)
    {
        auth.MapPost("/login", async (ShopApi.SignIn input, HttpContext http, ShopAccounts accounts, CancellationToken ct) =>
        {
            var user = await accounts.CheckAsync(input.Email, input.Password, admin: true, http.Ip(), ct);
            await ShopAccess.SignInAsync(http, ShopAccess.Admin, user, codeNeeded: user.TwoFactorEnabled, remember: false);
            if (!user.TwoFactorEnabled) await accounts.SignedInAsync(user, http.Ip(), admin: true, "Password", ct);
            return new { CodeNeeded = user.TwoFactorEnabled };
        });
        auth.MapPost("/code", async (CodeInput input, HttpContext http, ShopAccounts accounts, UserManager<ShopUser> users, CancellationToken ct) =>
        {
            var user = await users.FindByIdAsync(http.Id()) ?? throw new ShopRuleException("Please sign in again.");
            await accounts.CheckCodeAsync(user, input.Code, http.Ip(), ct);
            await ShopAccess.SignInAsync(http, ShopAccess.Admin, user, remember: false);
            await accounts.SignedInAsync(user, http.Ip(), admin: true, "Password or Google, and code", ct);
            return Results.NoContent();
        }).RequireAuthorization(ShopAccess.CodeNeeded);
        auth.MapPost("/logout", async (HttpContext http) => { await http.SignOutAsync(ShopAccess.Admin); return Results.NoContent(); });
        auth.MapPost("/forgot", async (ShopApi.Register input, ShopAccounts accounts, CancellationToken ct) => { await accounts.ForgotAsync(input.Email, admin: true, ct); return Results.NoContent(); });
        auth.MapPost("/reset", async (ShopApi.LinkToken input, HttpContext http, ShopAccounts accounts, CancellationToken ct) => { await accounts.ResetAsync(input.User, input.Token, input.Password, http.Ip(), ct); return Results.NoContent(); });
        auth.MapGet("/options", async (IntegrationStore integrations, CancellationToken ct) => new { Google = (await integrations.GetAsync(IntegrationStore.Google, ct)).Ready });
    }

    private static void Own(RouteGroupBuilder own)
    {
        own.MapPost("/password", async (ShopApi.PasswordInput input, HttpContext http, UserManager<ShopUser> users, ShopLog log, ShopDbContext db, CancellationToken ct) =>
        {
            var user = await UserAsync(users, http.Id());
            ShopAccounts.Ensure(await users.HasPasswordAsync(user) ? await users.ChangePasswordAsync(user, input.Current ?? "", input.New ?? "") : await users.AddPasswordAsync(user, input.New ?? ""));
            log.Audit(http.By(), "Password changed", "Admin portal", null, http.Ip());
            await db.SaveChangesAsync(ct);
            await ShopAccess.SignInAsync(http, ShopAccess.Admin, user, remember: false);
            return Results.NoContent();
        }).RequireRateLimiting(ShopAccess.StrictLimit);
        own.MapPost("/code/start", async (HttpContext http, UserManager<ShopUser> users) =>
        {
            var user = await UserAsync(users, http.Id());
            if (user.TwoFactorEnabled) throw new ShopRuleException("Your authenticator is on already.");
            await users.ResetAuthenticatorKeyAsync(user);
            await ShopAccess.SignInAsync(http, ShopAccess.Admin, user, remember: false); // The new key signs older cookies out.
            var key = (await users.GetAuthenticatorKeyAsync(user))!;
            var uri = $"otpauth://totp/{Uri.EscapeDataString($"Shop admin:{user.Email}")}?secret={key}&issuer={Uri.EscapeDataString("Shop admin")}&digits=6";
            using var data = new QRCodeGenerator().CreateQrCode(uri, QRCodeGenerator.ECCLevel.M);
            return new { Key = key, Picture = "data:image/svg+xml;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(new SvgQRCode(data).GetGraphic(5))) };
        });
        own.MapPost("/code/confirm", async (CodeInput input, HttpContext http, UserManager<ShopUser> users, ShopAccounts accounts, ShopLog log, ShopDbContext db, CancellationToken ct) =>
        {
            var user = await UserAsync(users, http.Id());
            await accounts.CheckCodeAsync(user, input.Code, http.Ip(), ct);
            ShopAccounts.Ensure(await users.SetTwoFactorEnabledAsync(user, true));
            log.Audit(http.By(), "Authenticator switched on", "Admin portal", null, http.Ip());
            await db.SaveChangesAsync(ct);
            await ShopAccess.SignInAsync(http, ShopAccess.Admin, user, remember: false);
            return Results.NoContent();
        }).RequireRateLimiting(ShopAccess.StrictLimit);
        own.MapPost("/code/off", async (CodeInput input, HttpContext http, UserManager<ShopUser> users, ShopAccounts accounts, ShopLog log, ShopDbContext db, CancellationToken ct) =>
        {
            var user = await UserAsync(users, http.Id());
            await accounts.CheckCodeAsync(user, input.Code, http.Ip(), ct);
            ShopAccounts.Ensure(await users.SetTwoFactorEnabledAsync(user, false));
            log.Audit(http.By(), "Authenticator switched off", "Admin portal", null, http.Ip());
            await db.SaveChangesAsync(ct);
            await ShopAccess.SignInAsync(http, ShopAccess.Admin, user, remember: false);
            return Results.NoContent();
        }).RequireRateLimiting(ShopAccess.StrictLimit);
    }

    private static void Front(RouteGroupBuilder api)
    {
        api.MapGet("/dashboard", async (ShopReports reports, ShopSettingsStore settings, ShopDbContext db, DateOnly? from, DateOnly? to, CancellationToken ct) =>
        {
            var (start, end) = Days(reports, from, to);
            var store = await settings.GetAsync(ct);
            return new { From = start, To = end, Numbers = await reports.DashboardAsync(start, end, ct), store.Open, Missing = await MissingAsync(store, db, ct) };
        }).Needs(Permissions.Dashboard).WithTags("Dashboard");
        api.MapGet("/notices", async (ShopDbContext db, CancellationToken ct) => new { Unread = await db.Notices.CountAsync(n => n.ReadAt == null, ct), Items = await db.Notices.AsNoTracking().OrderByDescending(n => n.At).Take(60).ToListAsync(ct) }).WithTags("Notifications");
        api.MapPost("/notices/read", async (ShopDbContext db, TimeProvider clock, CancellationToken ct) => { await db.Notices.Where(n => n.ReadAt == null).ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, clock.GetUtcNow()), ct); return Results.NoContent(); }).WithTags("Notifications");
        // Notifications on the person's own phone and computer. The device's address is sent in the body, so that no log keeps it.
        api.MapPost("/push/look", async (PushInput input, HttpContext http, ShopDbContext db, PushSender sender, CancellationToken ct) =>
        {
            var mine = await db.PushDevices.Where(d => d.UserId == http.Id()).Select(d => d.Endpoint).ToListAsync(ct);
            return new { Key = await sender.PublicKeyAsync(ct), Here = mine.Contains(input.Endpoint ?? ""), Others = mine.Count(e => e != input.Endpoint) };
        }).WithTags("Notifications");
        api.MapPost("/push/on", async (PushInput input, HttpContext http, ShopDbContext db, PushSender sender, CancellationToken ct) =>
            await sender.AddAsync(db, http.Id(), input.Endpoint, input.PublicKey, input.AuthSecret, ct) ? Results.NoContent() : throw new ShopRuleException("This browser’s notification service isn’t one we know, so it was not switched on.")).WithTags("Notifications");
        api.MapPost("/push/off", async (PushInput input, HttpContext http, ShopDbContext db, CancellationToken ct) => { await PushSender.RemoveAsync(db, http.Id(), input.Endpoint, ct); return Results.NoContent(); }).WithTags("Notifications");
        api.MapPost("/push/test", async (PushInput input, HttpContext http, ShopDbContext db, PushSender sender, CancellationToken ct) =>
        {
            var device = await db.PushDevices.AsNoTracking().FirstOrDefaultAsync(d => d.UserId == http.Id() && d.Endpoint == input.Endpoint, ct);
            var result = device is null ? PushResult.Gone : await sender.SendAsync(db, device, new("Shop admin", "Notifications work on this device.", "/admin/#/notices", "test"), ct);
            return result switch
            {
                PushResult.Sent => Results.NoContent(),
                PushResult.Gone => throw new ShopRuleException("This device was switched off. Turn it on again."),
                _ => throw new ShopRuleException("The notification service didn’t take it. Turn it off here, turn it on again and send another test."),
            };
        }).RequireRateLimiting(ShopAccess.StrictLimit).WithTags("Notifications");
        api.MapGet("/reports", () => ShopReports.Kinds.Select(k => new { k.Key, Title = k.Value })).Needs(Permissions.Reports).WithTags("Reports");
        api.MapGet("/reports/{kind}", async (string kind, ShopReports reports, DateOnly? from, DateOnly? to, CancellationToken ct) => { var (start, end) = Days(reports, from, to); return await reports.ReportAsync(kind, start, end, ct); }).Needs(Permissions.Reports).WithTags("Reports");
        api.MapGet("/reports/{kind}/csv", async (string kind, ShopReports reports, DateOnly? from, DateOnly? to, CancellationToken ct) =>
        {
            var (start, end) = Days(reports, from, to);
            return Results.File(ShopReports.Csv(await reports.ReportAsync(kind, start, end, ct)), "text/csv; charset=utf-8", $"{kind}-{start:yyyy-MM-dd}-{end:yyyy-MM-dd}.csv");
        }).Needs(Permissions.Reports).WithTags("Reports");
        api.MapGet("/audit", async (ShopDbContext db, [AsParameters] Paging paging, CancellationToken ct) =>
        {
            var query = db.Audit.AsNoTracking().AsQueryable();
            if (paging.Like is { } like) query = query.Where(a => EF.Functions.ILike(a.By, like, "\\") || EF.Functions.ILike(a.Action, like, "\\") || EF.Functions.ILike(a.Target, like, "\\"));
            return await paging.ReadAsync(query.OrderByDescending(a => a.At), a => a, ct);
        }).Needs(Permissions.Audit).WithTags("Log");
    }

    /// <summary>What still stops the shop from opening.</summary>
    internal static async Task<List<string>> MissingAsync(StoreSettings store, ShopDbContext db, CancellationToken ct)
    {
        var missing = store.MissingToOpen().ToList();
        if (!await db.Products.AnyAsync(p => p.Status == ProductStatus.Active, ct)) missing.Add("At least one product on sale");
        return missing;
    }

    private static (DateOnly From, DateOnly To) Days(ShopReports reports, DateOnly? from, DateOnly? to)
    {
        var end = to ?? reports.Today;
        var start = from ?? end.AddDays(-29);
        return start <= end && end.DayNumber - start.DayNumber <= 400 ? (start, end) : throw new ShopRuleException("Choose a time of at most 400 days.");
    }

    private static void Orders(RouteGroupBuilder api)
    {
        var orders = api.MapGroup("/orders").WithTags("Admin orders");
        orders.MapGet("/", async (ShopDbContext db, [AsParameters] Paging paging, OrderStatus? status, DateOnly? from, DateOnly? to, string? customer, CancellationToken ct) =>
        {
            var query = db.Orders.AsNoTracking().Include(o => o.Items).AsQueryable();
            if (status is not null) query = query.Where(o => o.Status == status);
            if (customer is { Length: > 0 }) query = query.Where(o => o.UserId == customer);
            if (from is { } f) { var start = ShopReports.Span(f, f).From; query = query.Where(o => o.CreatedAt >= start); }
            if (to is { } t) { var end = ShopReports.Span(t, t).To; query = query.Where(o => o.CreatedAt < end); }
            if (paging.Like is { } like) query = query.Where(o => EF.Functions.ILike(o.Number, like, "\\") || EF.Functions.ILike(o.Email, like, "\\") || EF.Functions.ILike(o.Address.Name, like, "\\") || EF.Functions.ILike(o.Address.Phone, like, "\\"));
            return await paging.ReadAsync(query.OrderByDescending(o => o.CreatedAt), o => new { o.Id, o.Number, o.Status, o.CreatedAt, o.Address.Name, o.Email, o.Address.City, o.Total, o.Paid, o.Refunded, o.NeedsDelivery, Pieces = o.Items.Sum(i => i.Quantity) }, ct);
        }).Needs(Permissions.Orders);
        orders.MapGet("/{id:guid}", OrderAsync).Needs(Permissions.Orders);
        orders.MapPost("/{id:guid}/move", async (Guid id, MoveInput input, HttpContext http, OrderService service, ShopLog log, ShopDbContext db, CancellationToken ct) =>
        {
            await service.MoveAsync(id, input.To, http.By(), input.Note is null ? null : ShopDb.Short(input.Note, 500), ct);
            log.Audit(http.By(), "Order moved", await NumberAsync(db, id, ct), input.To.ToString(), http.Ip());
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).Needs(Permissions.OrdersEdit);
        orders.MapPost("/{id:guid}/cancel", async (Guid id, ShopApi.ReasonInput input, HttpContext http, PaymentService payments, ShopLog log, ShopDbContext db, CancellationToken ct) =>
        {
            var reason = ShopDb.Short(input.Reason, 280);
            if (reason.Length == 0) throw new ShopRuleException("Write why.", "reason");
            if (await db.Orders.AnyAsync(o => o.Id == id && o.Paid > o.Refunded, ct) && !http.May(Permissions.Refund)) return ShopAccess.Problem(StatusCodes.Status403Forbidden, "This order is paid. Only someone who may send refunds can cancel it.");
            await payments.CancelAsync(id, http.By(), reason, byCustomer: false, ct);
            log.Audit(http.By(), "Order cancelled", await NumberAsync(db, id, ct), reason, http.Ip());
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).Needs(Permissions.OrdersEdit);
        orders.MapGet("/{id:guid}/papers/{paper:guid}", async (Guid id, Guid paper, ShopDbContext db, CancellationToken ct) =>
        {
            var invoice = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == paper && i.OrderId == id, ct) ?? throw new ShopRuleException("There is no such invoice.");
            return Results.File(InvoiceService.Pdf(invoice), "application/pdf", $"{invoice.Number.Replace('/', '-')}.pdf");
        }).Needs(Permissions.Orders);
        api.MapGet("/returns", async (ShopDbContext db, [AsParameters] Paging paging, ReturnStatus? status, CancellationToken ct) =>
            await paging.ReadAsync(db.Returns.AsNoTracking().Include(r => r.Order).Where(r => status == null || r.Status == status).OrderByDescending(r => r.CreatedAt), r => new { r.Id, r.OrderId, r.Order!.Number, r.Order.Address.Name, r.Reason, r.Status, r.Answer, r.CreatedAt }, ct)).Needs(Permissions.Orders).WithTags("Admin orders");
        api.MapPost("/returns/{id:guid}/answer", async (Guid id, ReturnInput input, HttpContext http, OrderService service, CancellationToken ct) => { await service.AnswerReturnAsync(id, input.Approve, ShopDb.Short(input.Answer, 900), http.By(), ct); return Results.NoContent(); }).Needs(Permissions.OrdersEdit).WithTags("Admin orders");
        api.MapPost("/returns/{id:guid}/receive", async (Guid id, ReceiveInput input, HttpContext http, OrderService service, CancellationToken ct) => { await service.ReceiveReturnAsync(id, input.Damaged ?? [], http.By(), ct); return Results.NoContent(); }).Needs(Permissions.OrdersEdit).WithTags("Admin orders");
        api.MapGet("/invoices", async (ShopDbContext db, [AsParameters] Paging paging, CancellationToken ct) =>
        {
            var query = db.Invoices.AsNoTracking().AsQueryable();
            if (paging.Like is { } like) query = query.Where(i => EF.Functions.ILike(i.Number, like, "\\"));
            return await paging.ReadAsync(query.OrderByDescending(i => i.IssuedAt), i => new { i.Id, i.Number, i.Kind, i.OrderId, Order = InvoiceService.Read(i).OrderNumber, Buyer = InvoiceService.Read(i).BuyerName, i.Amount, i.IssuedAt }, ct);
        }).Needs(Permissions.Orders).WithTags("Admin orders");
    }

    private static async Task<object> OrderAsync(Guid id, ShopDbContext db, HttpContext http, ShippingService shipping, CancellationToken ct)
    {
        var o = await db.Orders.AsNoTracking().Include(x => x.Items).Include(x => x.Events).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such order.");
        var parcels = await db.Shipments.AsNoTracking().Include(s => s.Events).Include(s => s.Items).Include(s => s.Warehouse).Where(s => s.OrderId == id).OrderBy(s => s.CreatedAt).ToListAsync(ct);
        var held = await db.Reservations.AsNoTracking().Where(r => r.OrderId == id).ToListAsync(ct);
        var parts = held.Select(r => r.VariantId).Distinct().ToList();
        var names = await db.Variants.AsNoTracking().Where(v => parts.Contains(v.Id)).Select(v => new { v.Id, Name = v.Product!.Name + ", " + v.Name }).ToDictionaryAsync(v => v.Id, v => v.Name, ct);
        return new
        {
            o.Id, o.Number, o.Status, o.CreatedAt, o.ConfirmedAt, o.DeliveredAt, o.ExpiresAt, o.UserId, o.Email, Address = ShopViews.Address(o.Address), o.BuyerGstin, o.CancelReason, o.Subtotal, o.Discount, o.CouponCode, o.Shipping, o.ShippingTax, o.ShippingOption, o.Tax, o.Total, o.Paid, o.Refunded, o.CustomerNote, o.EnquiryId, o.NeedsDelivery,
            Next = OrderStatusRules.NextStatuses(o.Status).Where(s => (s is OrderStatus.Processing or OrderStatus.Packed or OrderStatus.Shipped || (s == OrderStatus.Delivered && (!o.NeedsDelivery || o.Status == OrderStatus.Shipped))) && o.Status is not OrderStatus.ReturnRequested),
            CanCancel = OrderStatusRules.CanMove(o.Status, OrderStatus.Cancelled), Refundable = http.May(Permissions.Refund) ? o.Paid - o.Refunded : 0,
            Items = o.Items.Select(i => new { i.Id, i.ProductId, i.VariantId, i.Name, i.VariantName, i.Sku, i.HsnCode, i.IsDigital, i.WeightGrams, i.Quantity, i.UnitPrice, i.Discount, i.TaxRate, i.Taxable, i.Cgst, i.Sgst, i.Igst, i.Total, Image = ShopViews.Picture(i.ImageUrl) }),
            Pieces = held.Select(r => new { r.VariantId, Name = names.GetValueOrDefault(r.VariantId), r.WarehouseId, r.Quantity, r.Status }), History = o.Events.OrderBy(e => e.At).Select(e => new { e.From, e.To, e.By, e.Note, e.At }), Parcels = parcels.Select(s => Parcel(s, shipping)),
            Payments = http.May(Permissions.Payments) ? await db.Payments.AsNoTracking().Where(p => p.OrderId == id).OrderBy(p => p.CreatedAt).Select(p => new { p.Id, p.ProviderOrderId, p.ProviderPaymentId, p.Method, p.Amount, p.Refunded, p.Status, p.Error, p.Live, p.CreatedAt, p.CapturedAt }).ToListAsync(ct) : [],
            Refunds = await db.Refunds.AsNoTracking().Where(r => r.OrderId == id).OrderBy(r => r.CreatedAt).Select(r => new { r.Id, r.Amount, r.Reason, r.Status, r.Error, r.By, r.ProviderRefundId, r.CreatedAt }).ToListAsync(ct),
            Returns = await db.Returns.AsNoTracking().Where(r => r.OrderId == id).OrderBy(r => r.CreatedAt).Select(r => new { r.Id, r.Reason, r.Status, r.Answer, r.CreatedAt }).ToListAsync(ct),
            Papers = await db.Invoices.AsNoTracking().Where(i => i.OrderId == id).OrderBy(i => i.IssuedAt).Select(i => new { i.Id, i.Kind, i.Number, i.Amount, i.IssuedAt }).ToListAsync(ct),
            Emails = await db.Emails.AsNoTracking().Where(e => e.OrderId == id).OrderBy(e => e.CreatedAt).Select(e => new { e.Id, e.Subject, e.Status, e.CreatedAt, e.SentAt }).ToListAsync(ct),
        };
    }

    private static object Parcel(Shipment s, ShippingService shipping)
    {
        var provider = shipping.Provider(s.Provider);
        var can = provider.Can;
        bool May(ShippingCan c, bool now) => can.HasFlag(c) && now;
        var steps = new List<string>();
        if (s.Status == ShipmentStatus.Pending) steps.Add("send");
        if (May(ShippingCan.ChooseCourier, s.Status == ShipmentStatus.ShipmentCreated)) steps.Add("awb");
        if (May(ShippingCan.Label, s.Awb is not null && !ShipmentRules.IsOver(s.Status))) steps.Add("label");
        if (May(ShippingCan.Pickup, s.Status == ShipmentStatus.AwbGenerated)) steps.Add("pickup");
        if (May(ShippingCan.Manifest, s.Status == ShipmentStatus.PickupScheduled)) steps.Add("manifest");
        if (May(ShippingCan.Track, s.Awb is not null && !ShipmentRules.IsOver(s.Status))) steps.Add("track");
        if (!ShipmentRules.HasLeft(s.Status)) steps.Add("cancel");
        return new
        {
            s.Id, s.OrderId, s.Provider, ProviderName = provider.Name, s.Status, s.IsReturn, Warehouse = s.Warehouse?.Name, s.ProviderOrderId, s.ProviderShipmentId, s.Awb, s.CourierName, s.TrackingUrl, s.LabelUrl, s.ManifestUrl, s.PickupAt, s.WeightGrams, s.LengthCm, s.WidthCm, s.HeightCm, s.Cost, s.LastError, s.CreatedAt, s.DeliveredAt, s.TrackedAt,
            Items = s.Items.Select(i => new { i.OrderItemId, i.Quantity }), News = s.Events.OrderByDescending(e => e.At).Select(e => new { e.Status, e.Words, e.Place, e.At }), Steps = steps,
            Say = s.Provider != ManualProvider.Manual || ShipmentRules.IsOver(s.Status) ? [] : (s.IsReturn ? new[] { ShipmentStatus.ReturnInTransit, ShipmentStatus.Returned } : [ShipmentStatus.Shipped, ShipmentStatus.OutForDelivery, ShipmentStatus.DeliveryFailed, ShipmentStatus.Delivered, ShipmentStatus.RtoInitiated, ShipmentStatus.RtoDelivered]).Where(x => ShipmentRules.Accepts(s.Status, x)).ToArray(),
        };
    }

    private static void Money(RouteGroupBuilder api)
    {
        api.MapGet("/payments", async (ShopDbContext db, [AsParameters] Paging paging, PaymentStatus? status, CancellationToken ct) =>
        {
            var query = db.Payments.AsNoTracking().Include(p => p.Order).Where(p => status == null || p.Status == status);
            if (paging.Like is { } like) query = query.Where(p => EF.Functions.ILike(p.Order!.Number, like, "\\") || EF.Functions.ILike(p.Order.Email, like, "\\") || EF.Functions.ILike(p.ProviderOrderId, like, "\\") || (p.ProviderPaymentId != null && EF.Functions.ILike(p.ProviderPaymentId, like, "\\")));
            return await paging.ReadAsync(query.OrderByDescending(p => p.CreatedAt), p => new { p.Id, p.OrderId, p.Order!.Number, p.Order.Email, p.Order.Address.Name, p.Provider, p.ProviderOrderId, p.ProviderPaymentId, p.Method, p.Amount, p.Refunded, p.Status, p.Error, p.Live, p.CreatedAt }, ct);
        }).Needs(Permissions.Payments).WithTags("Admin payments");
        api.MapPost("/payments/check", async (PaymentService payments, IntegrationStore integrations, CancellationToken ct) => { (await integrations.GetAsync(IntegrationStore.Razorpay, ct)).EnsureReady(); await payments.ReconcileAsync(ct); return Results.NoContent(); }).Needs(Permissions.Payments).WithTags("Admin payments");
        api.MapGet("/refunds", async (ShopDbContext db, [AsParameters] Paging paging, RefundStatus? status, CancellationToken ct) =>
            await paging.ReadAsync(db.Refunds.AsNoTracking().Include(r => r.Payment!.Order).Where(r => status == null || r.Status == status).OrderByDescending(r => r.CreatedAt), r => new { r.Id, r.OrderId, r.Payment!.Order!.Number, r.Amount, r.Reason, r.Status, r.Error, r.By, r.ProviderRefundId, r.CreatedAt, r.ProcessedAt }, ct)).Needs(Permissions.Payments).WithTags("Admin payments");
        api.MapPost("/orders/{id:guid}/refund", async (Guid id, RefundInput input, HttpContext http, PaymentService payments, CancellationToken ct) =>
        {
            var refund = await payments.RefundAsync(id, input.Amount, ShopDb.Short(input.Reason, 400), http.By(), ct);
            return new { refund.Status, refund.Error };
        }).Needs(Permissions.Refund).WithTags("Admin payments");
    }

    private static void Shipping(RouteGroupBuilder api)
    {
        var parcels = api.MapGroup("/shipments").WithTags("Admin shipping");
        parcels.MapGet("/", async (ShopDbContext db, ShippingService shipping, [AsParameters] Paging paging, ShipmentStatus? status, string? provider, CancellationToken ct) =>
        {
            var query = db.Shipments.AsNoTracking().Include(s => s.Order).Include(s => s.Warehouse).Where(s => (status == null || s.Status == status) && (provider == null || s.Provider == provider));
            if (paging.Like is { } like) query = query.Where(s => (s.Awb != null && EF.Functions.ILike(s.Awb, like, "\\")) || EF.Functions.ILike(s.Order!.Number, like, "\\") || EF.Functions.ILike(s.Order.Address.Name, like, "\\"));
            return await paging.ReadAsync(query.OrderByDescending(s => s.CreatedAt), s => new { s.Id, s.OrderId, s.Order!.Number, s.Order.Address.Name, s.Order.Address.City, s.Order.Address.Pin, Parcel = Parcel(s, shipping) }, ct);
        }).Needs(Permissions.Orders);
        parcels.MapGet("/ways", async (ShippingService shipping, IntegrationStore integrations, ShopDbContext db, CancellationToken ct) =>
        {
            var ways = new List<object>();
            foreach (var p in shipping.Providers) ways.Add(new { p.Key, p.Name, Rates = p.Can.HasFlag(ShippingCan.Rates), Returns = p.Can.HasFlag(ShippingCan.Return), Ready = p.Key == ManualProvider.Manual || (await integrations.GetAsync(p.Key, ct)).Ready });
            return new { Ways = ways, Warehouses = await db.Warehouses.AsNoTracking().Where(w => w.Active).OrderByDescending(w => w.IsDefault).Select(w => new { w.Id, w.Name }).ToListAsync(ct) };
        }).Needs(Permissions.Orders);
        parcels.MapPost("/rates/{orderId:guid}", (Guid orderId, ParcelInput input, ShippingService shipping, CancellationToken ct) => shipping.RatesAsync(orderId, input, ct)).Needs(Permissions.Shipping);
        parcels.MapPost("/for/{orderId:guid}", async (Guid orderId, ParcelInput input, HttpContext http, ShippingService shipping, CancellationToken ct) => new { Id = await shipping.CreateAsync(orderId, input, http.By(), ct) }).Needs(Permissions.Shipping);
        void Step(string name, Func<Guid, HttpContext, ShippingService, CancellationToken, Task> work) =>
            parcels.MapPost("/{id:guid}/" + name, async (Guid id, HttpContext http, ShippingService shipping, CancellationToken ct) => { await work(id, http, shipping, ct); return Results.NoContent(); }).Needs(Permissions.Shipping);
        Step("send", (id, _, s, ct) => s.SendAsync(id, ct));
        Step("label", (id, _, s, ct) => s.LabelAsync(id, ct));
        Step("manifest", (id, _, s, ct) => s.ManifestAsync(id, ct));
        Step("cancel", (id, http, s, ct) => s.CancelAsync(id, http.By(), ct));
        Step("track", (id, _, s, ct) => s.TrackAsync(id, ct));
        parcels.MapPost("/{id:guid}/awb", async (Guid id, AwbInput input, ShippingService shipping, CancellationToken ct) => { await shipping.AwbAsync(id, input.CourierId, ct); return Results.NoContent(); }).Needs(Permissions.Shipping);
        parcels.MapPost("/{id:guid}/pickup", async (Guid id, PickupInput input, ShippingService shipping, CancellationToken ct) => { await shipping.PickupAsync(id, input.At, ct); return Results.NoContent(); }).Needs(Permissions.Shipping);
        parcels.MapPost("/{id:guid}/say", async (Guid id, SayInput input, ShippingService shipping, CancellationToken ct) => { await shipping.SayAsync(id, input.Status, ct); return Results.NoContent(); }).Needs(Permissions.Shipping);
    }

    private static void People(RouteGroupBuilder api)
    {
        var customers = api.MapGroup("/customers").WithTags("Admin customers");
        customers.MapGet("/", async (ShopDbContext db, [AsParameters] Paging paging, CancellationToken ct) =>
        {
            var query = db.Users.AsNoTracking().Where(u => !u.IsStaff);
            if (paging.Like is { } like) query = query.Where(u => EF.Functions.ILike(u.DisplayName, like, "\\") || EF.Functions.ILike(u.Email!, like, "\\") || (u.PhoneNumber != null && EF.Functions.ILike(u.PhoneNumber, like, "\\")));
            return await paging.ReadAsync(query.OrderByDescending(u => u.CreatedAt).Select(u => new { u.Id, u.DisplayName, u.Email, u.PhoneNumber, u.EmailConfirmed, u.Blocked, u.CreatedAt, u.LastSignInAt, Orders = db.Orders.Count(o => o.UserId == u.Id && o.Paid > 0), Spent = db.Orders.Where(o => o.UserId == u.Id).Sum(o => o.Paid - o.Refunded) }), u => u, ct);
        }).Needs(Permissions.Customers);
        customers.MapPost("/{id}/block", (string id, HttpContext http, UserManager<ShopUser> users, ShopLog log, ShopDbContext db, CancellationToken ct) => BlockAsync(id, true, http, users, log, db, ct)).Needs(Permissions.CustomersEdit);
        customers.MapPost("/{id}/unblock", (string id, HttpContext http, UserManager<ShopUser> users, ShopLog log, ShopDbContext db, CancellationToken ct) => BlockAsync(id, false, http, users, log, db, ct)).Needs(Permissions.CustomersEdit);

        var enquiries = api.MapGroup("/enquiries").WithTags("Admin customers");
        enquiries.MapGet("/", async (ShopDbContext db, [AsParameters] Paging paging, EnquiryStatus? status, CancellationToken ct) =>
        {
            var query = db.Enquiries.AsNoTracking().Where(e => status == null || e.Status == status);
            if (paging.Like is { } like) query = query.Where(e => EF.Functions.ILike(e.Number, like, "\\") || EF.Functions.ILike(e.Name, like, "\\") || EF.Functions.ILike(e.Contact, like, "\\") || EF.Functions.ILike(e.Text, like, "\\"));
            return await paging.ReadAsync(query.OrderByDescending(e => e.CreatedAt), e => new { e.Id, e.Number, e.Kind, e.Name, e.Contact, e.Text, Details = JsonSerializer.Deserialize<JsonElement>(e.DetailsJson), e.WantsNews, e.Status, e.Answer, e.Note, e.OrderId, e.CreatedAt }, ct);
        }).Needs(Permissions.Customers);
        enquiries.MapPost("/{id:guid}", async (Guid id, AnswerInput input, HttpContext http, ShopDbContext db, Mailer mailer, ShopSettingsStore settings, ShopLog log, CancellationToken ct) => await db.InTransactionAsync(async () =>
        {
            var e = await db.Enquiries.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such enquiry.");
            var answer = ShopDb.Short(input.Answer, 1900);
            var mailed = answer.Length > 0 && answer != e.Answer && e.Contact.Contains('@');
            (e.Status, e.Note) = (input.Status, ShopDb.Short(input.Note, 1900));
            if (answer.Length > 0) e.Answer = answer;
            log.Audit(http.By(), "Enquiry", e.Number, input.Status.ToString(), http.Ip());
            if (mailed) await mailer.WriteAsync("enquiry-answer", e.Contact, new Dictionary<string, string> { ["name"] = e.Name, ["number"] = e.Number, ["note"] = answer }, $"{(await settings.GetAsync(ct)).SiteUrl}/#/track", null, ct);
            return new { Mailed = mailed };
        }, ct)).Needs(Permissions.CustomersEdit);
        enquiries.MapPost("/{id:guid}/offer", async (Guid id, OfferInput input, HttpContext http, CheckoutService checkout, Mailer mailer, OrderLinks links, ShopSettingsStore settings, ShopLog log, ShopDbContext db, CancellationToken ct) => await db.InTransactionAsync(async () =>
        {
            var order = await checkout.OfferAsync(id, input.Email, input.Address, input.Lines, input.Delivery, input.DaysToPay, input.Note, ct);
            var number = await db.Enquiries.Where(e => e.Id == id).Select(e => e.Number).FirstAsync(ct);
            await mailer.OrderAsync("offer", order, new Dictionary<string, string> { ["number"] = number }, ct);
            log.Audit(http.By(), "Offer made", order.Number, Mailer.Rupees(order.Total), http.Ip());
            return new { order.Id, order.Number, Link = $"{(await settings.GetAsync(ct)).SiteUrl}/#/order/{order.Number}?t={Uri.EscapeDataString(links.Token(order))}" };
        }, ct)).Needs(Permissions.OrdersEdit);

        var reviews = api.MapGroup("/reviews").WithTags("Admin reviews");
        reviews.MapGet("/", async (ShopDbContext db, [AsParameters] Paging paging, ReviewStatus? status, CancellationToken ct) =>
            await paging.ReadAsync(db.Reviews.AsNoTracking().Include(r => r.Product).Where(r => status == null || r.Status == status).OrderByDescending(r => r.CreatedAt), r => new { r.Id, r.ProductId, Product = r.Product!.Name, r.OrderId, r.AuthorName, r.Stars, r.Text, r.Reply, r.Status, r.CreatedAt }, ct)).Needs(Permissions.Reviews);
        reviews.MapPost("/{id:guid}", async (Guid id, ReviewInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) =>
        {
            var r = await db.Reviews.Include(x => x.Product).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such review.");
            (r.Status, r.Reply) = (input.Status, ShopDb.Short(input.Reply, 1900) is { Length: > 0 } reply ? reply : null);
            log.Audit(http.By(), "Review", r.Product!.Name, input.Status.ToString(), http.Ip());
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).Needs(Permissions.Reviews);

        var staff = api.MapGroup("/staff").WithTags("Admin team");
        staff.MapGet("/", async (ShopDbContext db, HttpContext http, CancellationToken ct) => new
        {
            People = await db.Users.AsNoTracking().Where(u => u.IsStaff).OrderBy(u => u.CreatedAt).Select(u => new { u.Id, u.Email, Name = u.DisplayName, u.Blocked, u.TwoFactorEnabled, u.LastSignInAt, HasPassword = u.PasswordHash != null, Google = db.UserLogins.Any(l => l.UserId == u.Id && l.LoginProvider == GoogleSignIn.Provider), Roles = db.UserRoles.Where(r => r.UserId == u.Id).Join(db.Roles, l => l.RoleId, r => r.Id, (_, r) => r.Name).ToList(), Me = u.Id == http.Id() }).ToListAsync(ct),
            Roles = await db.Roles.AsNoTracking().OrderBy(r => r.Name).Select(r => new { r.Id, r.Name, Permissions = db.RoleClaims.Where(c => c.RoleId == r.Id && c.ClaimType == ShopRole.PermissionClaim).Select(c => c.ClaimValue).ToList(), People = db.UserRoles.Count(l => l.RoleId == r.Id) }).ToListAsync(ct),
            Permissions = Permissions.All.Select(p => new { p.Key, Name = p.Value }),
        }).Needs(Permissions.Users);
        staff.MapPost("/", InviteAsync).Needs(Permissions.Users);
        staff.MapPut("/{id}", async (string id, StaffInput input, HttpContext http, ShopDbContext db, UserManager<ShopUser> users, ShopLog log, CancellationToken ct) => await db.InTransactionAsync(async () =>
        {
            var user = await StaffAsync(users, id);
            await SetRolesAsync(user, input.Roles, http, db, users, ct);
            if (input.Name is { Length: > 1 }) { user.DisplayName = ShopDb.Short(input.Name, 100); await users.UpdateAsync(user); }
            log.Audit(http.By(), "Team member changed", user.Email!, string.Join(", ", input.Roles), http.Ip());
            return Results.NoContent();
        }, ct)).Needs(Permissions.Users);
        staff.MapPost("/{id}/invite", async (string id, UserManager<ShopUser> users, ShopAccounts accounts, CancellationToken ct) => { await accounts.InviteAsync(await StaffAsync(users, id), ct); return Results.NoContent(); }).Needs(Permissions.Users);
        staff.MapDelete("/{id}", async (string id, HttpContext http, ShopDbContext db, UserManager<ShopUser> users, ShopLog log, CancellationToken ct) => await db.InTransactionAsync(async () =>
        {
            var user = await StaffAsync(users, id);
            if (id == http.Id()) throw new ShopRuleException("You can't remove yourself.");
            await SetRolesAsync(user, [], http, db, users, ct);
            user.IsStaff = false;
            ShopAccounts.Ensure(await users.UpdateSecurityStampAsync(user)); // Signed out everywhere at once.
            log.Audit(http.By(), "Team member removed", user.Email!, null, http.Ip());
            return Results.NoContent();
        }, ct)).Needs(Permissions.Users);

        var roles = api.MapGroup("/roles").WithTags("Admin team");
        roles.MapPost("/", (RoleInput input, HttpContext http, RoleManager<ShopRole> manager, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveRoleAsync(null, input, http, manager, db, log, ct)).Needs(Permissions.Users);
        roles.MapPut("/{id}", (string id, RoleInput input, HttpContext http, RoleManager<ShopRole> manager, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveRoleAsync(id, input, http, manager, db, log, ct)).Needs(Permissions.Users);
        roles.MapDelete("/{id}", async (string id, HttpContext http, RoleManager<ShopRole> manager, ShopDbContext db, ShopLog log, CancellationToken ct) =>
        {
            var role = await manager.FindByIdAsync(id) ?? throw new ShopRuleException("There is no such role.");
            if (Permissions.StartingRoles.ContainsKey(role.Name!) || await db.UserRoles.AnyAsync(r => r.RoleId == id, ct)) throw new ShopRuleException("A role of the shop itself, or one that someone has, can't be deleted.");
            ShopAccounts.Ensure(await manager.DeleteAsync(role));
            log.Audit(http.By(), "Role deleted", role.Name!, null, http.Ip());
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).Needs(Permissions.Users);
    }

    private static async Task<IResult> InviteAsync(StaffInput input, HttpContext http, ShopDbContext db, UserManager<ShopUser> users, ShopAccounts accounts, ShopLog log, TimeProvider clock, CancellationToken ct) => await db.InTransactionAsync(async () =>
    {
        var email = CheckoutService.Email(input.Email);
        var user = await users.FindByEmailAsync(email);
        if (user is { IsStaff: true }) throw new ShopRuleException("This person is on the team already.", "email");
        if (input.Roles is not { Count: > 0 }) throw new ShopRuleException("Choose a role.", "roles");
        if (user is null)
        {
            user = new ShopUser { UserName = email, Email = email, DisplayName = ShopDb.Short(input.Name, 100) is { Length: > 1 } name ? name : email, IsStaff = true, CreatedAt = clock.GetUtcNow() };
            ShopAccounts.Ensure(await users.CreateAsync(user));
        }
        else
        {
            // The customer account may have been opened by someone who only knew the address: every old way in is closed first.
            foreach (var login in await users.GetLoginsAsync(user)) await users.RemoveLoginAsync(user, login.LoginProvider, login.ProviderKey);
            await users.RemovePasswordAsync(user);
            (user.IsStaff, user.Blocked) = (true, false);
            ShopAccounts.Ensure(await users.UpdateSecurityStampAsync(user));
        }

        await SetRolesAsync(user, input.Roles, http, db, users, ct);
        await accounts.InviteAsync(user, ct);
        log.Audit(http.By(), "Team member invited", email, string.Join(", ", input.Roles), http.Ip());
        return Results.Ok(new { user.Id });
    }, ct);

    /// <summary>Nobody can give away more than they may do themselves, and one Super Admin always stays.</summary>
    private static async Task SetRolesAsync(ShopUser user, List<string> roles, HttpContext http, ShopDbContext db, UserManager<ShopUser> users, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(43001)", ct); // One change of the team at a time.
        var now = await users.GetRolesAsync(user);
        var changed = now.Except(roles).Concat(roles.Except(now)).ToList();
        var allowed = await db.RoleClaims.Where(c => c.ClaimType == ShopRole.PermissionClaim && db.Roles.Any(r => r.Id == c.RoleId && changed.Contains(r.Name!))).Select(c => c.ClaimValue!).Distinct().ToListAsync(ct);
        if (await db.Roles.CountAsync(r => roles.Contains(r.Name!), ct) != roles.Distinct().Count()) throw new ShopRuleException("There is no such role.", "roles");
        if (allowed.Any(p => !http.May(p))) throw new ShopRuleException("You can only give or take roles that allow no more than your own.", "roles");
        if (now.Contains(Permissions.SuperAdmin) && !roles.Contains(Permissions.SuperAdmin) && (await users.GetUsersInRoleAsync(Permissions.SuperAdmin)).Count(u => u.Id != user.Id && !u.Blocked) == 0) throw new ShopRuleException("The shop needs at least one Super Admin.", "roles");
        ShopAccounts.Ensure(await users.RemoveFromRolesAsync(user, now.Except(roles)));
        ShopAccounts.Ensure(await users.AddToRolesAsync(user, roles.Except(now)));
    }

    private static async Task<IResult> SaveRoleAsync(string? id, RoleInput input, HttpContext http, RoleManager<ShopRole> manager, ShopDbContext db, ShopLog log, CancellationToken ct) => await db.InTransactionAsync(async () =>
    {
        var name = ShopDb.Short(input.Name, 60);
        if (name.Length < 2) throw new ShopRuleException("Type a name.", "name");
        if (input.Permissions.Any(p => !Permissions.All.ContainsKey(p) || !http.May(p))) throw new ShopRuleException("You can only give permissions you have yourself.", "permissions");
        var role = id is null ? new ShopRole { Name = name } : await manager.FindByIdAsync(id) ?? throw new ShopRuleException("There is no such role.");
        if (role.Name == Permissions.SuperAdmin) throw new ShopRuleException("Super Admin always has everything.");
        if (id is null) { ShopAccounts.Ensure(await manager.CreateAsync(role)); }
        else if (!Permissions.StartingRoles.ContainsKey(role.Name!)) { role.Name = name; ShopAccounts.Ensure(await manager.UpdateAsync(role)); }

        var has = (await manager.GetClaimsAsync(role)).Where(c => c.Type == ShopRole.PermissionClaim).ToList();
        if (has.Any(c => !http.May(c.Value))) throw new ShopRuleException("This role allows more than you may do yourself.");
        foreach (var gone in has.Where(c => !input.Permissions.Contains(c.Value))) await manager.RemoveClaimAsync(role, gone);
        foreach (var fresh in input.Permissions.Distinct().Where(p => !has.Exists(c => c.Value == p))) await manager.AddClaimAsync(role, new Claim(ShopRole.PermissionClaim, fresh));
        log.Audit(http.By(), "Role saved", role.Name!, string.Join(", ", input.Permissions), http.Ip());
        return Results.Ok(new { role.Id });
    }, ct);

    private static async Task<IResult> BlockAsync(string id, bool blocked, HttpContext http, UserManager<ShopUser> users, ShopLog log, ShopDbContext db, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null or { IsStaff: true }) throw new ShopRuleException("There is no such customer.");
        user.Blocked = blocked;
        ShopAccounts.Ensure(await users.UpdateAsync(user));
        log.Audit(http.By(), blocked ? "Customer blocked" : "Customer unblocked", user.Email!, null, http.Ip());
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static void Setup(RouteGroupBuilder api)
    {
        api.MapGet("/settings", async (ShopSettingsStore settings, ShopDbContext db, CancellationToken ct) =>
        {
            var store = await settings.GetAsync(ct);
            return new { Store = store, Missing = await MissingAsync(store, db, ct), States = IndianStates.All.Select(x => new { Code = x.Key, Name = x.Value }) };
        });
        api.MapPut("/settings", async (StoreSettings input, HttpContext http, ShopSettingsStore settings, ShopDbContext db, ShopLog log, CancellationToken ct) => await db.InTransactionAsync(async () =>
        {
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(43002)", ct); // One save at a time: both pages write the same row, and neither may undo the other.
            var old = await settings.GetAsync(ct);
            (input.Policies, input.Questions, input.HomeSections, input.HiddenSections) = (old.Policies, old.Questions, old.HomeSections, old.HiddenSections); // These have their own page.
            input.Gstin = input.Gstin.Trim().ToUpperInvariant();
            input.SiteUrl = input.SiteUrl.Trim().TrimEnd('/');
            if (input.Gstin.Length > 0 && !(CheckoutService.GstinShape().IsMatch(input.Gstin) && input.Gstin.StartsWith(input.StateCode, StringComparison.Ordinal))) throw new ShopRuleException("The GSTIN has 15 characters and starts with your state's code.", "gstin");
            if (!IndianStates.All.ContainsKey(input.StateCode)) throw new ShopRuleException("Choose your state.", "stateCode");
            if (input.SiteUrl.Length > 0 && !(Uri.TryCreate(input.SiteUrl, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttps || url.IsLoopback) && url.AbsolutePath == "/")) throw new ShopRuleException("The web address starts with https:// and has nothing after the name.", "siteUrl");
            if (input.Email.Length > 0) input.Email = CheckoutService.Email(input.Email);
            var chat = new string([.. input.WhatsApp.Where(char.IsAsciiDigit)]).TrimStart('0');
            if (chat.Length == 10) chat = "91" + chat; // An Indian number, typed without its country code.
            if (input.WhatsApp.Trim().Length > 0 && (chat.Length is < 11 or > 15 || (chat.StartsWith("91", StringComparison.Ordinal) && (chat.Length != 12 || chat[2] < '6')))) throw new ShopRuleException("Type a 10-digit mobile number, or a number with its country code.", "whatsApp");
            input.WhatsApp = chat;
            if (input.DeliveryCharge is < 0 or > 10_000 || input.FreeDeliveryFrom is < 0 || input.ShippingTaxPercent is < 0 or > 100 || input.ReturnDays is < 0 or > 365 || input.MinutesToPay is < 10 or > 1440 || input.GiftCharges.Values.Any(v => v is < 0 or > 10_000)) throw new ShopRuleException("One of the numbers doesn't look right.");
            if (input.InvoicePrefix.Length is < 1 or > 5 || !input.InvoicePrefix.All(char.IsAsciiLetterOrDigit)) throw new ShopRuleException("The invoice letters are 1 to 5 letters or numbers.", "invoicePrefix");
            if (input.AdminsNeedCode && !old.AdminsNeedCode && !await db.Users.AnyAsync(u => u.Id == http.Id() && u.TwoFactorEnabled, ct)) throw new ShopRuleException("Switch on your own authenticator first, under “My account”.", "adminsNeedCode");
            if (input.Open && await MissingAsync(input, db, ct) is { Count: > 0 } missing) throw new ShopRuleException($"The shop can't open yet. Missing: {string.Join("; ", missing)}.", "open");
            await settings.SaveAsync(input, ct);
            log.Audit(http.By(), old.Open == input.Open ? "Store settings changed" : input.Open ? "Shop opened" : "Shop closed", "Store settings", null, http.Ip());
            return Results.NoContent();
        }, ct)).Needs(Permissions.Settings);
        api.MapPut("/settings/content", async (ContentInput input, HttpContext http, ShopSettingsStore settings, ShopDbContext db, ShopLog log, CancellationToken ct) => await db.InTransactionAsync(async () =>
        {
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(43002)", ct); // See above.
            var store = await settings.GetAsync(ct);
            if (input.Policies.Any(p => p.Key.Length > 30 || p.Value.Length > 30_000) || input.Policies.Count > 20 || input.Questions.Count > 100 || input.Questions.Any(q => q.Ask.Length > 300 || q.Answer.Length > 3000 || q.Group.Length > 60)) throw new ShopRuleException("One of the texts is too long.");
            store.Policies = input.Policies.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value.Trim());
            store.Questions = [.. input.Questions.Where(q => q.Ask.Trim().Length > 0 && q.Answer.Trim().Length > 0)];
            (store.HomeSections, store.HiddenSections) = ([.. input.HomeSections.Take(30)], [.. input.HiddenSections.Take(30)]);
            if (store.Open && store.MissingToOpen() is { Count: > 0 } missing) throw new ShopRuleException($"The shop is open, so these can't be empty: {string.Join("; ", missing)}.");
            await settings.SaveAsync(store, ct);
            log.Audit(http.By(), "Texts changed", "Policies and questions", null, http.Ip());
            return Results.NoContent();
        }, ct)).Needs(Permissions.Content);

        api.MapGet("/new-year", (ShopSettingsStore settings, CancellationToken ct) => settings.GetNewYearAsync(ct)).Needs(Permissions.Marketing);
        api.MapPut("/new-year", async (NewYearSettings input, HttpContext http, ShopSettingsStore settings, ShopDbContext db, ShopLog log, CancellationToken ct) => await db.InTransactionAsync(async () =>
        {
            input.Check();
            await settings.SaveNewYearAsync(input, ct);
            log.Audit(http.By(), "New Year page changed", "New Year", input.OnlyCountdown ? "The shop is closed: visitors see only the New Year page" : !input.Enabled ? "Switched off" : input.PreviewOnly ? "Only the team sees it" : "Shown to visitors", http.Ip());
            return Results.NoContent();
        }, ct)).Needs(Permissions.Marketing);

        var emails = api.MapGroup("/emails").WithTags("Admin emails");
        emails.MapGet("/", async (ShopDbContext db, [AsParameters] Paging paging, EmailStatus? status, CancellationToken ct) =>
        {
            var query = db.Emails.AsNoTracking().Where(e => status == null || e.Status == status);
            if (paging.Like is { } like) query = query.Where(e => EF.Functions.ILike(e.To, like, "\\") || EF.Functions.ILike(e.Subject, like, "\\"));
            return await paging.ReadAsync(query.OrderByDescending(e => e.CreatedAt).Select(e => new { e.Id, e.To, e.Template, e.Subject, e.Status, e.Attempts, e.Error, e.OrderId, e.CreatedAt, e.SentAt }), e => e, ct);
        }).Needs(Permissions.Content);
        emails.MapPost("/{id:guid}/retry", async (Guid id, ShopDbContext db, TimeProvider clock, CancellationToken ct) =>
            await db.Emails.Where(e => e.Id == id && e.Status != EmailStatus.Sent && e.Html != "").ExecuteUpdateAsync(s => s.SetProperty(e => e.Status, EmailStatus.Waiting).SetProperty(e => e.Attempts, 0).SetProperty(e => e.NextTryAt, clock.GetUtcNow()), ct) == 1 ? Results.NoContent() : throw new ShopRuleException("This email can't be sent again.")).Needs(Permissions.Content);
        emails.MapGet("/templates", async (ShopDbContext db, CancellationToken ct) =>
        {
            var own = await db.EmailTemplates.AsNoTracking().ToDictionaryAsync(t => t.Key, ct);
            return Mailer.Built.Where(b => b.Key != "test").Select(b => new { b.Key, b.Value.Name, Subject = own.GetValueOrDefault(b.Key)?.Subject ?? b.Value.Subject, Body = own.GetValueOrDefault(b.Key)?.Body ?? b.Value.Body, Enabled = own.GetValueOrDefault(b.Key)?.Enabled ?? true, Changed = own.ContainsKey(b.Key), b.Value.ForTeam, Always = b.Value.Private });
        }).Needs(Permissions.Content);
        emails.MapPost("/templates/{key}/preview", (string key, TemplateInput input) => Mailer.Built.ContainsKey(key) ? new { Html = Mailer.Preview(key, ShopDb.Short(input.Body?.ReplaceLineEndings("\u0001"), 10_000).Replace('\u0001', '\n')) } : throw new ShopRuleException("There is no such email.")).Needs(Permissions.Content);
        emails.MapPut("/templates/{key}", async (string key, TemplateInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) =>
        {
            if (!Mailer.Built.TryGetValue(key, out var built)) throw new ShopRuleException("There is no such email.");
            if (ShopDb.Short(input.Subject, 200) is not { Length: > 0 } subject || input.Body?.Trim() is not { Length: > 0 and < 10_000 } body) throw new ShopRuleException("The subject and the text can't be empty.");
            var row = await db.EmailTemplates.FirstOrDefaultAsync(t => t.Key == key, ct);
            if (row is null) db.EmailTemplates.Add(row = new EmailTemplate { Key = key });
            (row.Subject, row.Body, row.Enabled) = (subject, body, input.Enabled || built.Private);
            log.Audit(http.By(), "Email text changed", built.Name, null, http.Ip());
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).Needs(Permissions.Content);
        emails.MapDelete("/templates/{key}", async (string key, ShopDbContext db, CancellationToken ct) => { await db.EmailTemplates.Where(t => t.Key == key).ExecuteDeleteAsync(ct); return Results.NoContent(); }).Needs(Permissions.Content);

        var connections = api.MapGroup("/integrations").WithTags("Admin connections");
        connections.MapGet("/", async (HttpContext http, IntegrationStore integrations, GoogleSignIn google, ShopSettingsStore settings, CancellationToken ct) =>
        {
            var site = (await settings.GetAsync(ct)).SiteUrl;
            return new { Items = await integrations.ViewAsync(ct), Site = site.Length > 0 ? site : $"{http.Request.Scheme}://{http.Request.Host}", GoogleCallback = await google.CallbackAsync(http, ct) };
        }).Needs(Permissions.Integrations);
        connections.MapPut("/{key}", async (string key, ConnectionInput input, HttpContext http, IntegrationStore integrations, ShopLog log, ShopDbContext db, CancellationToken ct) =>
        {
            await integrations.SaveAsync(key, input.Enabled, input.Live, input.Values, ct);
            log.Audit(http.By(), "Connection changed", IntegrationStore.Kind(key).Name, $"{(input.Enabled ? "On" : "Off")}, {(input.Live ? "live" : "test")}; fields: {string.Join(", ", input.Values.Where(v => !string.IsNullOrEmpty(v.Value)).Select(v => v.Key))}", http.Ip());
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).Needs(Permissions.Integrations);
        connections.MapPost("/{key}/test", TestAsync).Needs(Permissions.Integrations);
        connections.MapGet("/webhooks", async (ShopDbContext db, [AsParameters] Paging paging, WebhookStatus? status, CancellationToken ct) =>
            await paging.ReadAsync(db.WebhookEvents.AsNoTracking().Where(w => status == null || w.Status == status).OrderByDescending(w => w.ReceivedAt), w => new { w.Id, w.Source, w.Type, w.Status, w.Attempts, w.Error, w.ReceivedAt, w.ProcessedAt, CanRetry = w.ProtectedPayload.Length > 0 }, ct)).Needs(Permissions.Integrations);
        connections.MapPost("/webhooks/{id:guid}/retry", async (Guid id, ShopDbContext db, PaymentService payments, ShippingService shipping, CancellationToken ct) =>
        {
            var source = await db.WebhookEvents.Where(w => w.Id == id && w.ProtectedPayload != "").Select(w => w.Source).FirstOrDefaultAsync(ct) ?? throw new ShopRuleException("This message is no longer kept.");
            await (source == IntegrationStore.Razorpay ? payments.WorkOnAsync(id, ct) : shipping.WorkOnAsync(id, ct));
            return Results.NoContent();
        }).Needs(Permissions.Integrations);
        connections.MapGet("/health", HealthAsync).Needs(Permissions.Integrations);
    }

    private static async Task<object> TestAsync(string key, HttpContext http, IntegrationStore integrations, RazorpayGateway razorpay, GoogleSignIn google, ShippingService shipping, MailSender mail, CancellationToken ct)
    {
        try
        {
            await (key switch
            {
                IntegrationStore.Google => google.TestAsync(http, ct),
                IntegrationStore.Razorpay => razorpay.TestAsync(ct),
                IntegrationStore.Shiprocket or IntegrationStore.Delhivery => shipping.Provider(key).TestAsync(ct),
                IntegrationStore.Email => mail.TestAsync(http.By(), ct), // A real email to whoever pressed the button.
                _ => throw new ShopRuleException("There is no such connection."),
            });
            await integrations.NoteAsync(key, null, ct);
            return new { Ok = true, Message = key == IntegrationStore.Email ? $"A test email is on its way to {http.By()}. Look whether it arrives." : "The connection works." };
        }
        catch (IntegrationException ex)
        {
            await integrations.NoteAsync(key, ex.Message, ct);
            return new { Ok = false, ex.Message };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            await integrations.NoteAsync(key, "No answer.", ct);
            return new { Ok = false, Message = "No answer. Try again later." };
        }
    }

    /// <summary>The parts of the shop's own server, each really tried.</summary>
    private static async Task<object> HealthAsync(ShopDbContext db, BookStudioDbContext studio, Core.Common.IFileStore files, Hangfire.JobStorage jobs, TimeProvider clock, CancellationToken ct)
    {
        async Task<object> Try(string name, Func<Task<string>> work)
        {
            var start = clock.GetTimestamp();
            try
            {
                var words = await work();
                return new { Name = name, Ok = true, Message = words, Ms = (int)clock.GetElapsedTime(start).TotalMilliseconds };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return new { Name = name, Ok = false, Message = ex is ShopRuleException ? ex.Message : $"Failed ({ex.GetType().Name})", Ms = (int)clock.GetElapsedTime(start).TotalMilliseconds };
            }
        }

        return new[]
        {
            await Try("Database", async () => { await db.Database.ExecuteSqlRawAsync("SELECT 1", ct); return "It answers."; }),
            await Try("Book Studio’s books", async () => $"{await studio.Books.CountAsync(ct)} books can be read."),
            await Try("File storage", async () =>
            {
                var path = $"shop/health-{Guid.NewGuid():N}.txt";
                await files.SaveAsync(path, "ok"u8.ToArray(), ct);
                var back = await files.ReadAsync(path, ct);
                files.Delete(path);
                return back.Length == 2 ? "A file was written, read and deleted." : throw new ShopRuleException("A file came back different.");
            }),
            await Try("Regular jobs", () => Task.FromResult(jobs.GetMonitoringApi().Servers().Any(s => s.Queues.Contains(ShopJobs.Queue) && s.Heartbeat is { } beat && DateTime.UtcNow - beat < TimeSpan.FromMinutes(2)) ? "The worker is running." : throw new ShopRuleException("The worker hasn't checked in for two minutes."))),
            await Try("Emails waiting", async () => await db.Emails.CountAsync(e => e.Status == EmailStatus.Waiting && e.CreatedAt < clock.GetUtcNow().AddHours(-1), ct) is var n and > 0 ? throw new ShopRuleException($"{n} emails have waited for more than an hour.") : "None is late."),
        };
    }

    private static Task<string> NumberAsync(ShopDbContext db, Guid order, CancellationToken ct) => db.Orders.Where(o => o.Id == order).Select(o => o.Number).FirstAsync(ct);

    private static async Task<ShopUser> UserAsync(UserManager<ShopUser> users, string id) => await users.FindByIdAsync(id) ?? throw new ShopRuleException("Please sign in again.");

    private static async Task<ShopUser> StaffAsync(UserManager<ShopUser> users, string id) => await users.FindByIdAsync(id) is { IsStaff: true } user ? user : throw new ShopRuleException("There is no such team member.");
}
