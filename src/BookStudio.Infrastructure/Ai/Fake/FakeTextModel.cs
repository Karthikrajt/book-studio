using System.Text.Json;
using BookStudio.Core.Ai;

namespace BookStudio.Infrastructure.Ai.Fake;

/// <summary>A stand-in text model: no key, no network, no cost. It answers each known prompt with
/// believable JSON built from the prompt's values, so the whole app can run before real AI is set up.</summary>
public sealed class FakeTextModel(decimal costUsd = 0m) : ITextModel
{
    public string Provider => "fake";
    public string Model => "fake-text";

    public decimal EstimateCostUsd(TextRequest request) => costUsd;

    public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
    {
        var v = request.Variables;
        object answer = request.PromptKey switch
        {
            "ideas.suggest" => SuggestIdeas(),
            "income.plan" => IncomePlan(int.TryParse(Get(v, "count", "2"), out var wanted) ? wanted : 2, Get(v, "titles", "")),
            "colouring.page-list" => PageList(Get(v, "theme", "Animals"), int.TryParse(Get(v, "count", "30"), out var n) ? n : 30, Get(v, "ageRange", "4-8"), Get(v, "heroes", "")),
            "trend.find" => Topics(Get(v, "topics", "")),
            "activity.page-list" => ActivityPlan(Get(v, "theme", "Rainy day"), Get(v, "Pages", "1: Maze")),
            "learning.page-list" => LearningWords(Get(v, "theme", "Farm")),
            "listing.write" => Listing(Get(v, "title", "Colouring Book"), Get(v, "theme", "animals"), Get(v, "ageRange", "4-8"), Get(v, "pageCount", "30")),
            "story.plan" => Outline(Get(v, "idea", "a happy day"), int.TryParse(Get(v, "count", "16"), out var planned) ? planned : 16),
            "story.write" => Story(Get(v, "theme", "a happy day"), int.TryParse(Get(v, "count", "16"), out var pages) ? pages : 16, Get(v, "heroes", "none")),
            "comic.script" => Comic(Get(v, "theme", "a happy day"), int.TryParse(Get(v, "count", "16"), out var comicPages) ? comicPages : 16, Get(v, "speakers", ""), int.TryParse(Get(v, "maxPanels", "4"), out var maxPanels) ? maxPanels : 4),
            "collection.plan" => CollectionPlan(Get(v, "theme", "happy days"), Get(v, "concepts", "")),
            "collection.write-story" => CollectionStory(Get(v, "concept", "a happy day"), Get(v, "heroes", "none"), int.TryParse(Get(v, "pictures", "2"), out var parts) ? parts : 2, int.TryParse(Get(v, "minWords", "200"), out var min) ? min : 200),
            "collection.story-check" => new { passed = true, notes = "Fits the kind" },
            "history.facts" => HistoryFacts(Get(v, "concept", "a true story")),
            "history.fact-check" => new { passed = true, problems = Array.Empty<object>() },
            "story.translate" => Translate(Get(v, "language", "Tamil"), Get(v, "source", "{}")),
            "book.printable-words" => PrintableWords(Get(v, "theme", "animals"), Get(v, "pages", "none")),
            "book.visual-bible" => VisualBible(Get(v, "theme", "animals"), Get(v, "heroes", "none")),
            "check.text-safety" => new { safe = true, issues = Array.Empty<string>(), pages = Array.Empty<int>(), spelling = Array.Empty<string>() },
            "story.improve" => ImprovedPages(Get(v, "story", ""), Get(v, "changes", "")),
            "story.page-check" => new { matchesPicture = true, pictureProblem = "", fitsAround = true, fitProblem = "" },
            "story.review" => new { scores = BookStudio.Core.Stories.ReviewScoring.Parts.Select(p => new { part = p, score = 80, reason = "A stand-in score: the real AI explains it here.", issue = "", suggestion = "", pages = Array.Empty<int>() }) },
            _ => new { text = "This is placeholder text from the fake AI model." },
        };

        var json = JsonSerializer.Serialize(answer, JsonOptions);
        var usage = new AiUsage(request.Prompt.Length / 4, json.Length / 4, 0, costUsd);
        return Task.FromResult(new TextResult(json, Model, usage) { Sources = !request.WebSearch ? [] : request.PromptKey == "trend.find" ? TopicPages : [HistoryPage] });
    }

    /// <summary>The welcome page and certificate of a finished book, and a name for every page listed as "1: …; 2: …".</summary>
    private static object PrintableWords(string theme, string pages) => new
    {
        extras = new { hello = $"Get ready for {theme}!", award = $"Junior {theme} explorer", cheer = "Wonderful work!", promise = new[] { "I will be kind." } },
        pages = System.Text.RegularExpressions.Regex.Matches(pages, @"(?:^|; )(\d+): ")
            .Select(m => int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).Select(n => new { number = n, name = $"Happy page {n}" }),
    };

    /// <summary>The asked-for pages with the same lines, slightly changed, so the improvement step can run.</summary>
    private static object ImprovedPages(string story, string changes)
    {
        static int? PageOf(string line) => System.Text.RegularExpressions.Regex.Match(line, @"^Page (\d+):") is { Success: true } m ? int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : null;
        var asked = changes.Split('\n').Select(PageOf).OfType<int>().ToHashSet();
        var pages = new SortedDictionary<int, List<string>>();
        var page = 0;
        foreach (var line in story.Split('\n'))
        {
            if (PageOf(line) is { } number)
            {
                page = number;
            }
            else if (asked.Contains(page) && System.Text.RegularExpressions.Regex.Match(line, @"^  \d+\. (?:\(panel [^)]*\) )?(.+)$") is { Success: true } m)
            {
                (pages.TryGetValue(page, out var lines) ? lines : pages[page] = []).Add($"{m.Groups[1].Value} (better)");
            }
        }

        return new { pages = pages.Select(p => new { number = p.Key, lines = p.Value }) };
    }

    /// <summary>A stand-in comic script: pages of three or four panels, each with a scene, bubbles for the two
    /// speakers (the heroes' names, or the comic's own characters) and now and then a narration box or sound word.</summary>
    private static object Comic(string theme, int count, string speakers, int maxPanels)
    {
        var names = speakers.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var (a, b) = names.Length >= 2 ? (names[0], names[1]) : ("Mira", "Goldie");
        string[] layouts = maxPanels switch
        {
            <= 1 => ["splash"],
            2 => ["two-rows", "splash"],
            3 => ["three-rows", "big-top", "big-bottom"],
            _ => ["three-rows", "big-top", "four", "big-bottom"],
        };
        return new
        {
            title = $"The {theme} Adventure",
            subtitle = "A Comic Story",
            blurb = $"{a} and {b} have a big day full of {theme.ToLowerInvariant()} fun. A warm, funny comic about kindness and teamwork, made for children who love to read on their own.",
            helps = new[] { "Read short sentences alone", "Follow a story in pictures", "Talk about kindness", "Enjoy reading together" },
            talk = new[] { "What was the funniest part?", $"How did {a} help?", "What would you do next?" },
            cast = names.Length >= 2 ? "" : "Mira, a girl of seven with two black plaits, a green kurta and red sandals. Goldie, a plump white goose with an orange beak and a blue ribbon.",
            pages = Enumerable.Range(1, count).Select(i =>
            {
                var layout = layouts[(i - 1) % layouts.Length];
                var panels = layout switch { "four" => 4, "two-rows" => 2, "splash" => 1, _ => 3 };
                return new
                {
                    layout,
                    panels = Enumerable.Range(1, panels).Select(k => new
                    {
                        scene = $"{a} and {b} share a happy {theme.ToLowerInvariant()} moment, part {i}.{k}, smiling in a bright place.",
                        narration = k == 1 ? $"Page {i} of our {theme.ToLowerInvariant()} day." : null,
                        bubbles = new object[]
                        {
                            new { speaker = a, words = k % 2 == 0 ? "Look what I found!" : $"Come on, {b}, let's go!", kind = "Talk", side = "left" },
                            new { speaker = b, words = k == 3 ? "Hooray!" : "Wait for me!", kind = k == 3 ? "Shout" : "Talk", side = "right" },
                        },
                        sound = k == 2 && i % 2 == 0 ? "WHOOSH!" : null,
                    }).ToList(),
                };
            }).ToList(),
        };
    }

    /// <summary>A stand-in translation: every text marked with the language, so the edition's pages are easy to tell
    /// apart from the original's.</summary>
    private static object Translate(string language, string source)
    {
        using var doc = JsonDocument.Parse(source);
        var root = doc.RootElement;
        string? One(string key) => root.TryGetProperty(key, out var e) && e.ValueKind == JsonValueKind.String && e.GetString() is { Length: > 0 } t ? $"[{language}] {t}" : null;
        string[] Many(string key) => root.TryGetProperty(key, out var e) && e.ValueKind == JsonValueKind.Array
            ? [.. e.EnumerateArray().Select(x => $"[{language}] {x.GetString()}")]
            : [];
        return new { title = One("title"), subtitle = One("subtitle"), blurb = One("blurb"), helps = Many("helps"), talk = Many("talk"), texts = Many("texts") };
    }

    /// <summary>A stand-in learning book: the app's own words, with one that breaks a rule for the app to replace.</summary>
    private static object LearningWords(string theme) => new
    {
        title = $"My First {theme} Letters and Numbers",
        subtitle = "Trace, count and write",
        blurb = "Trace every letter from A to Z, write the numbers and read your first words. Each page has a big shape to follow and a small picture to colour.",
        helps = new[] { "Practise pencil control", "Learn letters and numbers", "Read first words", "Count small things" },
        words = BookStudio.Core.Activities.LearningRules.OwnWords.Select((w, i) => i == 1 ? "hen house" : w).ToArray(),
    };

    /// <summary>A stand-in activity plan: one page for each line the app sent, with a title, an instruction and,
    /// where the activity needs them, words.</summary>
    private static object ActivityPlan(string theme, string pages)
    {
        string[] words = ["kite", "sun", "rain", "boat", "frog", "duck", "leaf", "cloud"];
        string[] things = ["umbrella", "boot", "snail", "bird", "star", "flower", "kite", "duck", "leaf", "cloud", "boat", "frog"];
        var lines = pages.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new
        {
            title = $"{theme} Puzzle Fun",
            subtitle = "Mazes, matching and more",
            hero = "",
            blurb = $"A happy {theme.ToLowerInvariant()} activity book with mazes, matching and spot the difference. Answers at the back.",
            helps = new[] { "Build focus and patience", "Practise counting", "Learn new words", "Develop pencil control" },
            stickers = things,
            words,
            pages = lines.Select((line, i) =>
            {
                var activity = line.Contains(':') ? line[(line.IndexOf(':') + 1)..].Trim() : line;
                var needsWords = activity.StartsWith("Word search", StringComparison.Ordinal) || activity.StartsWith("Find the hidden", StringComparison.Ordinal) || activity.StartsWith("Trace", StringComparison.Ordinal);
                return new
                {
                    subject = activity.StartsWith("Draw the other half", StringComparison.Ordinal) ? "a butterfly, the same on both sides" : $"a {theme.ToLowerInvariant()} scene {i + 1}",
                    name = $"Puzzle {i + 1}",
                    instruction = $"Do the {activity.ToLowerInvariant()}.",
                    words = needsWords ? words.Take(6).ToArray() : Array.Empty<string>(),
                    withHeroes = i % 4 == 0,
                };
            }).ToArray(),
        };
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string Get(IReadOnlyDictionary<string, string> values, string key, string fallback) =>
        values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;

    private static object SuggestIdeas() => new
    {
        ideas = new object[]
        {
            new { title = "Farm Friends Colouring Book", type = "Colouring", theme = "farm animals", ageRange = "3-6", pageCount = 30, series = "Little Colouring Friends", why = "Simple, popular subject for young children; easy shapes." },
            new { title = "Festival Lights Colouring Book", type = "Colouring", theme = "Indian festivals: lamps, rangoli, kites", ageRange = "4-8", pageCount = 30, series = "Festival Colouring", why = "Seasonal interest and few competing books." },
            new { title = "Under the Sea Colouring Book", type = "Colouring", theme = "sea animals and coral", ageRange = "4-8", pageCount = 40, series = "Little Colouring Friends", why = "Evergreen theme that sells all year." },
            new { title = "Mandala Garden", type = "Colouring", theme = "flower mandalas and patterns", ageRange = "Adults", pageCount = 50, series = "Calm Colouring", why = "Adult colouring buyers often buy several books." },
            new { title = "Things That Go", type = "Colouring", theme = "trucks, trains, boats and planes", ageRange = "3-6", pageCount = 30, series = "Little Colouring Friends", why = "Vehicles are a top search for toddlers." },
        },
    };

    /// <summary>The first suggestions whose titles aren't known yet.</summary>
    private static object IncomePlan(int count, string titles)
    {
        var all = new[]
        {
            new { title = "My First Colouring Book: Everyday Things", type = "Colouring", idea = "Big, simple pictures of things a toddler sees every day", theme = "everyday things and animals", ageRange = "2-4", pageCount = 50, series = "My First Colouring", buyer = "Parents of toddlers who want a first colouring book.", occasion = "", why = "It sells all year and has a clear age. Very simple pictures suit first crayons.", risk = "Many similar books, so the cover must stand out." },
            new { title = "Ocean Friends Colouring Book", type = "Colouring", idea = "Friendly sea animals with Dishu and Ruva", theme = "ocean animals", ageRange = "4-8", pageCount = 30, series = "Dhi-Ruv's Friends", buyer = "Families buying a small gift.", occasion = "", why = "Sea animals are liked by many children and never go out of season.", risk = "A common subject with many competing books." },
            new { title = "Rainy Day Puzzle Fun", type = "Activity", idea = "Mazes, dot-to-dot and matching games for a day indoors", theme = "rainy day at home", ageRange = "5-7", pageCount = 30, series = "", buyer = "Parents looking for quiet indoor play.", occasion = "", why = "A clear reason to buy, and it works for travel too.", risk = "Puzzles must be checked carefully before release." },
        };
        return new { books = all.Where(b => !titles.Contains(b.title, StringComparison.OrdinalIgnoreCase)).DefaultIfEmpty(all[0] with { title = $"Everyday Things {titles.Length}" }).Take(count) };
    }

    private static readonly string[] TopicPages = ["https://example.org/stand-in-topic", "https://example.com/stand-in-topic"];

    /// <summary>Stand-in topics: the first one not used yet.</summary>
    private static object Topics(string used)
    {
        var all = new[]
        {
            (Topic: "moon and stars", Title: "Night Sky Fun", Type: "Activity", Idea: "Puzzles about the moon, the stars and the planets"),
            (Topic: "garden butterflies", Title: "Butterfly Garden Colouring Book", Type: "Colouring", Idea: "Friendly butterflies and the flowers they visit"),
            (Topic: "little trains", Title: "The Little Hill Train", Type: "PictureStory", Idea: "A small train carries fruit up a green hill"),
        };
        return new
        {
            topics = all.Where(t => !used.Contains(t.Topic, StringComparison.OrdinalIgnoreCase)).Take(1).Select(t => new
            {
                topic = t.Topic, rising = "A stand-in topic: the real AI explains here what is rising.", until = "", search = $"{t.Topic} kids book",
                title = t.Title, type = t.Type, idea = t.Idea, theme = t.Topic, ageRange = "4-8", buyer = "Parents looking for a small gift.",
                why = "Stand-in text: the real AI says why it could sell now.", risk = "Many similar books.",
                pages = TopicPages.Select((url, i) => new { title = $"Stand-in page {i + 1}", url, date = i == 0 ? "20 December 2026" : "" }),
            }),
        };
    }

    private static readonly string[] Places =
        ["in a meadow", "by a pond", "under a tree", "on a hill", "in the garden", "near a fence", "with flowers", "under the sun", "on a path", "by the river"];

    private static readonly string[] Adjectives =
        ["happy", "little", "sleepy", "playful", "friendly", "curious", "smiling", "tiny", "big", "jolly"];

    private static object PageList(string theme, int count, string ageRange, string heroes)
    {
        // The anime-style team: every page but each sixth stars one of its members.
        var team = BookStudio.Core.Books.KiteSquad.Starters.Select(s => s.Name).Where(n => heroes.Contains($"{n}:", StringComparison.Ordinal)).ToArray();
        var nouns = theme.Split([',', ':', ';', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(part => part.Split(" and ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(p => p.Length > 0)
            .DefaultIfEmpty("animal")
            .ToArray();
        var pages = Enumerable.Range(0, Math.Clamp(count, 1, 80))
            .Select(i => new
            {
                subject = (team.Length > 0 && i % 6 != 5 ? $"{team[i % team.Length]} with " : "") + $"a {Adjectives[i % Adjectives.Length]} {nouns[i % nouns.Length]} {Places[(i / Adjectives.Length + i) % Places.Length]}",
                name = Capitalise($"{Adjectives[i % Adjectives.Length]} {nouns[i % nouns.Length]}"),
                fact = $"Stand-in fact: the real AI writes one true, simple fact about the {nouns[i % nouns.Length]} of page {i + 1} here.",
            })
            .ToArray();
        var title = $"{char.ToUpperInvariant(theme[0])}{theme[1..]} Colouring Book";
        // As asked in the plan of a book for adults: no main character, and grown-up words.
        var adults = BookStudio.Core.Books.GrownUps.Are(ageRange);
        var hero = adults ? "" : $"Stand-in hero: a cheerful little {nouns[0]} with round eyes and a big smile";
        var blurb = $"Stand-in blurb: {pages.Length} friendly pictures about {theme} to colour, made for ages {ageRange}. The real AI writes two or three warm sentences here.";
        string[] helps = [$"Explore {theme}", "Learn new words", "Develop creativity through colouring", "Build focus and patience"];
        return new { title, subtitle = adults ? $"{pages.Length} detailed pictures for adults" : $"{pages.Length} simple pictures for ages {ageRange}", hero, blurb, helps, pages };
    }

    /// <summary>A stand-in picture story: short pages that name the brand heroes when they are set, so the story
    /// checks pass.</summary>
    private static object Outline(string idea, int count) => new
    {
        goal = $"Stand-in goal: {idea}",
        setting = "A sunny village",
        challenge = "A small thing goes missing",
        turningPoint = "The friends look together",
        ending = "They find it and laugh",
        refrain = "",
        cast = new[] { new { name = "Mittu", look = "a small friendly parrot", face = "round black eyes, red beak", clothes = "a tiny blue scarf", size = "as big as a child's hand", always = "green feathers and the blue scarf" } },
        pages = Enumerable.Range(1, Math.Clamp(count, 1, 40)).Select(i => new
        {
            purpose = $"Stand-in purpose {i}",
            characters = new[] { "The friends" },
            place = Places[i % Places.Length],
            action = $"They try something new ({i})",
            mood = "happy",
            time = "early morning",
            shot = i % 3 == 0 ? "close" : "wide",
            link = "They walk on",
        }).ToArray(),
    };

    private static object Story(string theme, int count, string heroes)
    {
        var names = BookStudio.Core.Books.StoryRules.HeroNames(heroes);
        var who = names.Count == 0 ? "The two friends" : string.Join(" and ", names);
        var pages = Enumerable.Range(1, Math.Clamp(count, 1, 40))
            .Select(i => new
            {
                text = $"{who} have a happy day. This is page {i}.",
                scene = $"{who} smiling {Places[i % Places.Length]}, a stand-in scene about {theme}.",
                textPlacement = i % 2 == 0 ? "Top" : "Bottom",
            })
            .ToArray();
        return new
        {
            title = $"{Capitalise(theme)} Day",
            subtitle = "A picture story",
            blurb = $"Stand-in blurb: a warm picture story about {theme}. The real AI writes two or three sentences here.",
            helps = new[] { $"Explore {theme}", "Learn new words", "Share and be kind", "Love reading together" },
            talk = new[] { "What was your favourite part?", "How did the friends help each other?", "What would you do next?" },
            pages,
        };
    }

    /// <summary>A stand-in collection plan: the owner's concepts as typed, stand-in ones for the empty lines.</summary>
    private const string HistoryPage = "https://example.org/stand-in-history";

    /// <summary>Stand-in facts with a stand-in page, so ticking them can be tried.</summary>
    private static object HistoryFacts(string concept) => new
    {
        people = new[] { new { name = "Stand-in Person", died = 1900, source = HistoryPage } },
        facts = Enumerable.Range(1, 8).Select(i => new { text = $"Stand-in fact {i} about: {(concept.Length > 200 ? concept[..200] : concept)}", source = HistoryPage }).ToArray(),
    };

    private static object CollectionPlan(string theme, string concepts)
    {
        var lines = concepts.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(l => System.Text.RegularExpressions.Regex.Replace(l, @"^\d+\.\s*", ""))
            .Select((l, i) => l == "EMPTY" ? $"Stand-in concept {i + 1}: a small happy moment about {theme}" : l)
            .ToArray();
        return new
        {
            title = $"{Capitalise(theme)} Stories",
            subtitle = "A story collection",
            blurb = $"Stand-in blurb: warm short stories about {theme}. The real AI writes two or three sentences here.",
            helps = new[] { $"Explore {theme}", "Learn new words", "Share and be kind", "Love reading together" },
            concepts = lines,
        };
    }

    /// <summary>A stand-in story: long enough for the length check, naming the brand heroes when they are set.</summary>
    private static object CollectionStory(string concept, string heroes, int parts, int minWords)
    {
        var names = BookStudio.Core.Books.StoryRules.HeroNames(heroes);
        var who = names.Count == 0 ? "The two friends" : string.Join(" and ", names);
        var sentence = $"{who} smile and help each other on a calm and happy day.";
        var perPart = Math.Max(1, minWords / Math.Max(1, parts) / 11 + 2);
        return new
        {
            title = Capitalise(concept.Length > 40 ? concept[..40].Trim() : concept),
            parts = Enumerable.Range(1, Math.Clamp(parts, 1, 3)).Select(i => new
            {
                paragraphs = Enumerable.Range(0, perPart).Select(_ => sentence).Prepend($"Part {i}: {concept}.").ToArray(),
                scene = $"{who} smiling {Places[i % Places.Length]}, a stand-in scene about {concept}.",
            }).ToArray(),
        };
    }

    private static object VisualBible(string theme, string heroes) => new
    {
        style = $"Stand-in style: cute rounded cartoon about {theme}, chunky simple shapes, big friendly eyes.",
        shapes = "Heads a little big for the body, round hands, smooth surfaces.",
        world = "The same red-roofed house with a round window.",
        composition = "Seen at a child's eye level, closer in quiet moments.",
        colourUse = "Sky blue leads, with yellow accents near the main character.",
        lineRules = "Thick even black outlines, every shape closed, little detail, lots of white space.",
        backgrounds = "Simple backgrounds with two or three big shapes, such as a hill, a tree or the sun.",
        palette = new[]
        {
            new { name = "Sunshine yellow", hex = "#FFC845" },
            new { name = "Sky blue", hex = "#6EC6F0" },
            new { name = "Leaf green", hex = "#7BC96F" },
            new { name = "Berry pink", hex = "#F27BA5" },
        },
        lighting = "Soft, warm morning light.",
        characters = heroes == "none" ? [] : new[] { new { name = "Hero", look = heroes } },
        rules = new[] { "Faces are always smiling", "The main subject fills most of the page", "One scene per page" },
        avoid = new[] { "Text or letters", "Known characters, brands or logos", "Anything scary" },
    };

    private static string Capitalise(string text) =>
        string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => char.ToUpperInvariant(w[0]) + w[1..]));

    private static object Listing(string title, string theme, string ageRange, string pageCount) => new
    {
        description =
            $"{title} is a colouring book of {pageCount} single-sided pictures about {theme}, made for children aged {ageRange}. " +
            "Every picture has thick, clear outlines and big spaces that are easy to colour with crayons, pencils or markers. " +
            "Each drawing is printed on its own page with a blank back, so markers don't spoil the next picture.\n\n" +
            "Inside you'll find:\n- " + pageCount + " original drawings\n- Large 8.5 x 11 inch pages\n- Simple shapes for small hands\n\n" +
            "A calm, screen-free activity for home, travel or a rainy day, and a lovely gift.",
        keywords = new[] { $"{theme} colouring book", $"colouring book ages {ageRange}", "toddler colouring book", "kids activity book", "simple colouring pages", "colouring gift for kids", "big easy pictures" },
        categories = new[] { "Children's Books > Activities, Crafts & Games > Coloring Books", "Children's Books > Animals" },
        etsyTags = new[] { "colouring pages", "kids colouring", "printable pdf", "coloring book", "toddler activity", "instant download", "kids printable", "colouring sheets", "rainy day", "homeschool", "gift for kids", theme.Length > 20 ? theme[..20] : theme, "line art" },
    };
}
