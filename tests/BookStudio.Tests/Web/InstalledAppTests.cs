using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace BookStudio.Tests.Web;

/// <summary>Book Studio and the shop's admin portal can be installed as two apps (specs/047-install-as-apps).</summary>
public sealed class InstalledAppTests
{
    private const string Studio = "src/BookStudio.Web/wwwroot", Admin = "ecommerce/web/public/admin";

    [Theory]
    [InlineData(Studio, "/studio/")]
    [InlineData(Admin, "/admin/")]
    public void Each_app_keeps_to_its_own_address(string folder, string home)
    {
        var app = Read(folder);
        Assert.Equal([home, home, home, "standalone"], new[] { "id", "scope", "start_url", "display" }.Select(name => app.GetProperty(name).GetString()));
    }

    [Theory]
    [InlineData(Studio, "/studio/")]
    [InlineData(Admin, "/admin/")]
    public void Every_icon_is_there_in_the_size_it_says(string folder, string home)
    {
        var icons = Read(folder).GetProperty("icons").EnumerateArray().ToList();
        Assert.Contains(icons, i => i.GetProperty("purpose").GetString() == "maskable");
        foreach (var icon in icons)
        {
            var src = icon.GetProperty("src").GetString()!;
            Assert.StartsWith(home, src);
            var png = File.ReadAllBytes(Path.Combine(Root(), folder, src[home.Length..]));
            var (width, height) = (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
            Assert.Equal(icon.GetProperty("sizes").GetString(), $"{width}x{height}");
        }
    }

    [Fact]
    public void The_two_apps_have_different_names_and_colours()
    {
        var (studio, admin) = (Read(Studio), Read(Admin));
        foreach (var name in new[] { "name", "short_name", "theme_color" })
        {
            Assert.NotEqual(studio.GetProperty(name).GetString(), admin.GetProperty(name).GetString());
        }
    }

    private static JsonElement Read(string folder) =>
        JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(Root(), folder, "app.webmanifest")));

    private static string Root([CallerFilePath] string file = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "../../.."));
}
