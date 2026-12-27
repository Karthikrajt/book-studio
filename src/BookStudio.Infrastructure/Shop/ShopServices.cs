using BookStudio.Core.Shop;
using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Infrastructure.Shop;

public static class ShopServices
{
    /// <summary>The gift shop's services, for the web app and the worker.</summary>
    public static IServiceCollection AddShop(this IServiceCollection services)
    {
        services.AddIdentityCore<ShopUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 10;
                options.Password.RequireNonAlphanumeric = options.Password.RequireUppercase = options.Password.RequireLowercase = options.Password.RequireDigit = false;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<ShopRole>()
            .AddEntityFrameworkStores<ShopDbContext>();

        services.AddScoped<ShopSettingsStore>();
        services.AddScoped<IntegrationStore>();
        services.AddScoped<ShopLog>();
        services.AddScoped<ShopSeed>();
        services.AddScoped<ShopImages>();
        services.AddScoped<StockService>();
        services.AddScoped<Purchasing>();
        services.AddScoped<CatalogService>();
        services.AddScoped<BookSync>();
        services.AddScoped<CheckoutService>();
        services.AddScoped<OrderService>();
        services.AddScoped<InvoiceService>();
        services.AddScoped<PaymentService>();
        services.AddScoped<ShippingService>();
        services.AddScoped<ShopReports>();
        services.AddScoped<ShopJobs>();
        services.AddScoped<OrderLinks>();
        services.AddScoped<Mailer>();

        // No request logs: the addresses and headers of these calls hold keys and customers' details.
        services.AddHttpClient<RazorpayGateway>(Quick).RemoveAllLoggers();
        services.AddHttpClient<ShiprocketProvider>(Quick).RemoveAllLoggers();
        services.AddHttpClient<DelhiveryProvider>(Quick).RemoveAllLoggers();
        services.AddHttpClient<MailSender>(Quick).RemoveAllLoggers();
        services.AddScoped<IPaymentGateway>(sp => sp.GetRequiredService<RazorpayGateway>());
        services.AddScoped<IShippingProvider>(sp => sp.GetRequiredService<ShiprocketProvider>());
        services.AddScoped<IShippingProvider>(sp => sp.GetRequiredService<DelhiveryProvider>());
        services.AddScoped<IShippingProvider, ManualProvider>();
        return services;
    }

    private static void Quick(HttpClient http) => http.Timeout = TimeSpan.FromSeconds(25);

    /// <summary>Plans the shop's regular jobs. Times are UTC; India is UTC+5:30.</summary>
    public static void AddShopJobs(this IRecurringJobManager jobs)
    {
        void Plan(string id, System.Linq.Expressions.Expression<Func<ShopJobs, Task>> work, string cron) => jobs.AddOrUpdate(id, ShopJobs.Queue, work, cron);
        Plan("shop-emails", j => j.SendEmails(CancellationToken.None), "* * * * *");
        Plan("shop-expired-orders", j => j.ExpireOrders(CancellationToken.None), "*/5 * * * *");
        Plan("shop-payments", j => j.SettlePayments(CancellationToken.None), "*/10 * * * *");
        Plan("shop-webhooks", j => j.RetryWebhooks(CancellationToken.None), "*/10 * * * *");
        Plan("shop-books", j => j.SyncBooks(CancellationToken.None), "*/15 * * * *");
        Plan("shop-parcels", j => j.FollowParcels(CancellationToken.None), "20 * * * *");
        Plan("shop-morning", j => j.Morning(CancellationToken.None), "45 1 * * *"); // 7:15 AM India
    }
}
