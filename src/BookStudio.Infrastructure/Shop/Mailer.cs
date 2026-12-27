using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;
using BookStudio.Core.Shop;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Shop;

/// <summary>The words an email starts with. {{name}} and the like are filled in when it is written.</summary>
public sealed record MailWords(string Name, string Subject, string Body, string? Button = null, bool ForTeam = false, bool Private = false);

/// <summary>Links in emails that open one order without signing in. The key can't be guessed or made by anyone else.</summary>
public sealed class OrderLinks(IDataProtectionProvider protection)
{
    private IDataProtector Protector => protection.CreateProtector("BookStudio.Shop.OrderLink.v1");

    public string Token(Order order) => Protector.Protect(order.Id.ToString("N"));

    public bool Fits(Order order, string? token)
    {
        try
        {
            return token is { Length: > 0 and < 1000 } && Protector.Unprotect(token) == order.Id.ToString("N");
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return false;
        }
    }
}

/// <summary>Writes the shop's emails into the database, together with whatever caused them. The worker sends them, so
/// a mail server that is down never stops an order, and nothing is sent for work that was undone.</summary>
public sealed partial class Mailer(ShopDbContext db, ShopSettingsStore settings, OrderLinks links, TimeProvider clock)
{
    public static readonly IReadOnlyDictionary<string, MailWords> Built = new Dictionary<string, MailWords>
    {
        ["welcome"] = new("Welcome", "Welcome to Dhi-Ruv’s Adventure", "Hello {{name}},\n\nThank you for making an account. You can now save your cart, keep a wishlist and follow your orders.", "Open the shop"),
        ["verify"] = new("Check your email address", "Please check your email address", "Hello {{name}},\n\nPress the button to tell us that this email address is yours. The link works for one day.\n\nIf you didn’t make an account, you can forget this email.", "This is my address", Private: true),
        ["reset"] = new("New password", "Choose a new password", "Hello {{name}},\n\nPress the button to choose a new password. The link works for one day and only once.\n\nIf you didn’t ask for this, you can forget this email: your password stays the same.", "Choose a password", Private: true),
        ["invite"] = new("Team invitation", "You can now manage the shop", "Hello {{name}},\n\nYou were added to the shop’s team. Press the button to choose your password. The link works for one day.", "Choose a password", Private: true),
        ["order-confirmed"] = new("Order confirmed", "Your order {{order}} is confirmed", "Hello {{name}},\n\nThank you! We have your order.\n\n{{items}}\n\nTotal: {{total}}", "See your order"),
        ["payment-receipt"] = new("Payment receipt", "We received {{total}} for order {{order}}", "Hello {{name}},\n\nYour payment of {{total}} arrived. Payment number: {{payment}}. Your invoice is on the page of your order.", "See your order"),
        ["payment-failed"] = new("Payment didn’t work", "Your payment for order {{order}} didn’t go through", "Hello {{name}},\n\nThe payment of {{total}} didn’t go through. If money left your account, your bank or the payment company sends it back.\n\nWe keep your things until {{until}}, so you can try again.", "Try again"),
        ["order-cancelled"] = new("Order cancelled", "Order {{order}} is cancelled", "Hello {{name}},\n\nYour order {{order}} is cancelled. {{note}}", "See your order"),
        ["shipment-created"] = new("Parcel being prepared", "Your order {{order}} is being packed", "Hello {{name}},\n\nWe are preparing your parcel with {{courier}}.", "See your order"),
        ["awb-generated"] = new("Parcel number", "The parcel number for order {{order}}", "Hello {{name}},\n\nYour parcel has the number {{awb}} at {{courier}}.", "Follow your parcel"),
        ["shipped"] = new("On its way", "Your order {{order}} is on its way", "Hello {{name}},\n\nYour parcel left us with {{courier}}. Its number is {{awb}}.", "Follow your parcel"),
        ["out-for-delivery"] = new("Coming today", "Your order {{order}} is out for delivery", "Hello {{name}},\n\nThe courier is bringing your parcel {{awb}}.", "Follow your parcel"),
        ["delivered"] = new("Delivered", "Your order {{order}} has arrived", "Hello {{name}},\n\nYour order was delivered. We hope it makes someone smile!\n\nIf something isn’t right, tell us on the page of your order.", "See your order"),
        ["refund"] = new("Refund", "We sent {{amount}} back for order {{order}}", "Hello {{name}},\n\nWe sent {{amount}} back the way you paid. Your bank may need a few days to show it.", "See your order"),
        ["return-status"] = new("Return news", "News about your return for order {{order}}", "Hello {{name}},\n\n{{note}}", "See your order"),
        ["enquiry"] = new("Enquiry received", "We have your request {{number}}", "Hello {{name}},\n\nThank you for writing to us. Your request has the number {{number}}. It is not an order, and you pay nothing.", "Follow your request"),
        ["enquiry-answer"] = new("Answer to an enquiry", "Our answer to your request {{number}}", "Hello {{name}},\n\n{{note}}", "Follow your request"),
        ["offer"] = new("Offer", "Our offer for your request {{number}}", "Hello {{name}},\n\nWe made an offer for you: {{total}}.\n\n{{items}}\n\nIt holds until {{until}}. You can look at it and pay on this page.", "See the offer"),
        ["team-notice"] = new("News for the team", "{{subject}}", "{{note}}", "Open the admin portal", ForTeam: true),
        ["test"] = new("Test email", "Test email from your shop", "This is a test. If you can read it, sending email works.", null),
    };

    /// <summary>Writes an email about an order.</summary>
    public async Task OrderAsync(string template, Order order, IReadOnlyDictionary<string, string>? more = null, CancellationToken cancellationToken = default)
    {
        var store = await settings.GetAsync(cancellationToken);
        var words = new Dictionary<string, string>
        {
            ["name"] = order.Address.Name, ["order"] = order.Number, ["total"] = Rupees(order.Total),
            ["items"] = string.Join("\n", order.Items.Select(i => $"{i.Quantity} × {i.Name}{(i.VariantName.Length > 0 ? $" ({i.VariantName})" : "")}: {Rupees(i.Total)}")),
            ["until"] = IndianTime(order.ExpiresAt),
        };
        foreach (var (key, value) in more ?? new Dictionary<string, string>())
        {
            words[key] = value;
        }

        await WriteAsync(template, order.Email, words, $"{store.SiteUrl}/#/order/{order.Number}?t={Uri.EscapeDataString(links.Token(order))}", order.Id, cancellationToken);
    }

    /// <summary>Writes an email to everyone in the team who may do <paramref name="permission"/>.</summary>
    public async Task TeamAsync(string permission, string subject, string note, string page, CancellationToken cancellationToken = default)
    {
        var store = await settings.GetAsync(cancellationToken);
        var people = await (from user in db.Users
                            join link in db.UserRoles on user.Id equals link.UserId
                            join claim in db.RoleClaims on link.RoleId equals claim.RoleId
                            where user.IsStaff && !user.Blocked && user.Email != null && claim.ClaimType == ShopRole.PermissionClaim && claim.ClaimValue == permission
                            select user.Email).Distinct().ToListAsync(cancellationToken);
        foreach (var email in people)
        {
            await WriteAsync("team-notice", email!, new Dictionary<string, string> { ["subject"] = subject, ["note"] = note }, $"{store.SiteUrl}/admin/{page}", null, cancellationToken);
        }
    }

    public async Task WriteAsync(string template, string to, IReadOnlyDictionary<string, string> words, string? link, Guid? orderId, CancellationToken cancellationToken = default)
    {
        var built = Built[template];
        var own = await db.EmailTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Key == template, cancellationToken);
        if (own is { Enabled: false } && !built.Private)
        {
            return;
        }

        var now = clock.GetUtcNow();
        db.Emails.Add(new EmailMessage
        {
            To = to, Template = template, OrderId = orderId, Private = built.Private, CreatedAt = now, NextTryAt = now,
            Subject = ShopDb.Short(Fill(own?.Subject is { Length: > 0 } s ? s : built.Subject, words, html: false), 200),
            Html = Page(Fill(own?.Body is { Length: > 0 } b ? b : built.Body, words, html: true), built.Button, link),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>How an email looks with made-up words, for the admin portal.</summary>
    public static string Preview(string template, string body)
    {
        var sample = Marks().Matches(body).Select(m => m.Groups[1].Value).Distinct().ToDictionary(k => k, k => $"[{k}]");
        return Page(Fill(body, sample, html: true), Built[template].Button, "#");
    }

    public static string Rupees(decimal amount) => "₹" + amount.ToString(amount == decimal.Truncate(amount) ? "N0" : "N2", System.Globalization.CultureInfo.GetCultureInfo("en-IN"));

    public static string IndianTime(DateTimeOffset at) => at.ToOffset(TimeSpan.FromMinutes(330)).ToString("d MMM, h:mm tt", System.Globalization.CultureInfo.InvariantCulture);

    // Every value is made safe for HTML, so a customer's name can't put anything into an email.
    private static string Fill(string text, IReadOnlyDictionary<string, string> words, bool html)
    {
        text = html ? WebUtility.HtmlEncode(text) : text;
        return Marks().Replace(text, m => words.GetValueOrDefault(m.Groups[1].Value) is { } value ? (html ? WebUtility.HtmlEncode(value) : value) : "");
    }

    private static string Page(string body, string? button, string? link)
    {
        var paragraphs = string.Concat(body.Split("\n\n").Where(p => p.Trim().Length > 0).Select(p => $"<p style=\"margin:0 0 16px\">{p.Trim().Replace("\n", "<br>", StringComparison.Ordinal)}</p>"));
        var action = button is null || link is null ? "" : $"<p style=\"margin:24px 0 0\"><a href=\"{WebUtility.HtmlEncode(link)}\" style=\"display:inline-block;padding:14px 26px;border-radius:14px;background:#d8372f;color:#ffffff;font-weight:bold;text-decoration:none\">{WebUtility.HtmlEncode(button)}</a></p>";
        return $"<!DOCTYPE html><html lang=\"en\"><body style=\"margin:0;padding:24px 12px;background:#fff8ea;font-family:Nunito,Verdana,sans-serif;font-size:16px;line-height:1.5;color:#14234f\"><div style=\"max-width:560px;margin:0 auto\"><p style=\"margin:0 0 14px;font-size:22px;font-weight:bold\">Dhi-Ruv’s Adventure</p><div style=\"padding:26px;border-radius:20px;background:#ffffff\">{paragraphs}{action}</div><p style=\"margin:16px 0 0;font-size:13px;color:#4a5375\">You get this email because of something you did in our shop. It is not advertising.</p></div></body></html>";
    }

    [GeneratedRegex(@"\{\{\s*([a-z]+)\s*\}\}")]
    private static partial Regex Marks();
}

/// <summary>Sends the waiting emails, through Gmail's API (with permission to send only) or any mail service with SMTP.</summary>
public sealed class MailSender(ShopDbContext db, HttpClient http, IntegrationStore integrations, IConfiguration configuration, TimeProvider clock, ILogger<MailSender> logger)
{
    /// <summary>The only thing the shop may do with the Gmail account: send. It can't read the mailbox.</summary>
    public const string GmailScope = "https://www.googleapis.com/auth/gmail.send";
    private const int MaxAttempts = 8;

    public async Task SendWaitingAsync(CancellationToken cancellationToken = default)
    {
        var values = await integrations.GetAsync(IntegrationStore.Email, cancellationToken);
        if (!values.Ready)
        {
            return; // They wait, and go out when email is set up.
        }

        var now = clock.GetUtcNow();
        var waiting = await db.Emails.Where(e => e.Status == EmailStatus.Waiting && e.NextTryAt <= now).OrderBy(e => e.CreatedAt).Take(50).ToListAsync(cancellationToken);
        foreach (var email in waiting)
        {
            email.Attempts++;
            if (email.Private && email.CreatedAt < now.AddDays(-1))
            {
                (email.Status, email.Error, email.Html) = (EmailStatus.Failed, "The link in it was too old to send.", "");
                await db.SaveChangesAsync(cancellationToken);
                continue;
            }

            try
            {
                await SendAsync(values, email.To, email.Subject, email.Html, cancellationToken);
                (email.Status, email.SentAt, email.Error) = (EmailStatus.Sent, clock.GetUtcNow(), null);
                await integrations.NoteAsync(IntegrationStore.Email, null, cancellationToken);
            }
            catch (IntegrationException ex)
            {
                logger.LogWarning("Email {Id} ({Template}) was not sent: {Reason}", email.Id, email.Template, ex.Message);
                email.Error = ShopDb.Short(ex.Message);
                email.NextTryAt = clock.GetUtcNow().AddMinutes(Math.Pow(3, Math.Min(email.Attempts, 6)));
                if (email.Attempts >= MaxAttempts)
                {
                    email.Status = EmailStatus.Failed;
                }

                await integrations.NoteAsync(IntegrationStore.Email, ex.Message, cancellationToken);
            }

            if (email.Private && email.Status != EmailStatus.Waiting)
            {
                email.Html = "";
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>Sends one email now, to prove that sending works.</summary>
    public async Task TestAsync(string to, CancellationToken cancellationToken = default)
    {
        var values = await integrations.GetAsync(IntegrationStore.Email, cancellationToken);
        if (!values.Configured)
        {
            throw new ShopRuleException("Fill in the sender first.");
        }

        var words = Mailer.Built["test"];
        await SendAsync(values, to, words.Subject, Mailer.Preview("test", words.Body), cancellationToken);
    }

    private Task SendAsync(IntegrationValues values, string to, string subject, string html, CancellationToken cancellationToken) =>
        values["Provider"].Equals("gmail", StringComparison.OrdinalIgnoreCase)
            ? GmailAsync(values, to, subject, html, cancellationToken)
            : SmtpAsync(values, to, subject, html, cancellationToken);

    private async Task GmailAsync(IntegrationValues values, string to, string subject, string html, CancellationToken cancellationToken)
    {
        var google = await integrations.GetAsync(IntegrationStore.Google, cancellationToken);
        if (values["GmailRefreshToken"].Length == 0 || !google.Configured)
        {
            throw new IntegrationException("Gmail isn't connected yet. Press “Connect Gmail”.", passing: false);
        }

        var answer = await http.JsonAsync(new HttpRequestMessage(HttpMethod.Post, configuration["Shop:google:TokenUrl"] ?? "https://oauth2.googleapis.com/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = google["ClientId"], ["client_secret"] = google["ClientSecret"], ["refresh_token"] = values["GmailRefreshToken"], ["grant_type"] = "refresh_token",
            }),
        }, "Google", cancellationToken);
        var mime = new StringBuilder()
            .Append("From: ").Append(Header(values["SenderName"])).Append(" <").Append(Address(values["SenderEmail"])).Append(">\r\n")
            .Append("To: <").Append(Address(to)).Append(">\r\n")
            .Append("Subject: ").Append(Header(subject)).Append("\r\n")
            .Append("MIME-Version: 1.0\r\nContent-Type: text/html; charset=utf-8\r\nContent-Transfer-Encoding: base64\r\n\r\n")
            .Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(html), Base64FormattingOptions.InsertLineBreaks)).ToString();
        var request = new HttpRequestMessage(HttpMethod.Post, configuration["Shop:email:GmailUrl"] ?? "https://gmail.googleapis.com/gmail/v1/users/me/messages/send")
        {
            Content = JsonContent.Create(new { raw = System.Buffers.Text.Base64Url.EncodeToString(Encoding.UTF8.GetBytes(mime)) }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", answer.At("access_token").Text());
        await http.JsonAsync(request, "Gmail", cancellationToken);
    }

    private static async Task SmtpAsync(IntegrationValues values, string to, string subject, string html, CancellationToken cancellationToken)
    {
        if (values["SmtpHost"].Length == 0)
        {
            throw new IntegrationException("The SMTP server isn't filled in.", passing: false);
        }

        try
        {
            using var client = new SmtpClient(values["SmtpHost"], int.TryParse(values["SmtpPort"], out var port) ? port : 587)
            {
                EnableSsl = !values["SmtpHost"].Equals("localhost", StringComparison.OrdinalIgnoreCase),
                Timeout = 20_000,
                Credentials = values["SmtpUser"].Length > 0 ? new NetworkCredential(values["SmtpUser"], values["SmtpPassword"]) : null,
            };
            using var message = new MailMessage(new MailAddress(Address(values["SenderEmail"]), values["SenderName"], Encoding.UTF8), new MailAddress(Address(to)))
            {
                Subject = subject, SubjectEncoding = Encoding.UTF8, Body = html, BodyEncoding = Encoding.UTF8, IsBodyHtml = true,
            };
            await client.SendMailAsync(message, cancellationToken);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException)
        {
            throw new IntegrationException($"The mail server didn't take the email: {ex.Message}", passing: true, ex);
        }
    }

    private static string Header(string text) => $"=?utf-8?B?{Convert.ToBase64String(Encoding.UTF8.GetBytes(text))}?=";

    private static string Address(string email) => MailAddress.TryCreate(email, out var a) ? a.Address : throw new IntegrationException("An email address doesn't look right.", passing: false);
}
