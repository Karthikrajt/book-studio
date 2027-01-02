using System.Net;
using BookStudio.Core.Books;
using BookStudio.Core.Stories;
using BookStudio.Web.Components.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BookStudio.Tests.Web;

/// <summary>A page that the children's safety check named says why, right where the owner changes it.</summary>
public class PictureDescriptionTests
{
    private sealed class Here : NavigationManager
    {
        public Here() => Initialize("http://localhost/studio/", "http://localhost/studio/");
    }

    private static async Task<string> ShowAsync(int page, bool picturesChanged = false, string? newWords = null, params int[] unsafePages)
    {
        var version = new BookVersion { Number = 1, Pages = [.. Enumerable.Range(1, 3).Select(n => new Page { Number = n, Subject = $"scene {n}", Text = $"Words {n}." })] };
        var review = new StoryReview
        {
            Safe = false,
            SafetyIssues = ["A child climbs onto the roof alone"],
            UnsafePages = [.. unsafePages],
            PicturesChanged = picturesChanged,
            Words = StoryReview.Fingerprint(version.StoryPages(null).Select(PageText.Of)),
        };
        version.StoryReviewJson = version.StoryReviews.With(review).ToJson();
        version.Pages[0].Text = newWords ?? version.Pages[0].Text;
        var book = new Book { Type = BookType.PictureStory, Title = "A kite" };
        book.Versions.Add(version);

        await using var services = new ServiceCollection().AddLogging().AddSingleton<NavigationManager, Here>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<PictureDescription>(
            ParameterView.FromDictionary(new Dictionary<string, object?> { ["Book"] = book, ["PageNumber"] = page }))).ToHtmlString()));
    }

    [Fact]
    public async Task The_named_page_shows_the_reason()
    {
        var html = await ShowAsync(2, unsafePages: 2);
        Assert.Contains("named this page", html);
        Assert.Contains("A child climbs onto the roof alone", html);
        Assert.Contains("idea#story-review", html);
        Assert.DoesNotContain("changed after that check", html);
        Assert.Contains("pages 2, 3", await ShowAsync(2, unsafePages: [2, 3]));
    }

    [Fact]
    public async Task Other_pages_show_nothing_about_it() =>
        Assert.DoesNotContain("safety check", await ShowAsync(1, unsafePages: 2));

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "Other words.")]
    public async Task After_a_change_it_asks_for_a_new_check(bool picturesChanged, string? newWords) =>
        Assert.Contains("changed after that check", await ShowAsync(2, picturesChanged, newWords, 2));
}
