using System.Security.Cryptography;
using System.Text;

namespace BookStudio.Web.Auth;

/// <summary>
/// The one-time code that protects the first-run set-up page. While no account exists, the app writes a
/// random code to a file only the server's admin can read (on the VPS: <c>/var/bookstudio/setup-code.txt</c>).
/// Whoever creates the first account must type it, so nobody else who finds the site can claim it.
/// The code is never logged.
/// </summary>
public sealed class SetupCode(string path)
{
    public string FilePath { get; } = path;

    /// <summary>Creates the code file if it doesn't exist yet and returns nothing secret.</summary>
    public void EnsureExists()
    {
        if (File.Exists(FilePath))
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(FilePath))!);
        // 10 characters from an alphabet without look-alikes (no 0/O, 1/I/L).
        const string alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        var code = new StringBuilder();
        for (var i = 0; i < 10; i++)
        {
            code.Append(alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)]);
        }

        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using var stream = new FileStream(FilePath, options);
        using var writer = new StreamWriter(stream);
        writer.WriteLine(code.ToString());
    }

    /// <summary>Checks a typed code in constant time. Spaces and case don't matter.</summary>
    public bool Matches(string? typed)
    {
        if (string.IsNullOrWhiteSpace(typed) || !File.Exists(FilePath))
        {
            return false;
        }

        var expected = Normalise(File.ReadAllText(FilePath));
        var actual = Normalise(typed);
        return expected.Length > 0 && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(actual));
    }

    /// <summary>Removes the code once the first account exists.</summary>
    public void Delete()
    {
        if (File.Exists(FilePath))
        {
            File.Delete(FilePath);
        }
    }

    private static string Normalise(string value) =>
        new(value.Where(c => !char.IsWhiteSpace(c) && c != '-').Select(char.ToUpperInvariant).ToArray());
}
