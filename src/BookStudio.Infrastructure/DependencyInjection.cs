using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Planning;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Ai.OpenAi;
using BookStudio.Infrastructure.Backup;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Files;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Kids;
using BookStudio.Infrastructure.Listings;
using BookStudio.Infrastructure.Planning;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Infrastructure.Push;
using BookStudio.Infrastructure.Settings;
using BookStudio.Infrastructure.Shop;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using BookStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection;

namespace BookStudio.Infrastructure;

/// <summary>Registers the Infrastructure services for the web app and the worker.</summary>
public static class DependencyInjection
{
    /// <summary>Adds the PostgreSQL database. The connection string comes from
    /// <c>ConnectionStrings:Default</c> (on the VPS: <c>/etc/bookstudio/bookstudio.env</c>).</summary>
    public static IServiceCollection AddBookStudioDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = ConnectionString(configuration);
        // The factory also registers the context itself as a scoped service (used by Identity and jobs).
        services.AddDbContextFactory<BookStudioDbContext>(options => options.UseNpgsql(connectionString));
        services.AddDbContextFactory<ShopDbContext>(options => ShopDbContext.Configure(options, connectionString));
        services.AddDbContextFactory<KidsDbContext>(options => KidsDbContext.Configure(options, connectionString));
        return services;
    }

    /// <summary>Adds everything the app does: AI (fake until keys are set), files, generators, listings,
    /// publishing, backups and the job queue client.</summary>
    public static IServiceCollection AddBookStudioServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.Configure<AiOptions>(configuration.GetSection("Ai"));
        services.Configure<BookStudioOptions>(configuration.GetSection("Books"));
        services.Configure<StoreRulesOptions>(o => configuration.GetSection("Stores").Bind(o.Rules));
        services.Configure<PlannerOptions>(configuration.GetSection("Planner"));
        services.Configure<TrendOptions>(configuration.GetSection("Trends"));
        services.Configure<BookStudio.Core.Stories.HistoryOptions>(configuration.GetSection("History"));
        services.Configure<EtsyOptions>(configuration.GetSection("Etsy"));
        services.Configure<GumroadOptions>(configuration.GetSection("Gumroad"));
        services.Configure<BackupOptions>(configuration.GetSection("Backup"));

        var filesRoot = configuration["Files:Root"];
        if (string.IsNullOrWhiteSpace(filesRoot))
        {
            filesRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".bookstudio", "files");
        }

        services.AddSingleton<IFileStore>(new LocalFileStore(filesRoot));
        services.AddSingleton(sp =>
        {
            var o = sp.GetRequiredService<IOptions<BookStudioOptions>>().Value;
            return new ContentSafety(o.BlockedNames.Count > 0 ? o.BlockedNames : null, o.BlockedWords.Count > 0 ? o.BlockedWords : null);
        });

        // Encryption keys for sign-in cookies and the saved AI key. Web app and worker share them on disk, so
        // a restart doesn't sign the owner out and the worker can read the key the web app saved.
        var dataProtection = services.AddDataProtection().SetApplicationName("BookStudio");
        if (configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }

        // AI: the service chosen in Settings (or, before that, the server's "Ai" section). The stand-in
        // models are used until a real provider and key are set.
        services.AddSingleton<AiServiceCache>();
        services.AddScoped<AiServiceStore>();
        services.AddScoped<Admins>();
        services.AddHostedService<AiServiceRefresher>();
        services.AddHttpClient<OpenAiClient>((sp, http) =>
            http.Timeout = TimeSpan.FromSeconds(sp.GetRequiredService<IOptions<AiOptions>>().Value.OpenAi.TimeoutSeconds));
        services.AddHttpClient<BookStudio.Infrastructure.Ai.Google.GoogleImageClient>((sp, http) =>
            http.Timeout = TimeSpan.FromSeconds(sp.GetRequiredService<IOptions<AiOptions>>().Value.OpenAi.TimeoutSeconds));
        services.AddScoped<ITextModel>(sp => UsesFake(sp) ? new FakeTextModel(FakeCost(sp)) : sp.GetRequiredService<OpenAiClient>());
        services.AddScoped<IImageModel>(sp => UsesFake(sp) ? new FakeImageModel(FakeCost(sp)) : sp.GetRequiredService<OpenAiClient>());
        services.AddScoped<IVisionModel>(sp => UsesFake(sp) ? new FakeVisionModel(FakeCost(sp)) : sp.GetRequiredService<OpenAiClient>());

        services.AddScoped<AppSettings>();
        services.AddScoped<Branding>();
        services.AddScoped<BookDefaultsStore>();
        services.AddScoped<DraftEditor>();
        services.AddScoped<BookUpdater>();
        services.AddScoped<BookStudio.Infrastructure.Layout.PrintChecker>();
        services.AddScoped<QualityReporter>();
        services.AddScoped<BookStudio.Infrastructure.Publishing.PublishingPackage>();
        services.AddScoped<DrawingChoice>();
        services.AddScoped<AiGateway>();
        services.AddScoped<PictureOrders>();
        services.AddScoped<AiServiceTester>();
        services.AddScoped<CostEstimator>();
        services.AddScoped<PromptLibrary>();
        services.AddScoped<PromptTrial>();
        services.AddScoped<BookStudio.Infrastructure.Characters.CharacterStudio>();
        services.AddScoped<BookStudio.Infrastructure.Characters.CharacterReferences>();
        services.AddScoped<BookStudio.Infrastructure.Characters.KiteSquadCast>();
        services.AddScoped<BookStudio.Infrastructure.Characters.FriendsCast>();
        services.AddSingleton(_ => BookStudio.Infrastructure.Characters.ClassicCharacterFile.Load());
        services.AddSingleton(_ => BookStudio.Infrastructure.Stories.ClassicStoryFile.Load());
        services.AddSingleton<BookStudio.Core.Characters.Gods>();
        services.AddSingleton(_ => BookStudio.Infrastructure.Things.ThingFile.Load());
        services.AddScoped<BookStudio.Infrastructure.Characters.LibraryCast>();
        services.AddScoped<ColouringGenerator>();
        services.AddScoped<BookStudio.Infrastructure.Stories.HistoryGuide>();
        services.AddScoped<BookStudio.Infrastructure.Stories.HistoryResearcher>();
        services.AddScoped<BookStudio.Infrastructure.Books.HistoryWorkflow>();
        services.AddScoped<BookStudio.Infrastructure.Stories.StoryEditor>();
        services.AddScoped<BookStudio.Infrastructure.Stories.StoryReviewer>();
        services.AddScoped<BookStudio.Infrastructure.Stories.StoryGenerator>();
        services.AddScoped<BookStudio.Infrastructure.Stories.CollectionGenerator>();
        services.AddScoped<BookStudio.Infrastructure.Stories.StoryImprover>();
        services.AddScoped<BookStudio.Infrastructure.Stories.EditionMaker>();
        services.AddScoped<BookStudio.Infrastructure.Books.StoryCollectionWorkflow>();
        services.AddScoped<ListingBuilder>();
        services.AddScoped<Publisher>();
        services.AddScoped<BookWorkflow>();
        services.AddScoped<RefusedPictures>();
        services.AddScoped<DatabaseBackup>();
        services.AddScoped<FilesBackup>();
        services.AddScoped<BookJobLock>();
        services.AddScoped<PictureTest>();
        services.AddScoped<PictureTestResults>();
        services.AddScoped<BookJobs>();
        services.AddScoped<SalesJobs>();
        services.AddScoped<ProfitCalculator>();
        services.AddScoped<IncomePlanner>();
        services.AddScoped<TrendFinder>();
        services.AddScoped<PlannerJobs>();
        services.AddHttpClient<EtsyConnection>();
        services.AddScoped<EtsyClient>();
        services.AddScoped<StoreRelease>();
        services.AddScoped<IStoreClient>(sp => sp.GetRequiredService<EtsyClient>());
        services.AddScoped<EtsySalesImporter>();
        // No request log: Gumroad's upload addresses are temporary keys.
        services.AddHttpClient<GumroadConnection>().RemoveAllLoggers();
        services.AddScoped<GumroadClient>();
        services.AddScoped<IStoreClient>(sp => sp.GetRequiredService<GumroadClient>());
        services.AddScoped<GumroadUploadTest>();
        services.AddScoped<GumroadSalesImporter>();
        services.AddScoped<SellOnGumroad>();

        // Notifications on phones and computers (specs/049-notifications). No request log: a push address is as good as a key.
        services.AddHttpClient(PushSender.Client, http => http.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false }).RemoveAllLoggers();
        services.AddScoped<PushSender>();
        services.AddScoped<PushNews>();

        // The gift shop (specs/043-online-shop).
        services.AddShop();
        services.AddScoped<KidsSettingsStore>();
        services.AddScoped<KidsSessions>();
        services.AddScoped<ArtworkService>();
        services.AddScoped<TitleService>();
        services.AddScoped<VoiceService>();
        services.AddScoped<GameService>();
        services.AddScoped<ReleaseBuilder>();
        services.AddScoped<KidsJobs>();

        // Job queue: Hangfire with its tables in PostgreSQL (schema "hangfire").
        var connectionString = ConnectionString(configuration);
        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(o => o.UseNpgsqlConnection(connectionString), new PostgreSqlStorageOptions
            {
                PrepareSchemaIfNecessary = true,
                QueuePollInterval = TimeSpan.FromSeconds(5),
            }));
        return services;
    }

    private static bool UsesFake(IServiceProvider sp) => sp.GetRequiredService<AiServiceCache>().Current.UsesFake;

    private static decimal FakeCost(IServiceProvider sp) => sp.GetRequiredService<AiServiceCache>().Current.FakeCostUsd;

    private static string ConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException(
            "ConnectionStrings:Default is not set. Set the ConnectionStrings__Default environment variable.");
}
