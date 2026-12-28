namespace BookStudio.Core.Stories;

/// <summary>One old story of the story library, from <c>data/story-library/stories.json</c>. The texts are the app's own
/// summaries and research notes; <see cref="Ready"/> says whether the story may become a book.</summary>
public sealed record ClassicStory
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";

    /// <summary>"Indian", "World" or "True".</summary>
    public string Part { get; init; } = "";

    public string Group { get; init; } = "";
    public string Origin { get; init; } = "";
    public string Source { get; init; } = "";

    /// <summary>Why the story is free to use, or what is still missing ("CHECK: ...").</summary>
    public string Rights { get; init; } = "";

    /// <summary>Free to use in India and the USA, with the source on record.</summary>
    public bool Ready { get; init; }

    /// <summary>"3-5", "6-8", "9-12" or "adults".</summary>
    public string Age { get; init; } = "";

    public string Who { get; init; } = "";

    /// <summary>What happens, in three sentences of our own.</summary>
    public string Story { get; init; } = "";

    public string Lesson { get; init; } = "";

    /// <summary>The kind of book it suits best: "picture story", "comic" or "colouring book".</summary>
    public string Kind { get; init; } = "";

    /// <summary>What to be careful with, or empty.</summary>
    public string Care { get; init; } = "";

    /// <summary>Enough for a whole book of its own. A small story fits a short book or a collection.</summary>
    public bool Big { get; init; }

    /// <summary>Its characters in the character library, the most important first. Only they keep their names in a book.</summary>
    public IReadOnlyList<string> Characters { get; init; } = [];

    /// <summary>How far the facts were looked up.</summary>
    public string Checked { get; init; } = "";

    /// <summary>A true story of real people, for history books only.</summary>
    public bool True => Part == "True";
}
