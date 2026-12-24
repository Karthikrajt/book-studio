using BookStudio.Core.Books;

namespace BookStudio.Tests.Books;

/// <summary>What an automatic redraw is told (Phase 25, step 7).</summary>
public sealed class PictureCorrectionTests
{
    private const string Fixes = "character: Copy the approved picture.\ntext: No letters.\nsafety: Make it gentle.\nedges: Paint to the edges.";

    private static PictureCorrection For(string detail, params string[] kinds) =>
        PictureCorrection.For([(new PageCheck { Name = PageCheck.Vision, Detail = detail }, kinds)], Fixes, "Keep the chart.");

    [Fact]
    public void It_names_the_fault_and_only_the_corrections_that_belong_to_it()
    {
        var fix = For("Ruva's shirt is blue.", PictureIssues.Character);
        Assert.Equal("This was wrong: Ruva's shirt is blue. Copy the approved picture. Keep the chart.", fix.Note);
        Assert.Equal("Ruva's shirt is blue.", fix.Reason);
    }

    [Theory]
    [InlineData(true, PictureIssues.Character, PictureIssues.Text)]
    [InlineData(false, PictureIssues.Character, PictureIssues.Scene)]
    [InlineData(false, PictureIssues.Safety)]
    [InlineData(false, PictureCorrection.Edges)]
    [InlineData(false)]
    public void Only_small_faults_keep_the_rest_of_the_picture(bool keep, params string[] kinds) =>
        Assert.Equal(keep, For("x", kinds).KeepTheRest);

    [Fact]
    public void An_unsafe_thing_is_not_named_to_the_drawing_model()
    {
        var fix = For("There is a sword.", PictureIssues.Safety);
        Assert.DoesNotContain("sword", fix.Note);
        Assert.Contains("Make it gentle.", fix.Note);
        Assert.Contains("sword", fix.Reason);
    }
}
