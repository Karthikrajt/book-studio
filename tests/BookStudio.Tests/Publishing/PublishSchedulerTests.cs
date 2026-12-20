using BookStudio.Core.Publishing;

namespace BookStudio.Tests.Publishing;

public sealed class PublishSchedulerTests
{
    private static readonly StoreRule Kdp = new()
    {
        Store = Store.Kdp,
        WeeklyCaps = new() { [BookFormat.Paperback] = 2 },
        WeekStartsOn = DayOfWeek.Sunday,
        WeekResetsAtUtc = TimeSpan.Zero,
    };

    // Wednesday 23 Dec 2026, 10:00 UTC. The KDP week started Sunday 20 Dec 00:00 UTC.
    private static readonly DateTimeOffset Wednesday = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Kdp_week_starts_sunday_midnight_utc()
    {
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero), Kdp.WeekStart(Wednesday));
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero), Kdp.WeekStart(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero)));
        Assert.Equal(new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero), Kdp.WeekStart(new DateTimeOffset(2026, 12, 19, 23, 59, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Sunday_morning_in_india_is_still_the_old_week_until_0530()
    {
        // 5:00 AM Monday in India is Sunday 23:30 UTC: still the week that started the Sunday before.
        var india = new DateTimeOffset(2026, 12, 28, 5, 0, 0, TimeSpan.FromHours(5.5));
        Assert.Equal(new DateTimeOffset(2026, 12, 27, 0, 0, 0, TimeSpan.Zero), Kdp.WeekStart(india));
    }

    [Fact]
    public void Uses_this_week_while_under_the_cap()
    {
        var slot = PublishScheduler.NextSlot(Kdp, BookFormat.Paperback, Wednesday, [Wednesday.AddDays(-1)]);
        Assert.Equal(Wednesday, slot);
    }

    [Fact]
    public void Never_passes_the_cap_moves_to_next_week()
    {
        var slot = PublishScheduler.NextSlot(Kdp, BookFormat.Paperback, Wednesday, [Wednesday.AddDays(-1), Wednesday.AddDays(-2)]);
        Assert.Equal(new DateTimeOffset(2026, 12, 27, 0, 0, 0, TimeSpan.Zero), slot);
    }

    [Fact]
    public void Skips_full_weeks_in_a_row()
    {
        var taken = new[] { Wednesday, Wednesday, Wednesday.AddDays(5), Wednesday.AddDays(6) };
        var slot = PublishScheduler.NextSlot(Kdp, BookFormat.Paperback, Wednesday, taken);
        Assert.Equal(new DateTimeOffset(2027, 1, 3, 0, 0, 0, TimeSpan.Zero), slot);
    }

    [Fact]
    public void Formats_without_a_cap_publish_right_away() =>
        Assert.Equal(Wednesday, PublishScheduler.NextSlot(Kdp, BookFormat.PrintablePdf, Wednesday, Enumerable.Repeat(Wednesday, 50)));

    [Fact]
    public void Each_format_has_its_own_count()
    {
        var all = Enumerable.Range(0, 30).Select(i => Wednesday.AddDays(i)).ToList();
        foreach (var start in all)
        {
            var slot = PublishScheduler.NextSlot(Kdp, BookFormat.Paperback, start, all.Where(a => a < start));
            Assert.True(all.Count(a => a < start && Kdp.WeekStart(a) == Kdp.WeekStart(slot)) < 2);
        }
    }
}
