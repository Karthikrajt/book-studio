using System.Text.RegularExpressions;
using BookStudio.Core.Publishing;
using BookStudio.Web.Components.Shared;

namespace BookStudio.Tests.Web;

public class JobTextTests
{
    private static PublishJob Job(PublishJobStatus status, Store store = Store.Kdp, bool auto = false, bool held = false) =>
        new() { Status = status, AutoRelease = auto, HeldAt = held ? DateTimeOffset.UnixEpoch : null, Listing = new Listing { Store = store } };

    [Fact]
    public void No_status_is_shown_as_a_program_word() =>
        Assert.All(Enum.GetValues<PublishJobStatus>(), s => Assert.DoesNotMatch(new Regex("[a-z][A-Z]"), Ui.JobText(Job(s, Store.Etsy))));

    [Fact]
    public void A_sale_says_who_has_to_act()
    {
        Assert.Equal("Ready for you to paste into KDP", Ui.JobText(Job(PublishJobStatus.InProgress)));
        Assert.Equal("Being sent to the store", Ui.JobText(Job(PublishJobStatus.InProgress, Store.Etsy)));
        Assert.Equal("Goes live by itself", Ui.JobText(Job(PublishJobStatus.Scheduled, Store.Etsy, auto: true)));
        Assert.Equal("On hold", Ui.JobText(Job(PublishJobStatus.Scheduled, Store.Etsy, auto: true, held: true)));
        Assert.Equal("Taken off sale", Ui.JobText(Job(PublishJobStatus.Live, Store.Etsy, auto: true, held: true)));
    }

    [Fact]
    public void A_sale_waits_for_the_owner_only_when_they_can_do_something()
    {
        Assert.True(Ui.NeedsOwner(Job(PublishJobStatus.InProgress)));
        Assert.True(Ui.NeedsOwner(Job(PublishJobStatus.Failed, Store.Etsy)));
        Assert.False(Ui.NeedsOwner(Job(PublishJobStatus.InProgress, Store.Etsy)));
        Assert.False(Ui.NeedsOwner(Job(PublishJobStatus.Scheduled)));
        Assert.False(Ui.NeedsOwner(Job(PublishJobStatus.Live)));
    }

    [Fact]
    public void The_colour_goes_with_the_words()
    {
        Assert.Equal("chip-live", Ui.JobChip(Job(PublishJobStatus.Live)));
        Assert.Equal("chip-idle", Ui.JobChip(Job(PublishJobStatus.Live, Store.Etsy, held: true)));
        Assert.Equal("chip-review", Ui.JobChip(Job(PublishJobStatus.InProgress)));
        Assert.Equal("chip-making", Ui.JobChip(Job(PublishJobStatus.InProgress, Store.Etsy)));
        Assert.Equal("chip-rejected", Ui.JobChip(Job(PublishJobStatus.Failed)));
    }

    [Theory]
    [InlineData(5124, "₹5,124")]
    [InlineData(-59.8, "−₹59.80")]
    [InlineData(-1200, "−₹1,200")]
    public void A_loss_has_the_minus_in_front(double amount, string text) => Assert.Equal(text, Ui.Balance((decimal)amount));
}
