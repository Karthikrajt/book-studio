using BookStudio.Infrastructure.Prompts;

namespace BookStudio.Tests.Prompts;

/// <summary>The answer checker: the JSON Schema subset the built-in prompts use, with problems in plain words.</summary>
public sealed class JsonAnswerCheckerTests
{
    private const string Schema = """
        {"type":"object","required":["title","pages"],"properties":{
          "title":{"type":"string","minLength":1,"maxLength":20},
          "kind":{"enum":["Colouring","PictureStory"]},
          "count":{"type":["integer","null"]},
          "pages":{"type":"array","minItems":2,"maxItems":3,"items":{"type":["object","string"],"required":["subject"],"properties":{"subject":{"type":"string","minLength":1}}}}}}
        """;

    [Fact]
    public void A_good_answer_has_no_problems() =>
        Assert.Empty(JsonAnswerChecker.Check(Schema, """{"title":"Kites","kind":"Colouring","count":null,"pages":[{"subject":"a kite"},"a bird"],"extra":1}"""));

    [Theory]
    [InlineData("""{"pages":[{"subject":"a"},{"subject":"b"}]}""", "title is missing")]
    [InlineData("""{"title":"Kites","pages":"oops"}""", "pages must be a list")]
    [InlineData("""{"title":"Kites","pages":[{"subject":"a"}]}""", "pages needs at least 2 item(s), not 1")]
    [InlineData("""{"title":"Kites","pages":["a","b","c","d"]}""", "pages can have at most 3 item(s), not 4")]
    [InlineData("""{"title":"Kites","pages":[{"subject":"a"},{"name":"b"}]}""", "pages item 2.subject is missing")]
    [InlineData("""{"title":"Kites","pages":[{"subject":"a"},{"subject":" "}]}""", "pages item 2.subject is empty")]
    [InlineData("""{"title":"A title much too long to fit","pages":["a","b"]}""", "title is longer than 20 characters")]
    [InlineData("""{"title":"Kites","count":2.5,"pages":["a","b"]}""", "count must be a whole number or empty")]
    [InlineData("""{"title":"Kites","kind":"Comic","pages":["a","b"]}""", "kind must be one of \"Colouring\", \"PictureStory\"")]
    [InlineData("""[1,2]""", "the answer must be an object")]
    [InlineData("""not json""", "the answer is not JSON")]
    public void Problems_are_named_in_plain_words(string answer, string problem) =>
        Assert.Contains(problem, JsonAnswerChecker.Check(Schema, answer));

    [Fact]
    public void A_schema_that_is_not_json_is_reported()
    {
        Assert.NotNull(JsonAnswerChecker.SchemaProblem("{not json"));
        Assert.NotNull(JsonAnswerChecker.SchemaProblem("[1]"));
        Assert.Null(JsonAnswerChecker.SchemaProblem("""{"type":"object"}"""));
    }
}
