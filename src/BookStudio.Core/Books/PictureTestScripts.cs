using BookStudio.Core.Comics;
using BookStudio.Core.Stories;

namespace BookStudio.Core.Books;

/// <summary>One page of a picture test script. A comic page has <paramref name="Comic"/>; the others have one scene.</summary>
/// <param name="Plan">What the story plan (Phase 23) says about the page: who is in it, where, what happens and the mood.</param>
public sealed record PictureTestPage(string Scene, string Text = "", string Placement = StoryRules.Top, OutlinePage? Plan = null, ComicPageSpec? Comic = null);

/// <summary>One short book of the picture test (Phase 25).</summary>
/// <param name="Cast">The book's own characters: beside the brand's heroes, or alone when <paramref name="OwnCast"/>.</param>
public sealed record PictureTestScript(
    string Key, string Label, BookType Type, string Theme, string Setting,
    VisualBible Look, IReadOnlyList<BibleCharacter> Cast, IReadOnlyList<PictureTestPage> Pages)
{
    public bool Superheroes { get; init; }

    /// <summary>The book has no Dishu and Ruva, only its own characters.</summary>
    public bool OwnCast { get; init; }
}

/// <summary>
/// The five fixed books of the picture test. Each set of test pictures is drawn from exactly these words, so only the
/// way the app draws differs between sets. Don't change them once the first set is made: the sets could no longer be
/// compared. The pages change pose, feeling, place and distance on purpose, because that is where characters drift.
/// </summary>
public static class PictureTestScripts
{
    public const string AgeRange = "4-8";

    private static readonly List<string> Avoid = ["text or letters", "known characters, brands or logos", "anything scary"];

    private static VisualBible Look(string style, string lines, string backgrounds, string light, params (string Name, string Hex)[] palette) => new()
    {
        Style = style,
        LineRules = lines,
        Backgrounds = backgrounds,
        Lighting = light,
        Palette = [.. palette.Select(p => new BibleColour { Name = p.Name, Hex = p.Hex })],
        Rules = ["characters keep the same face, hair, size and clothes on every page", "one clear main action in each picture"],
        Avoid = Avoid,
    };

    private static OutlinePage Plan(string place, string action, string mood, params string[] characters) =>
        new() { Place = place, Action = action, Mood = mood, Characters = [.. characters] };

    private static ComicPanel Panel(string scene, params (string Speaker, string Words, string Side)[] bubbles) => new()
    {
        Scene = scene,
        Bubbles = [.. bubbles.Select(b => new ComicBubble { Speaker = b.Speaker, Words = b.Words, Side = b.Side })],
    };

    public static readonly IReadOnlyList<PictureTestScript> All =
    [
        new("animal", "Animal story", BookType.PictureStory, "a lost puppy", "A village lane and Grandmother's garden after rain",
            Look("Soft painterly picture-book style with rounded shapes and gentle texture", "Soft edges, medium detail, calm open areas",
                "A green Indian village with tiled roofs, a well and a banana grove", "Warm late-afternoon light after rain",
                ("Leaf green", "#6FA85B"), ("Clay red", "#C4623F"), ("Rain blue", "#7FA9C4"), ("Marigold", "#F2B33D")),
            [
                new() { Name = "Pepper", Look = "a small cream puppy with one brown ear, a brown patch round the left eye, a short curly tail and a thin green collar" },
                new() { Name = "Grandmother", Look = "a plump, kind grandmother with silver hair in a low bun, round glasses, and a maroon sari with a thin gold border" },
            ],
            [
                new("Dishu and Ruva kneel by an old stone well, surprised to find a wet, shivering cream puppy, Pepper, under a banana leaf",
                    "Under a big banana leaf, something small went sniff.", StoryRules.Top,
                    Plan("beside the old stone well", "the brothers find a wet puppy", "surprised and tender", "Dishu", "Ruva", "Pepper")),
                new("Close view of Ruva sitting on the veranda step, sad and worried, hugging Pepper wrapped in a yellow towel",
                    "\"Somebody must be missing you,\" whispered Ruva.", StoryRules.Bottom,
                    Plan("on the veranda step", "Ruva comforts the puppy", "sad and worried", "Ruva", "Pepper")),
                new("Seen from far away, Dishu runs down the muddy village lane, pointing at tiny paw prints, while Pepper races ahead",
                    "Dishu followed the tiny prints, all the way down the lane.", StoryRules.Top,
                    Plan("the muddy village lane", "Dishu follows paw prints", "excited and determined", "Dishu", "Pepper")),
                new("In a flower garden, Grandmother laughs with open arms as Pepper leaps up at her, and Dishu and Ruva watch from the gate, delighted",
                    "\"Pepper! You clever, muddy pup!\" laughed Grandmother.", StoryRules.Top,
                    Plan("Grandmother's flower garden", "Pepper is home again", "joyful relief", "Dishu", "Ruva", "Grandmother", "Pepper")),
            ]),

        new("fantasy", "Fantasy adventure", BookType.PictureStory, "a cloud garden", "A garden that grows on the clouds",
            Look("Dreamy painterly picture-book style with soft brush texture", "Soft edges, rich detail in the middle, calm open sky",
                "Floating cloud islands with giant flowers, rope bridges and tiny waterfalls", "Glowing pink and gold sunrise light",
                ("Cloud pink", "#F4C6CF"), ("Sunrise gold", "#F6C667"), ("Sky lilac", "#B9A7DB"), ("Mint", "#9FD8C0")),
            [
                new() { Name = "Pim", Look = "a pony-sized friendly dragon with mint-green scales, a cream tummy, short rounded orange wings, two tiny curled horns and a long tail with a leaf-shaped tip" },
            ],
            [
                new("Seen from below, Dishu and Ruva climb a glowing vine up through the clouds, looking up in wonder",
                    "Up and up climbed Dishu and Ruva, right through the clouds.", StoryRules.Top,
                    Plan("a glowing vine between the clouds", "the brothers climb", "wonder", "Dishu", "Ruva")),
                new("On a cloud island, Pim the small mint-green dragon hides shyly behind a giant drooping flower while Ruva holds out a hand",
                    "\"My flowers won't open,\" sniffed Pim.", StoryRules.Top,
                    Plan("a cloud island of drooping flowers", "they meet a shy dragon", "shy and gentle", "Ruva", "Pim")),
                new("Side view of Dishu straining to tip a huge silver watering can on a rope bridge, puzzled, while Pim puffs warm air at a flower bud",
                    "Water did not help. A song did not help. What about a warm puff?", StoryRules.Bottom,
                    Plan("a rope bridge between cloud islands", "Dishu and Pim try to wake a flower", "puzzled and hopeful", "Dishu", "Pim")),
                new("Dishu and Ruva ride on Pim's back over hundreds of open glowing flowers, cheering, with the sunrise behind them",
                    "Pop! Pop! Pop! The whole sky was in bloom.", StoryRules.Top,
                    Plan("above the blooming cloud garden", "they fly over the open flowers", "triumphant joy", "Dishu", "Ruva", "Pim")),
            ]),

        new("superhero", "Superhero story", BookType.PictureStory, "superhero helpers", "A small town by a river",
            Look("Bright picture-book style with bold rounded shapes and a feeling of movement", "Clean edges, clear silhouettes, simple open sky",
                "A cheerful small town with a river, a market and a clock tower", "Clear bright morning light",
                ("Sky blue", "#6CB8E6"), ("Sunny yellow", "#FFD04A"), ("Brick orange", "#E07A46"), ("River teal", "#3C9A9A")),
            [
                new() { Name = "Mr Bala", Look = "a short, round baker with a thick grey moustache, a white cap and a blue striped apron" },
            ],
            [
                new("Seen from below, Super Dishu and Captain Ruva fly over the rooftops, capes streaming, looking down with alert, serious faces",
                    "Whoosh! Somebody in the town needed help.", StoryRules.Top,
                    Plan("above the town's rooftops", "the brothers fly to help", "alert and determined", "Dishu", "Ruva")),
                new("Super Dishu holds up a tipping bread cart with both hands, straining, on the river bridge, while Mr Bala the baker looks on, astonished",
                    "The cart tipped. Super Dishu held on tight.", StoryRules.Top,
                    Plan("the river bridge", "Dishu holds the tipping cart", "tense effort", "Dishu", "Mr Bala")),
                new("Close view of Captain Ruva landing in a puddle on the river bank, covered in flour, embarrassed, with buns floating past",
                    "Captain Ruva flew too fast. Splash!", StoryRules.Bottom,
                    Plan("the river bank", "Ruva's rescue goes a little wrong", "embarrassed and funny", "Ruva")),
                new("Super Dishu, Captain Ruva and Mr Bala sit on the bridge sharing warm buns, laughing together, legs dangling over the river",
                    "Saving buns was good. Sharing them was better.", StoryRules.Top,
                    Plan("sitting on the river bridge", "they share the buns", "warm and happy", "Dishu", "Ruva", "Mr Bala")),
            ]) { Superheroes = true },

        new("mystery", "Mystery adventure (comic, own characters)", BookType.Comic, "the missing bell", "An old school with a bell tower",
            Look("Bright children's comic style with bold clean outlines", "Bold clean outlines, flat colours, clear action",
                "An old Indian school with arched corridors, a library and a bell tower", "Golden morning light with soft shadows",
                ("Teal", "#2F8F8B"), ("Mustard", "#E0A82E"), ("Brick", "#B5533C"), ("Cream", "#F6EBD3")),
            [
                new() { Name = "Meena", Look = "a girl of about 8 with two long black plaits tied with red ribbons, a small gap in her front teeth, a mustard kurta, teal leggings and a brown satchel" },
                new() { Name = "Farid", Look = "a boy of about 8 in a wheelchair with yellow wheels, short straight black hair, square blue glasses and a striped green jumper" },
                new() { Name = "Tuk", Look = "a cheeky small grey monkey with a white face, a pink nose and a red thread round one wrist" },
            ],
            [
                new("", Plan: Plan("the school yard", "the bell has gone", "puzzled", "Meena", "Farid"), Comic: new()
                {
                    Layout = ComicLayouts.BigTop,
                    Panels =
                    [
                        Panel("Wide view of the school yard: Meena and Farid stare up at an empty bell tower, puzzled", ("Meena", "The bell is gone!", ComicRules.Left), ("Farid", "But who took it?", ComicRules.Right)),
                        Panel("Close view of Farid's face, thinking hard, pushing up his glasses", ("Farid", "Look for clues.", ComicRules.Left)),
                        Panel("Meena crouches and points at a trail of banana skins, excited", ("Meena", "Here's one!", ComicRules.Left)),
                    ],
                }),
                new("", Plan: Plan("the arched corridor", "they follow the trail", "curious", "Meena", "Farid"), Comic: new()
                {
                    Layout = ComicLayouts.TwoRows,
                    Panels =
                    [
                        Panel("Seen from behind, Farid rolls down a long arched corridor and Meena tiptoes beside him, following banana skins", ("Farid", "Quietly now.", ComicRules.Left)),
                        Panel("Meena and Farid peep round the library door, eyes wide with surprise", ("Meena", "Did you hear a ding?", ComicRules.Left), ("Farid", "I did!", ComicRules.Right)),
                    ],
                }),
                new("", Plan: Plan("the library", "they find Tuk with the bell", "funny surprise", "Meena", "Farid", "Tuk"), Comic: new()
                {
                    Layout = ComicLayouts.BigTop,
                    Panels =
                    [
                        Panel("On top of a tall library shelf, Tuk the grey monkey hugs a shiny brass bell, looking guilty, while Meena and Farid look up from the floor", ("Meena", "Tuk! It was you!", ComicRules.Left)),
                        Panel("Close view of Tuk, sad, holding the bell close", ("Farid", "He looks lonely.", ComicRules.Right)),
                        Panel("Meena kneels and holds out a banana, kind and gentle", ("Meena", "Come and play with us.", ComicRules.Left)),
                    ],
                }),
                new("", Plan: Plan("the bell tower", "the bell rings again", "proud and joyful", "Meena", "Farid", "Tuk"), Comic: new()
                {
                    Layout = ComicLayouts.TwoRows,
                    Panels =
                    [
                        Panel("Tuk swings on the bell rope in the tower, laughing, as the brass bell rings", ("Tuk", "Eee-eee!", ComicRules.Centre)),
                        Panel("In the sunny yard, Meena and Farid cheer with Tuk sitting on Farid's shoulder", ("Meena", "Our new bell ringer!", ComicRules.Left), ("Farid", "Case closed.", ComicRules.Right)),
                    ],
                }),
            ]) { OwnCast = true },

        new("how-to-draw", "How to draw", BookType.HowToDraw, "animals and things that go", "",
            Look("Simple rounded cartoon shapes", "Thick even black outlines on white, few details, lots of white space", "No backgrounds", "",
                ("Sunny yellow", "#FFD04A"), ("Sky blue", "#6CB8E6"), ("Leaf green", "#6FA85B")),
            [],
            [
                new("a smiling elephant seen from the side"),
                new("a sitting cat"),
                new("a small steam train engine"),
                new("a butterfly with open wings"),
            ]),
    ];
}
