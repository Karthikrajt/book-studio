using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookStudio.Core.Shop;
using Microsoft.Extensions.Configuration;

namespace BookStudio.Infrastructure.Shop;

/// <summary>Razorpay's API (https://razorpay.com/docs/api/). Amounts go over the wire in paise. The secret stays on the
/// server; the customer's browser only gets the key id.</summary>
public sealed class RazorpayGateway(HttpClient http, IntegrationStore integrations, IConfiguration configuration) : IPaymentGateway
{
    private const string Company = "Razorpay";

    // Only the server's own settings can point somewhere else (a stand-in for tests), never the admin portal.
    private Uri Base => new(configuration["Shop:razorpay:BaseUrl"] ?? "https://api.razorpay.com/v1/");

    public async Task<string> CreateOrderAsync(string receipt, decimal amount, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Post, "orders", new { amount = Paise(amount), currency = "INR", receipt }, null, cancellationToken);
        return json.At("id").Text() ?? throw new IntegrationException("Razorpay made no order.", passing: true);
    }

    public async Task<GatewayPayment> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default) =>
        ReadPayment(await SendAsync(HttpMethod.Get, $"payments/{Id(paymentId)}", null, null, cancellationToken));

    public async Task<IReadOnlyList<GatewayPayment>> GetOrderPaymentsAsync(string providerOrderId, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Get, $"orders/{Id(providerOrderId)}/payments", null, null, cancellationToken);
        return json.At("items") is { ValueKind: JsonValueKind.Array } items ? [.. items.EnumerateArray().Select(ReadPayment)] : [];
    }

    public async Task<GatewayPayment> CaptureAsync(string paymentId, decimal amount, CancellationToken cancellationToken = default) =>
        ReadPayment(await SendAsync(HttpMethod.Post, $"payments/{Id(paymentId)}/capture", new { amount = Paise(amount), currency = "INR" }, null, cancellationToken));

    public async Task<GatewayRefund> RefundAsync(string paymentId, decimal amount, string key, CancellationToken cancellationToken = default) =>
        ReadRefund(await SendAsync(HttpMethod.Post, $"payments/{Id(paymentId)}/refund", new { amount = Paise(amount), speed = "normal", receipt = key }, key, cancellationToken));

    public async Task<GatewayRefund> GetRefundAsync(string refundId, CancellationToken cancellationToken = default) =>
        ReadRefund(await SendAsync(HttpMethod.Get, $"refunds/{Id(refundId)}", null, null, cancellationToken));

    /// <summary>A small real call that only works with the right keys.</summary>
    public Task TestAsync(CancellationToken cancellationToken = default) => SendAsync(HttpMethod.Get, "payments?count=1", null, null, cancellationToken);

    public static GatewayPayment ReadPayment(JsonElement json) => new(
        json.At("id").Text() ?? "", json.At("order_id").Text(), json.At("status").Text() ?? "", (json.At("amount").Number() ?? 0) / 100,
        json.At("currency").Text() ?? "", json.At("method").Text(), json.At("error_description").Text());

    public static GatewayRefund ReadRefund(JsonElement json) => new(
        json.At("id").Text() ?? "", json.At("payment_id").Text() ?? "", json.At("status").Text() ?? "", (json.At("amount").Number() ?? 0) / 100);

    /// <summary>What Razorpay's checkout hands to the browser after a payment is signed with our key secret.</summary>
    public static bool CheckoutSignatureFits(string providerOrderId, string paymentId, string signature, string keySecret) =>
        SignatureFits(Encoding.UTF8.GetBytes($"{providerOrderId}|{paymentId}"), signature, keySecret);

    /// <summary>Checks a signature over the exact bytes that arrived, in a time that tells an attacker nothing.</summary>
    public static bool SignatureFits(byte[] body, string signature, string secret) =>
        secret.Length > 0 && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body))),
            Encoding.UTF8.GetBytes(signature));

    private static long Paise(decimal rupees) => (long)PriceCalculator.Round(rupees * 100);

    private static string Id(string id) => id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') && id.Length is > 0 and < 60
        ? id : throw new ShopRuleException("This payment number doesn't look right.");

    private async Task<JsonElement> SendAsync(HttpMethod method, string path, object? body, string? refundKey, CancellationToken cancellationToken)
    {
        var values = await integrations.GetAsync(IntegrationStore.Razorpay, cancellationToken);
        values.EnsureReady();
        var request = new HttpRequestMessage(method, new Uri(Base, path)) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{values["KeyId"]}:{values["KeySecret"]}")));
        if (refundKey is not null)
        {
            request.Headers.Add("X-Refund-Idempotency", refundKey);
        }

        return await http.JsonAsync(request, Company, cancellationToken);
    }
}
