using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Planning;
using BookStudio.Core.Prompts;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace BookStudio.Infrastructure.Data;

/// <summary>The app's database: sign-in accounts plus every book, page, approval and cost.</summary>
public sealed class BookStudioDbContext(DbContextOptions<BookStudioDbContext> options)
    : IdentityDbContext<AppUser>(options)
{
    public DbSet<Book> Books => Set<Book>();
    public DbSet<Series> Series => Set<Series>();
    public DbSet<Character> Characters => Set<Character>();
    public DbSet<BookVersion> BookVersions => Set<BookVersion>();
    public DbSet<Page> Pages => Set<Page>();
    public DbSet<StoryPart> StoryParts => Set<StoryPart>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<Approval> Approvals => Set<Approval>();
    public DbSet<HumanEdit> HumanEdits => Set<HumanEdit>();
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<PublishJob> PublishJobs => Set<PublishJob>();
    public DbSet<PlatformQuota> PlatformQuotas => Set<PlatformQuota>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<Cost> Costs => Set<Cost>();
    public DbSet<BookStudio.Core.Ai.PictureOrder> PictureOrders => Set<BookStudio.Core.Ai.PictureOrder>();
    public DbSet<PromptTemplate> PromptTemplates => Set<PromptTemplate>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<BookProposal> BookProposals => Set<BookProposal>();
    public DbSet<TrendRun> TrendRuns => Set<TrendRun>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<PushDevice> PushDevices => Set<PushDevice>();

    /// <summary>How small value lists (check results, AI-disclosure answers) are kept as JSON.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Enums are stored as text, so the database reads plainly and reordering an enum is safe.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
        configurationBuilder.Properties<decimal>().HavePrecision(12, 4);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Book>(b =>
        {
            b.Property(x => x.Title).HasMaxLength(200);
            b.Property(x => x.Subtitle).HasMaxLength(200);
            b.Property(x => x.Idea).HasMaxLength(1000);
            b.Property(x => x.Theme).HasMaxLength(200);
            b.Property(x => x.AgeRange).HasMaxLength(20);
            b.Property(x => x.Language).HasMaxLength(40);
            b.Property(x => x.PenName).HasMaxLength(100);
            b.Property(x => x.StoryKind).HasMaxLength(40);
            b.Property(x => x.DrawingService).HasMaxLength(BookStudio.Core.Ai.DrawingServices.MaxLength);
            b.Property(x => x.StoryConcepts).HasMaxLength(Book.MaxStoryConceptsLength);
            b.Property(x => x.FriendsLook).HasMaxLength(Friends.MaxLookLength);
            b.Property(x => x.LibraryCharacterIds).HasMaxLength(BookStudio.Core.Characters.LibraryStars.MaxIdsLength);
            b.Property(x => x.LibraryThingIds).HasMaxLength(BookStudio.Core.Characters.LibraryStars.MaxIdsLength);
            b.Property(x => x.LibraryStoryIds).HasMaxLength(BookStudio.Core.Stories.StoryLibrary.MaxIdsLength);
            b.HasIndex(x => x.EditionOfId);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.Status);
            b.Property(x => x.ArchivedAt);
            b.Property(x => x.ArchivedBy).HasMaxLength(256);
            b.Property(x => x.StatusChangedAt);
            b.HasIndex(x => x.Status);
            b.HasOne(x => x.Series).WithMany().HasForeignKey(x => x.SeriesId).OnDelete(DeleteBehavior.SetNull);
            b.HasMany(x => x.Versions).WithOne().HasForeignKey(v => v.BookId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Approvals).WithOne().HasForeignKey(a => a.BookId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Listings).WithOne().HasForeignKey(l => l.BookId).OnDelete(DeleteBehavior.Cascade);
            b.Ignore(x => x.CurrentVersion);
            b.Ignore(x => x.TypeLabel);
        });

        builder.Entity<Series>(b =>
        {
            b.Property(x => x.Name).HasMaxLength(200);
            b.HasMany(x => x.Characters).WithOne().HasForeignKey(c => c.SeriesId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Character>(b =>
        {
            b.Property(x => x.Name).HasMaxLength(Character.MaxNameLength);
            b.Property(x => x.ApprovedBy).HasMaxLength(256);
            b.HasIndex(x => new { x.LineageId, x.Version }).IsUnique();
            b.Ignore(x => x.CanChange);
            b.HasOne(x => x.ReferenceAsset).WithMany().HasForeignKey(x => x.ReferenceAssetId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<BookVersion>(b =>
        {
            b.HasIndex(x => new { x.BookId, x.Number }).IsUnique();
            b.Property(x => x.ManuscriptJson).HasColumnType("jsonb");
            b.Property(x => x.CoverColour).HasMaxLength(9);
            b.Property(x => x.BackCoverText).HasMaxLength(1000);
            b.Property(x => x.Hero).HasMaxLength(BookVersion.MaxHeroLength);
            b.Property(x => x.HelpsKids).HasMaxLength(BookVersion.MaxHelpsKidsLength);
            b.Property(x => x.VisualBibleJson).HasMaxLength(VisualBible.MaxJsonLength);
            b.Ignore(x => x.VisualBible);
            b.Property(x => x.StoryPlanJson).HasColumnType("jsonb");
            b.Property(x => x.StoryReviewJson).HasColumnType("jsonb");
            b.Ignore(x => x.StoryPlan);
            b.Ignore(x => x.UsesCoverArt);
            b.HasMany(x => x.Pages).WithOne().HasForeignKey(p => p.BookVersionId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.StoryParts).WithOne().HasForeignKey(p => p.BookVersionId).OnDelete(DeleteBehavior.Cascade);

            // A story collection's stories are tiny and every version copy needs them, so they always come with the version.
            b.Navigation(x => x.StoryParts).AutoInclude();
        });

        builder.Entity<StoryPart>(b =>
        {
            b.HasIndex(x => new { x.BookVersionId, x.Number }).IsUnique();
            b.Property(x => x.Concept).HasMaxLength(StoryPart.MaxConceptLength);
            b.Property(x => x.Title).HasMaxLength(StoryPart.MaxTitleLength);
            b.Property(x => x.ApprovedBy).HasMaxLength(256);
        });

        builder.Entity<Page>(b =>
        {
            b.HasIndex(x => new { x.BookVersionId, x.Number }).IsUnique();
            b.Property(x => x.Subject).HasMaxLength(500);
            b.Property(x => x.RedoSubject).HasMaxLength(500);
            b.Property(x => x.Name).HasMaxLength(Page.MaxNameLength);
            b.Property(x => x.Fact).HasMaxLength(Page.MaxFactLength);
            b.Property(x => x.TextPlacement).HasMaxLength(10);
            b.HasOne(x => x.Image).WithMany().HasForeignKey(x => x.ImageAssetId).OnDelete(DeleteBehavior.SetNull);
            b.Property(x => x.Checks).HasColumnType("jsonb").HasConversion(
                v => JsonSerializer.Serialize(v, Json),
                v => JsonSerializer.Deserialize<List<PageCheck>>(v, Json) ?? new List<PageCheck>(),
                new ValueComparer<List<PageCheck>>(
                    (a, b) => JsonSerializer.Serialize(a, Json) == JsonSerializer.Serialize(b, Json),
                    v => JsonSerializer.Serialize(v, Json).GetHashCode(),
                    v => JsonSerializer.Deserialize<List<PageCheck>>(JsonSerializer.Serialize(v, Json), Json)!));
            b.Ignore(x => x.Flagged);
        });

        builder.Entity<Asset>(b =>
        {
            b.Property(x => x.FilePath).HasMaxLength(500);
            b.Property(x => x.Model).HasMaxLength(100);
            b.Property(x => x.PromptKey).HasMaxLength(100);
            b.Property(x => x.View).HasMaxLength(20);
            b.Property(x => x.Origin).HasMaxLength(20);
            b.Property(x => x.ReferenceCharacterIds).HasMaxLength(400);
            b.Ignore(x => x.Generation);
            b.HasIndex(x => x.BookId);
            b.HasIndex(x => x.CharacterId);
        });

        builder.Entity<Approval>(b =>
        {
            b.Property(x => x.By).HasMaxLength(256);
            b.ToTable(t => t.HasCheckConstraint("CK_Approvals_Gate", "\"Gate\" BETWEEN 1 AND 3"));
        });

        builder.Entity<HumanEdit>(b =>
        {
            b.Property(x => x.Field).HasMaxLength(100);
            b.Property(x => x.By).HasMaxLength(256);
            b.HasIndex(x => x.BookId);
        });

        builder.Entity<Listing>(b =>
        {
            b.HasIndex(x => new { x.BookId, x.Store, x.Format }).IsUnique();
            b.Property(x => x.Title).HasMaxLength(200);
            b.Property(x => x.Subtitle).HasMaxLength(200);
            b.Property(x => x.Currency).HasMaxLength(3);
            b.Property(x => x.StoreUrl).HasMaxLength(500);
            b.Property(x => x.AiDisclosure).HasColumnType("jsonb").HasConversion(
                v => JsonSerializer.Serialize(v, Json),
                v => JsonSerializer.Deserialize<AiDisclosure>(v, Json) ?? new AiDisclosure(),
                new ValueComparer<AiDisclosure>(
                    (a, b) => JsonSerializer.Serialize(a, Json) == JsonSerializer.Serialize(b, Json),
                    v => JsonSerializer.Serialize(v, Json).GetHashCode(),
                    v => JsonSerializer.Deserialize<AiDisclosure>(JsonSerializer.Serialize(v, Json), Json)!));
        });

        builder.Entity<PublishJob>(b =>
        {
            b.HasOne(x => x.Listing).WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => x.ScheduledFor);
            b.Property(x => x.StepsDone).HasMaxLength(200);
        });

        builder.Entity<PlatformQuota>(b => b.HasIndex(x => new { x.Store, x.Format, x.WeekStart }).IsUnique());

        builder.Entity<Sale>(b =>
        {
            b.Property(x => x.Currency).HasMaxLength(3);
            b.HasIndex(x => new { x.Store, x.StoreItemId, x.Date });
            b.Property(x => x.StoreLineId).HasMaxLength(64);
            b.HasIndex(x => new { x.Store, x.StoreLineId }).IsUnique().HasFilter("\"StoreLineId\" IS NOT NULL");
        });

        builder.Entity<Cost>(b =>
        {
            b.HasIndex(x => x.At);
            b.HasIndex(x => x.BookId);
        });

        builder.Entity<BookStudio.Core.Ai.PictureOrder>(b =>
        {
            b.Property(x => x.Purpose).HasMaxLength(BookStudio.Core.Ai.PictureOrder.MaxPurposeLength);
            b.Property(x => x.RemoteId).HasMaxLength(200);
            b.Property(x => x.Problem).HasMaxLength(BookStudio.Core.Ai.PictureOrder.MaxProblemLength);
            b.HasIndex(x => new { x.BookId, x.Purpose }).IsUnique().HasFilter("\"UsedAt\" IS NULL");
            b.HasOne<Book>().WithMany().HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PromptTemplate>(b =>
        {
            b.Property(x => x.Key).HasMaxLength(100);
            b.HasIndex(x => new { x.Key, x.Version }).IsUnique();
            b.Property(x => x.Category).HasMaxLength(50);
            b.Property(x => x.OutputFormat).HasMaxLength(20);
            b.Property(x => x.Temperature).HasPrecision(3, 2);
        });

        builder.Entity<Setting>(b =>
        {
            b.HasKey(x => x.Key);
            b.Property(x => x.Key).HasMaxLength(100);
        });

        builder.Entity<BookProposal>(b =>
        {
            b.Property(x => x.Source).HasDefaultValue(ProposalSource.Planner);
            b.Property(x => x.Title).HasMaxLength(200);
            b.Property(x => x.Theme).HasMaxLength(200);
            b.Property(x => x.SeriesName).HasMaxLength(200);
            b.Property(x => x.AgeRange).HasMaxLength(20);
            b.Property(x => x.Occasion).HasMaxLength(100);
            b.Property(x => x.Evidence).HasMaxLength(300);
            foreach (var text in new[] { nameof(BookProposal.Idea), nameof(BookProposal.Buyer), nameof(BookProposal.Why), nameof(BookProposal.Risk) })
            {
                b.Property<string>(text).HasMaxLength(BookProposal.MaxTextLength);
            }

            b.Property(x => x.DecidedBy).HasMaxLength(256);
            b.HasIndex(x => x.Status);
            b.HasOne<Book>().WithMany().HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<TrendRun>(b =>
        {
            b.Property(x => x.Note).HasMaxLength(TrendRun.MaxNoteLength);
            // The app's own search is paid for once a day, also when a job runs twice.
            b.HasIndex(x => x.Day).IsUnique().HasFilter("NOT \"ByHand\"");
            b.HasIndex(x => x.StartedAt);
            b.HasOne<BookProposal>().WithMany().HasForeignKey(x => x.ProposalId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Alert>(b => { b.HasIndex(x => x.At); b.HasIndex(x => x.Pushed).HasFilter("NOT \"Pushed\""); });
        builder.Entity<PushDevice>(b => { b.HasIndex(x => x.Endpoint).IsUnique(); b.HasIndex(x => x.UserId); b.Property(x => x.Endpoint).HasMaxLength(1000); });
    }
}
