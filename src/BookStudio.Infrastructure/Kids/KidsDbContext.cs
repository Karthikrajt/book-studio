using BookStudio.Core.Kids;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BookStudio.Infrastructure.Kids;

/// <summary>The tables of the kids' app: the same PostgreSQL database, in their own schema "kids" with their own
/// migrations, like the shop's. Book Studio's and the shop's tables are never changed from here.</summary>
public sealed class KidsDbContext(DbContextOptions<KidsDbContext> options) : DbContext(options)
{
    public const string Schema = "kids";

    public DbSet<KidsSetting> Settings => Set<KidsSetting>();
    public DbSet<KidsAccount> Accounts => Set<KidsAccount>();
    public DbSet<KidsSession> Sessions => Set<KidsSession>();
    public DbSet<KidsTitle> Titles => Set<KidsTitle>();
    public DbSet<Release> Releases => Set<Release>();
    public DbSet<ReleaseFile> ReleaseFiles => Set<ReleaseFile>();
    public DbSet<KidsVoice> Voices => Set<KidsVoice>();
    public DbSet<VoiceClip> VoiceClips => Set<VoiceClip>();
    public DbSet<KidsSound> Sounds => Set<KidsSound>();
    public DbSet<PageExtras> PageExtras => Set<PageExtras>();
    public DbSet<ReadingProgress> ReadingProgress => Set<ReadingProgress>();
    public DbSet<Favourite> Favourites => Set<Favourite>();
    public DbSet<KidsGame> Games => Set<KidsGame>();
    public DbSet<GameResult> GameResults => Set<GameResult>();
    public DbSet<Achievement> Achievements => Set<Achievement>();
    public DbSet<Artwork> Artworks => Set<Artwork>();
    public DbSet<ArtworkVersion> ArtworkVersions => Set<ArtworkVersion>();
    public DbSet<DailyCount> DailyCounts => Set<DailyCount>();

    public static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString, o => o.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schema));

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
        configurationBuilder.Properties<string>().HaveMaxLength(300);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<KidsSetting>(b =>
        {
            b.HasKey(x => x.Key);
            b.Property(x => x.Json).HasMaxLength(-1).HasColumnType("jsonb");
        });
        modelBuilder.Entity<KidsAccount>(b =>
        {
            b.HasKey(x => x.UserId);
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.PreferencesJson).HasMaxLength(-1).HasColumnType("jsonb");
        });
        modelBuilder.Entity<KidsSession>(b =>
        {
            b.Property(x => x.Id).ValueGeneratedNever();
            b.HasIndex(x => x.KeyHash).IsUnique();
            b.HasIndex(x => x.OldKeyHash);
            b.HasIndex(x => x.StatementHash).IsUnique();
            b.HasIndex(x => x.UserId);
            b.HasOne<KidsAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<KidsTitle>(b =>
        {
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Blurb).HasMaxLength(KidsTitle.MaxBlurb);
            b.HasIndex(x => x.BookId).IsUnique();
            b.HasIndex(x => x.OriginalBookId);
        });
        // A database trigger (migration KidsReleases) lets only the state and its names and times change.
        modelBuilder.Entity<Release>(b =>
        {
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Blurb).HasMaxLength(KidsTitle.MaxBlurb);
            b.Property(x => x.ContentJson).HasMaxLength(-1).HasColumnType("jsonb");
            b.HasIndex(x => new { x.TitleId, x.Number }).IsUnique();
            b.HasIndex(x => x.TitleId).IsUnique().HasFilter("\"State\" = 'Published'").HasDatabaseName("IX_Releases_OnePublished");
            b.HasOne<KidsTitle>().WithMany().HasForeignKey(x => x.TitleId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ReleaseFile>(b =>
        {
            b.HasKey(x => new { x.ReleaseId, x.Hash });
            b.Property(x => x.Hash).HasMaxLength(64);
            b.Property(x => x.Type).HasMaxLength(40).HasDefaultValue("image/webp");
            b.HasIndex(x => x.Hash);
            b.HasOne<Release>().WithMany().HasForeignKey(x => x.ReleaseId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<KidsVoice>(b =>
        {
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Name).HasMaxLength(KidsVoice.MaxName);
            b.HasIndex(x => x.TitleId);
            b.HasOne<KidsTitle>().WithMany().HasForeignKey(x => x.TitleId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<VoiceClip>(b =>
        {
            b.HasKey(x => new { x.VoiceId, x.PageNumber });
            b.Property(x => x.WordsHash).HasMaxLength(64);
            b.Property(x => x.Hash).HasMaxLength(64);
            b.Property(x => x.Type).HasMaxLength(40);
            b.HasIndex(x => x.Hash);
            b.HasOne<KidsVoice>().WithMany().HasForeignKey(x => x.VoiceId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<KidsSound>(b =>
        {
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Hash).HasMaxLength(64);
            b.Property(x => x.Type).HasMaxLength(40);
        });
        modelBuilder.Entity<PageExtras>(b =>
        {
            b.HasKey(x => new { x.TitleId, x.PageNumber });
            b.Property(x => x.SpotsJson).HasMaxLength(-1).HasColumnType("jsonb");
            b.HasOne<KidsTitle>().WithMany().HasForeignKey(x => x.TitleId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ReadingProgress>(b =>
        {
            b.HasKey(x => new { x.UserId, x.TitleId });
            b.Property(x => x.UserId).HasMaxLength(450);
            b.HasOne<KidsAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<KidsTitle>().WithMany().HasForeignKey(x => x.TitleId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Favourite>(b =>
        {
            b.HasKey(x => new { x.UserId, x.TitleId });
            b.Property(x => x.UserId).HasMaxLength(450);
            b.HasOne<KidsAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<KidsTitle>().WithMany().HasForeignKey(x => x.TitleId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<KidsGame>(b =>
        {
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Name).HasMaxLength(GameRules.MaxName);
            b.Property(x => x.Language).HasMaxLength(40);
            b.Property(x => x.SetupJson).HasMaxLength(-1).HasColumnType("jsonb");
            b.Property(x => x.PublishedJson).HasMaxLength(-1).HasColumnType("jsonb");
        });
        modelBuilder.Entity<GameResult>(b =>
        {
            b.HasKey(x => new { x.UserId, x.GameId });
            b.Property(x => x.UserId).HasMaxLength(450);
            b.HasOne<KidsAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<KidsGame>().WithMany().HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Achievement>(b =>
        {
            b.HasKey(x => new { x.UserId, x.Key });
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.Key).HasMaxLength(60);
            b.HasOne<KidsAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Artwork>(b =>
        {
            // The phone makes the number, so two accounts may hold the same one: a phone that signed in to both.
            b.HasKey(x => new { x.UserId, x.Id });
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.Name).HasMaxLength(ArtworkRules.MaxName);
            b.HasIndex(x => x.DeletedAt);
            b.HasOne<KidsAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ArtworkVersion>(b =>
        {
            b.HasKey(x => new { x.UserId, x.ArtworkId, x.Number });
            b.Property(x => x.UserId).HasMaxLength(450);
            b.Property(x => x.Hash).HasMaxLength(64);
            b.HasOne<Artwork>().WithMany().HasForeignKey(x => new { x.UserId, x.ArtworkId }).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<DailyCount>(b =>
        {
            b.HasKey(x => new { x.Day, x.Measure, x.TitleId });
            b.Property(x => x.Measure).HasMaxLength(40);
        });
    }
}

public sealed class KidsDesignTimeFactory : IDesignTimeDbContextFactory<KidsDbContext>
{
    public KidsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<KidsDbContext>();
        KidsDbContext.Configure(options, Environment.GetEnvironmentVariable("ConnectionStrings__Default") ?? "Host=localhost;Database=bookstudio;Username=bookstudio");
        return new KidsDbContext(options.Options);
    }
}
