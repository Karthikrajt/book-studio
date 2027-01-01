using BookStudio.Core.Kids;
using Microsoft.JSInterop;

namespace BookStudio.Web.Components.Pages.Kids;

/// <summary>Brings a recording or a chosen sound file from the browser to the server.</summary>
internal static class SoundTaker
{
    public static async Task<SoundFile> TakeAsync(this IJSRuntime js, int ms)
    {
        if (ms <= 0)
        {
            throw new KidsRuleException("This isn't a sound file the browser can play.");
        }

        await using var there = await js.InvokeAsync<IJSStreamReference>("bookStudio.sound.take");
        if (there.Length > AudioRules.MostBytes)
        {
            throw new KidsRuleException("This file is too large: 12 MB at most.");
        }

        await using var stream = await there.OpenReadStreamAsync(AudioRules.MostBytes);
        using var all = new MemoryStream();
        await stream.CopyToAsync(all);
        return new SoundFile(all.ToArray(), ms);
    }
}
