using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;

namespace BookStudio.Web.Shop;

/// <summary>What the API shows of the shop's data. Nothing goes out that isn't named here: no cost prices, file paths or
/// other customers' details.</summary>
public static class ShopViews
{
    public static string? Picture(string? url) => url is null ? null : ShopImages.IsName(url) ? $"/api/v1/images/{url}" : "/" + url;

    /// <summary>A product for the storefront.</summary>
    /// <param name="p">The product.</param>
    /// <param name="kind">The top category's short name, by which the page knows its shelf.</param>
    /// <param name="free">Free pieces by variant.</param>
    /// <param name="stars">The average of the shown reviews and how many there are.</param>
    public static object Product(Product p, string kind, IReadOnlyDictionary<Guid, int> free, (double Average, int Count)? stars) => new
    {
        p.Id, p.Slug, p.Name, p.Type, p.ShortDescription, p.Description, Kind = kind, p.CategoryId, Category = p.Category?.Name, p.Brand, p.AgeRange, p.Language, p.Theme, p.Contents, p.AiDisclosure, p.SeoTitle, p.SeoDescription, p.CreatedAt,
        Images = p.Images.OrderBy(i => i.Sort).Select(i => new { Url = Picture(i.Url), i.Alt }),
        Variants = p.Variants.Where(v => v.Active).OrderBy(v => v.Sort).Select(v => new
        {
            v.Id, v.Name, v.Isbn, Price = v.CurrentPrice, Before = v.CurrentPrice < v.Price ? v.Price : (decimal?)null, v.IsDigital, Available = v.IsDigital ? (int?)null : Math.Clamp(free.GetValueOrDefault(v.Id), 0, 99),
            v.LengthCm, v.WidthCm, v.HeightCm, IsBundle = v.Parts.Count > 0,
        }),
        Rating = stars?.Average, Reviews = stars?.Count ?? 0,
    };

    /// <summary>The New Year on the shop front, or null when there is none to show or to come. Now: the visitor's own clock may be wrong.</summary>
    public static object? NewYear(NewYearSettings n, DateTimeOffset now) => !n.OnlyCountdown && (!n.Enabled || n.PreviewOnly || now >= n.EndsAt) ? null : new
    {
        Now = now, n.StartsAt, n.TargetAt, n.EndsAt, n.Target.Year, n.CountdownHeading, n.Announcement, n.Heading, n.Text, n.Characters, n.Fireworks, n.Confetti, n.BackgroundMoves, n.CharactersMove, n.MatchTheme, n.OnComputers, n.OnPhones,
    };

    public static object Address(PostalAddress a) => new { a.Name, a.Phone, a.Line1, a.Line2, a.City, a.StateCode, State = IndianStates.Name(a.StateCode), a.Pin };

    /// <summary>An order for its buyer. Notes and names of the team stay inside.</summary>
    public static object Order(Order o, IReadOnlyList<Shipment> parcels, IReadOnlyList<ReturnRequest> returns, IReadOnlyList<Refund> refunds, Invoice? invoice, StoreSettings store, string token, DateTimeOffset now) => new
    {
        o.Number, o.Status, o.CreatedAt, o.ConfirmedAt, o.DeliveredAt, o.Email, Address = Address(o.Address), o.NeedsDelivery, o.Subtotal, o.Discount, o.CouponCode, o.Shipping, o.Tax, o.Total, o.Paid, o.Refunded, Token = token, o.BuyerGstin,
        PayUntil = o.Status == OrderStatus.PendingPayment ? o.ExpiresAt : (DateTimeOffset?)null, CanPay = o.Status == OrderStatus.PendingPayment && o.ExpiresAt > now, Expired = o.CancelReason == OrderService.Expired, IsOffer = o.EnquiryId is not null,
        CanCancel = OrderStatusRules.CustomerMayCancel(o.Status),
        CanReturn = o.NeedsDelivery && o.Status is OrderStatus.Delivered or OrderStatus.PartiallyRefunded && (store.ReturnDays == 0 || o.DeliveredAt is null || now <= o.DeliveredAt.Value.AddDays(store.ReturnDays)),
        Items = o.Items.Select(i => new { i.Id, i.ProductId, i.Name, i.VariantName, i.Quantity, i.UnitPrice, i.Discount, i.Total, i.IsDigital, Image = Picture(i.ImageUrl), CanDownload = i.IsDigital && MayDownload(o.Status) }),
        History = o.Events.OrderBy(e => e.At).Select(e => new { e.To, e.At }),
        Parcels = parcels.Where(s => s.Status is not (ShipmentStatus.Cancelled or ShipmentStatus.Pending)).Select(s => new
        {
            s.Status, s.CourierName, s.Awb, s.TrackingUrl, s.IsReturn, News = s.Events.OrderByDescending(e => e.At).Select(e => new { e.Status, e.Words, e.Place, e.At }),
        }),
        Returns = returns.OrderBy(r => r.CreatedAt).Select(r => new { r.Reason, r.Status, r.Answer, r.CreatedAt }),
        Refunds = refunds.Where(r => r.Status != RefundStatus.Failed).Select(r => new { r.Amount, r.Status, r.CreatedAt }),
        Invoice = invoice?.Number,
    };

    public static bool MayDownload(OrderStatus status) => status is not (OrderStatus.PendingPayment or OrderStatus.Cancelled or OrderStatus.Refunded);

    public static object Enquiry(Enquiry e, string? offer, string? token) => new { e.Number, e.Kind, e.Text, e.Status, e.Answer, e.CreatedAt, Offer = offer, OfferToken = token };
}
