using System.Text;
using System.Text.RegularExpressions;

namespace HCSL.Infrastructure.Steam;

/// <summary>Reads the bounded title field Steam stores beside an installed Workshop item.</summary>
internal static class WorkshopPublishData
{
    private static readonly Regex TitleField = new(
        "\\\"title\\\"\\s+\\\"(?<value>(?:\\\\.|[^\\\"\\\\])*)\\\"",
        RegexOptions.CultureInvariant);

    internal static string? ReadTitle(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 64 * 1024) return null;
            var text = File.ReadAllText(path);
            var match = TitleField.Match(text);
            if (!match.Success) return null;
            var value = Unescape(match.Groups["value"].Value).Trim();
            return value.Length is > 0 and <= 200 && !value.Any(char.IsControl) ? value : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }
    }

    private static string Unescape(string value)
    {
        var result = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '\\' && i + 1 < value.Length)
            {
                var next = value[++i];
                result.Append(next switch { 'n' => '\n', 't' => '\t', _ => next });
            }
            else result.Append(value[i]);
        }
        return result.ToString();
    }
}
