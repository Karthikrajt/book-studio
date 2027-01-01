using BookStudio.Infrastructure;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Kids;
using BookStudio.Infrastructure.Shop;
using Hangfire;

var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.AddBookStudioDefaults();

builder.Services.AddBookStudioDatabase(builder.Configuration);
builder.Services.AddBookStudioServices(builder.Configuration);

// Runs the queued jobs. Two at a time: the VPS has 2 CPUs and most time is spent waiting for AI.
builder.Services.AddHangfireServer(options =>
{
    options.WorkerCount = 2;
    options.ServerName = "bookstudio-worker";
});

// The gift shop's and the kids' app's jobs are short and must not wait behind a book that is being drawn, so they have their own queues.
builder.Services.AddHangfireServer(options =>
{
    options.WorkerCount = 1;
    options.ServerName = "shop-worker";
    options.Queues = [ShopJobs.Queue, KidsJobs.Queue];
});

builder.Services.AddHostedService<BookStudio.Worker.PushLoop>();

var host = builder.Build();

// A job that has used up its retries raises an alert on the Today screen.
GlobalJobFilters.Filters.Add(new FailedJobAlertFilter(host.Services.GetRequiredService<IServiceScopeFactory>()));

// Regular jobs. Times are UTC; India is UTC+5:30.
var recurring = host.Services.GetRequiredService<IRecurringJobManager>();
recurring.AddOrUpdate<BookJobs>("publish-due", j => j.PublishDue(), "*/15 * * * *");
recurring.AddOrUpdate<PictureJobs>("half-price-pictures", j => j.CheckOrders(CancellationToken.None), "*/10 * * * *");
recurring.AddOrUpdate<BookJobs>("nightly-backup", j => j.NightlyBackup(), "30 20 * * *");        // 2:00 AM India
recurring.AddOrUpdate<BookJobs>("weekly-files-backup", j => j.WeeklyFilesBackup(), "30 21 * * 6"); // Sunday 3:00 AM India
recurring.AddOrUpdate<BookJobs>("morning-summary", j => j.MorningSummary(), "30 1 * * *");       // 7:00 AM India
recurring.AddOrUpdate<SalesJobs>("etsy-sales-import", j => j.ImportEtsySales(), "0 1 * * *");      // 6:30 AM India
recurring.AddOrUpdate<SalesJobs>("gumroad-sales-import", j => j.ImportGumroadSales(), "10 1 * * *"); // 6:40 AM India
recurring.AddOrUpdate<PlannerJobs>("weekly-income-plan", j => j.PlanWeek(CancellationToken.None), "30 2 * * 1"); // Monday 8:00 AM India
recurring.AddOrUpdate<BookJobs>("weekly-cost-summary", j => j.WeeklyCostSummary(), "30 3 * * 0"); // Sunday 9:00 AM India

recurring.AddShopJobs();
recurring.AddOrUpdate<KidsJobs>("kids-watch-books", KidsJobs.Queue, j => j.WatchBooks(CancellationToken.None), "*/5 * * * *");
recurring.AddOrUpdate<KidsJobs>("kids-clean-artworks", KidsJobs.Queue, j => j.CleanArtworks(CancellationToken.None), "15 21 * * *"); // 2:45 AM India

host.Run();
