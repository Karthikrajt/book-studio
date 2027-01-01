using System.Security.Cryptography;
using BookStudio.Core.Common;
using BookStudio.Core.Kids;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Kids;

/// <summary>Where a voice stands with a book.</summary>
/// <param name="Missing">Pages with words that were never read.</param>
/// <param name="Old">Pages whose words changed after they were read.</param>
public sealed record VoiceState(KidsVoice Voice, IReadOnlyDictionary<int, VoiceClip> Clips, IReadOnlyList<int> Missing, IReadOnlyList<int> Old)
{
    public bool IsWhole => Missing.Count == 0 && Old.Count == 0;
}

/// <summary>Voices and music for the kids' app. What is saved here is heard by children only after the owner publishes a new copy of the book.</summary>
public sealed class VoiceService(KidsDbContext db, IFileStore files, TimeProvider clock)
{
    public async Task<List<VoiceState>> VoicesAsync(Guid titleId, IReadOnlyList<KidsPage> pages, CancellationToken cancellationToken = default)
    {
        var voices = await db.Voices.AsNoTracking().Where(v => v.TitleId == titleId).OrderBy(v => v.Id).ToListAsync(cancellationToken);
        var ids = voices.Select(v => v.Id).ToList();
        var clips = (await db.VoiceClips.AsNoTracking().Where(c => ids.Contains(c.VoiceId)).ToListAsync(cancellationToken)).ToLookup(c => c.VoiceId);
        var toRead = pages.Select(p => (p.Number, Words: AudioRules.Words(p))).Where(p => p.Words.Length > 0).ToDictionary(p => p.Number, p => AudioRules.WordsHash(p.Words));
        return [.. voices.Select(v =>
        {
            var read = clips[v.Id].ToDictionary(c => c.PageNumber);
            return new VoiceState(v, read, [.. toRead.Keys.Where(n => !read.ContainsKey(n))], [.. toRead.Where(p => read.TryGetValue(p.Key, out var clip) && clip.WordsHash != p.Value).Select(p => p.Key)]);
        })];
    }

    public async Task<KidsVoice> AddVoiceAsync(Guid titleId, string name, bool agrees, string by, CancellationToken cancellationToken = default)
    {
        name = name.Trim();
        if (name.Length is 0 or > KidsVoice.MaxName)
        {
            throw new KidsRuleException($"Give the voice a name of at most {KidsVoice.MaxName} letters, such as \"Grandpa\".");
        }

        if (!agrees)
        {
            throw new KidsRuleException("Please confirm first that this person agrees to be heard in the app.");
        }

        if (!await db.Titles.AnyAsync(t => t.Id == titleId, cancellationToken))
        {
            throw new KidsRuleException("This book isn't picked for the app.");
        }

        var voice = new KidsVoice { TitleId = titleId, Name = name, ConsentAt = clock.GetUtcNow(), ConsentBy = by };
        db.Voices.Add(voice);
        await db.SaveChangesAsync(cancellationToken);
        return voice;
    }

    /// <summary>Keeps one page read aloud. It takes the place of an earlier try.</summary>
    public async Task SaveClipAsync(Guid voiceId, int page, string words, SoundFile file, CancellationToken cancellationToken = default)
    {
        if (!await db.Voices.AnyAsync(v => v.Id == voiceId, cancellationToken))
        {
            throw new KidsRuleException("This voice isn't here any more.");
        }

        var (hash, type) = await KeepAsync(file, cancellationToken);
        var clip = await db.VoiceClips.FirstOrDefaultAsync(c => c.VoiceId == voiceId && c.PageNumber == page, cancellationToken);
        var before = clip is null ? null : new { clip.Hash, clip.Type };
        if (clip is null)
        {
            db.VoiceClips.Add(clip = new VoiceClip { VoiceId = voiceId, PageNumber = page });
        }

        (clip.WordsHash, clip.Hash, clip.Type, clip.Bytes, clip.Ms) = (AudioRules.WordsHash(words), hash, type, file.Content.Length, file.Ms);
        await db.SaveChangesAsync(cancellationToken);
        if (before is not null)
        {
            await DropAsync(before.Hash, before.Type, cancellationToken);
        }
    }

    public async Task DeleteVoiceAsync(Guid voiceId, CancellationToken cancellationToken = default)
    {
        var clips = await db.VoiceClips.AsNoTracking().Where(c => c.VoiceId == voiceId).ToListAsync(cancellationToken);
        await db.Voices.Where(v => v.Id == voiceId).ExecuteDeleteAsync(cancellationToken);
        foreach (var clip in clips)
        {
            await DropAsync(clip.Hash, clip.Type, cancellationToken);
        }
    }

    public async Task<List<KidsSound>> SoundsAsync(CancellationToken cancellationToken = default) => await db.Sounds.AsNoTracking().OrderBy(s => s.Name).ToListAsync(cancellationToken);

    public async Task AddSoundAsync(string name, string source, string licence, SoundFile file, string by, CancellationToken cancellationToken = default)
    {
        (name, source, licence) = (name.Trim(), source.Trim(), licence.Trim());
        if (name.Length is 0 or > 100 || source.Length is 0 or > 300 || licence.Length is 0 or > 300)
        {
            throw new KidsRuleException("Fill in the name, where the music comes from and its licence.");
        }

        var (hash, type) = await KeepAsync(file, cancellationToken);
        db.Sounds.Add(new KidsSound { Name = name, Source = source, Licence = licence, Hash = hash, Type = type, Bytes = file.Content.Length, Ms = file.Ms, AddedAt = clock.GetUtcNow(), AddedBy = by });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Takes music away. A book that is in the app keeps it until its next copy.</summary>
    public async Task DeleteSoundAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (await db.Sounds.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, cancellationToken) is { } sound)
        {
            await db.Titles.Where(t => t.MusicId == id).ExecuteUpdateAsync(t => t.SetProperty(x => x.MusicId, (Guid?)null), cancellationToken);
            await db.Sounds.Where(s => s.Id == id).ExecuteDeleteAsync(cancellationToken);
            await DropAsync(sound.Hash, sound.Type, cancellationToken);
        }
    }

    public async Task SetMusicAsync(Guid titleId, Guid? soundId, CancellationToken cancellationToken = default) =>
        await db.Titles.Where(t => t.Id == titleId).ExecuteUpdateAsync(t => t.SetProperty(x => x.MusicId, soundId), cancellationToken);

    private async Task<(string Hash, string Type)> KeepAsync(SoundFile file, CancellationToken cancellationToken)
    {
        if (AudioRules.WhyNot(file) is { } why)
        {
            throw new KidsRuleException(why);
        }

        var (hash, type) = (Convert.ToHexStringLower(SHA256.HashData(file.Content)), AudioRules.TypeOf(file.Content)!);
        if (!files.Exists(ReleaseBuilder.PathOf(hash, type)))
        {
            await files.SaveAsync(ReleaseBuilder.PathOf(hash, type), file.Content, cancellationToken);
        }

        return (hash, type);
    }

    /// <summary>Deletes a file that nothing uses any more: no voice, no music and no copy of a book.</summary>
    private async Task DropAsync(string hash, string type, CancellationToken cancellationToken)
    {
        if (!await db.VoiceClips.AnyAsync(c => c.Hash == hash, cancellationToken) && !await db.Sounds.AnyAsync(s => s.Hash == hash, cancellationToken) && !await db.ReleaseFiles.AnyAsync(f => f.Hash == hash, cancellationToken))
        {
            files.Delete(ReleaseBuilder.PathOf(hash, type));
        }
    }
}
