using System.Security.Cryptography;
using System.Text;

namespace BookStudio.Core.Kids;

/// <summary>Somebody who reads a book aloud, page by page. Only a voice that has every page goes into the next copy.</summary>
public sealed class KidsVoice
{
    public const int MaxName = 40;

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid TitleId { get; set; }

    /// <summary>What children read, such as "Grandpa".</summary>
    public string Name { get; set; } = "";

    /// <summary>Made by a machine. The app says so to parents.</summary>
    public bool Ai { get; set; }

    /// <summary>The owner said that this person agrees to be heard in the app.</summary>
    public DateTimeOffset ConsentAt { get; set; }
    public string ConsentBy { get; set; } = "";
}

/// <summary>One page, read aloud.</summary>
public sealed class VoiceClip
{
    public Guid VoiceId { get; set; }
    public int PageNumber { get; set; }

    /// <summary>The fingerprint of the words that were read. When the words change, the clip is old.</summary>
    public string WordsHash { get; set; } = "";
    public string Hash { get; set; } = "";
    public string Type { get; set; } = "";
    public int Bytes { get; set; }
    public int Ms { get; set; }
}

/// <summary>Music that may play quietly below a voice.</summary>
public sealed class KidsSound
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Name { get; set; } = "";
    public string Hash { get; set; } = "";
    public string Type { get; set; } = "";
    public int Bytes { get; set; }
    public int Ms { get; set; }

    /// <summary>Where it comes from, and why it may be used. Both are always filled in.</summary>
    public string Source { get; set; } = "";
    public string Licence { get; set; } = "";
    public DateTimeOffset AddedAt { get; set; }
    public string AddedBy { get; set; } = "";
}

/// <param name="Page">Counted from 1.</param>
public sealed record KidsClip(int Page, string File, int Ms);

/// <summary>A voice as it stands in a copy.</summary>
public sealed record KidsNarration(Guid Id, string Name, bool Ai, IReadOnlyList<KidsClip> Clips);

/// <summary>A sound file, as the browser recorded it or as the owner chose it.</summary>
public sealed record SoundFile(byte[] Content, int Ms);

public static class AudioRules
{
    public const int MostBytes = 12 * 1024 * 1024, MostMs = 10 * 60 * 1000;

    /// <summary>The kind of sound file, from what is in it and never from its name. Null: none a phone plays for sure.</summary>
    public static string? TypeOf(ReadOnlySpan<byte> file) =>
        file.StartsWith((ReadOnlySpan<byte>)[0x1A, 0x45, 0xDF, 0xA3]) ? "audio/webm"
        : file.Length > 12 && file[4..8].SequenceEqual("ftyp"u8) ? "audio/mp4"
        : file.StartsWith("OggS"u8) ? "audio/ogg"
        : file.StartsWith("ID3"u8) || (file.Length > 2 && file[0] == 0xFF && (file[1] & 0xE6) == 0xE2) ? "audio/mpeg"
        : null;

    public static string Extension(string type) => type switch
    {
        "image/webp" => "webp",
        "image/png" => "png",
        "audio/webm" => "webm",
        "audio/mp4" => "m4a",
        "audio/ogg" => "ogg",
        "audio/mpeg" => "mp3",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "No such file in the app."),
    };

    /// <summary>What is wrong with a sound file, in words for the owner, or null.</summary>
    public static string? WhyNot(SoundFile file) =>
        file.Content.Length == 0 || file.Ms < 300 ? "There is nothing to hear. Please record again."
        : file.Content.Length > MostBytes ? "This file is too large: 12 MB at most."
        : file.Ms > MostMs ? "This is too long: 10 minutes at most."
        : TypeOf(file.Content) is null ? "Phones can't play this kind of file. Use MP3, M4A, OGG or WebM."
        : null;

    /// <summary>What a voice reads on a page: the name of the story where one begins, then the words.</summary>
    public static string Words(KidsPage page) => $"{page.Heading}\n{page.Text}".Trim();

    public static string WordsHash(string words) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(words)));
}
