using BookStudio.Core.Prompts;

namespace BookStudio.Tests.Prompts;

/// <summary>Fill-ins: {name} works exactly as before, and {{Name}} is filled too, ignoring capitals.</summary>
public sealed class PromptTemplateTests
{
    private static readonly Dictionary<string, string> Values = new() { ["theme"] = "kites", ["language"] = "English" };

    [Fact]
    public void Single_brace_fill_ins_work_as_before() =>
        Assert.Equal("Draw kites.", new PromptTemplate { Text = "Draw {theme}." }.Render(Values));

    [Fact]
    public void Double_brace_fill_ins_ignore_capitals_and_never_leave_braces_behind()
    {
        var template = new PromptTemplate { Text = "Write in {{Language}} about {{ THEME }} and {theme}." };
        Assert.Equal("Write in English about kites and kites.", template.Render(Values));
    }

    [Fact]
    public void Unknown_fill_ins_and_json_examples_are_left_as_they_are()
    {
        var template = new PromptTemplate { Text = "Use {{Missing}} and {other}. Return JSON: {\"title\": string}." };
        Assert.Equal(template.Text, template.Render(Values));
    }

    [Fact]
    public void The_system_part_is_filled_too_and_is_null_when_empty()
    {
        Assert.Equal("Write in English.", new PromptTemplate { SystemText = "Write in {{language}}." }.RenderSystem(Values));
        Assert.Null(new PromptTemplate { SystemText = "  " }.RenderSystem(Values));
    }

    [Fact]
    public void Placeholders_lists_both_kinds_once() =>
        Assert.Equal(["Language", "theme"], PromptTemplate.Placeholders("{{Language}} {theme} {{language}} {\"x\": 1}"));
}
