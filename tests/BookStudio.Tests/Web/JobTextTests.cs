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
}
