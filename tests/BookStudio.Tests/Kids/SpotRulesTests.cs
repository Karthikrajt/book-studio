using BookStudio.Core.Kids;

namespace BookStudio.Tests.Kids;

public sealed class SpotRulesTests
{
    private static readonly KidsSpot Good = new(.5, .5, .1, SpotKind.Speak, "Bear", "Hello!");

    [Fact]
    public void Good_spots_pass() => Assert.Null(SpotRules.WhyNot([Good, Good with { Kind = SpotKind.Go, Page = 2, Say = null }, Good with { Kind = SpotKind.Find, Say = null, X = 1, Y = 0 }], 1, 3));

    public static TheoryData<KidsSpot> Wrong => [Good with { Label = " " }, Good with { X = 1.1 }, Good with { Y = double.NaN }, Good with { R = .01 }, Good with { R = .5 }, Good with { Say = "" },
        Good with { Say = new string('a', 161) }, Good with { Kind = SpotKind.Go }, Good with { Kind = SpotKind.Go, Page = 1 }, Good with { Kind = SpotKind.Go, Page = 4 }];

    [Theory]
    [MemberData(nameof(Wrong))]
    public void A_wrong_spot_is_refused_with_a_sentence(KidsSpot spot) => Assert.NotNull(SpotRules.WhyNot([spot], 1, 3));

    [Fact]
    public void Twenty_spots_are_enough() => Assert.NotNull(SpotRules.WhyNot([.. Enumerable.Repeat(Good, 21)], 1, 3));

    private static readonly DateTimeOffset Noon = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Reading_on_two_phones_ends_the_same_in_every_order()
    {
        (int, int, DateTimeOffset?, DateTimeOffset)[] lines = [(7, 9, null, Noon), (2, 12, Noon.AddHours(-3), Noon.AddHours(-3)), (3, 3, Noon.AddHours(-1), Noon.AddHours(-1))];
        foreach (var order in new[] { new[] { 0, 1, 2 }, [2, 1, 0], [1, 0, 2, 1, 0] })
        {
            var progress = new ReadingProgress();
            foreach (var i in order) progress.Merge(lines[i].Item1, lines[i].Item2, lines[i].Item3, lines[i].Item4);
            Assert.Equal((7, 12, (DateTimeOffset?)Noon.AddHours(-3), Noon), (progress.LastPage, progress.FurthestPage, progress.FinishedAt, progress.ChangedAt));
        }
    }

    [Fact]
    public void The_later_heart_counts()
    {
        var heart = new Favourite();
        heart.Merge(true, Noon);
        heart.Merge(false, Noon.AddMinutes(1));
        heart.Merge(true, Noon);
        Assert.False(heart.On);
    }
}
