using System.Globalization;
using System.Text.RegularExpressions;

namespace leaftube.Core.Catalog;

// The number of songs in a text of YouTube, like "you • 99 songs".
internal static partial class SongCount
{
    public static bool IsIn(string text) => Pattern().IsMatch(text);

    public static string Add(string text, int change)
    {
        return Pattern().Replace(text, ChangeCount, 1);

        string ChangeCount(Match match)
        {
            var count = Math.Max(0, int.Parse(match.Groups["count"].Value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture) + change);
            return count.ToString("N0", CultureInfo.InvariantCulture) + " " + match.Groups["word"].Value + (count == 1 ? "" : "s");
        }
    }

    [GeneratedRegex(@"\b(?<count>\d{1,3}(,\d{3})+|\d{1,7}) (?<word>song|track)s?\b")]
    private static partial Regex Pattern();
}
