using BookStudio.Core.Books;

namespace BookStudio.Tests.Books;

/// <summary>Phase 11: the plain-words comparison of two versions.</summary>
public sealed class VersionDiffTests
{
    [Fact]
    public void Changed_drawings_words_locks_and_cover_are_named()
    {
        var older = new BookVersion { Number = 1, CoverColour = "#111111", Pages = [new() { Number = 1, Subject = "cow", ImageAssetId = Guid.NewGuid() }, new() { Number = 2, Subject = "hen" }] };
        var newer = older.CopyAsNext("edit");
        newer.Pages[0].ImageAssetId = Guid.NewGuid();
        newer.Pages[1].Name = "Henny";
        newer.Pages[1].Locked = true;
        newer.CoverColour = "#222222";

        var changes = VersionDiff.Between(older, newer);

        Assert.Contains("New drawing on page(s) 1", changes);
        Assert.Contains("Words changed on page(s) 2", changes);
        Assert.Contains("Locked page(s) 2", changes);
        Assert.Contains("Cover changed", changes);
    }

    [Fact]
    public void An_unchanged_copy_says_so()
    {
        var older = new BookVersion { Number = 1, Pages = [new() { Number = 1, Subject = "cow" }] };
        Assert.Equal(["Same pages and cover"], VersionDiff.Between(older, older.CopyAsNext("again")));
    }
}
