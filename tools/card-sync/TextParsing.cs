using System.Text.RegularExpressions;

namespace JunnCardSync;

internal sealed record TextLine(string Text, double X, double Y, double Width, double Height)
{
    public double MiddleY => Y + Height / 2;
    public double MiddleX => X + Width / 2;
    /// <summary>The line's single words with their own places.</summary>
    public IReadOnlyList<TextLine> Words { get; init; } = [];
}

/// <summary>Turns recognised text into values. A value that is not clearly readable is null, never a guess.</summary>
internal static partial class TextParsing
{
    private static readonly int[] Caps = [30, 40, 50, 60, 70, 80, 90];

    public static (int Level, int Cap)? Level(string text)
    {
        var clean = text.Replace('O', '0').Replace('o', '0').Replace('l', '1').Replace('I', '1');
        var match = SlashLevel().Match(clean);
        if (match.Success)
        {
            return Check(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value));
        }

        // The slash is often read as a 1, so "60/60" arrives as "60160".
        foreach (Match run in DigitRun().Matches(clean))
        {
            var digits = run.Value;
            if (digits.Length is 4 or 5 && digits[^3] == '1')
            {
                return Check(int.Parse(digits[..^3]), int.Parse(digits[^2..]));
            }
        }

        return null;
    }

    private static (int, int)? Check(int level, int cap) =>
        Caps.Contains(cap) && level >= 1 && level <= cap ? (level, cap) : null;

    public static int? OutOfFive(string text)
    {
        var match = FiveLevel().Match(text.Replace(" ", ""));
        return match.Success ? int.Parse(match.Groups[1].Value) : null;
    }

    /// <summary>LIVE and GEKISO skill levels, each tied to its own heading by height on screen.</summary>
    public static (int? Live, int? Gekiso) Skills(IReadOnlyList<TextLine> lines)
    {
        static string Key(string text) => NotLetters().Replace(text, "").ToUpperInvariant();
        static bool IsSkill(string key) => key.EndsWith("SKILL") && key.Length <= 14;
        var levels = lines.Select(line => (line, value: OutOfFive(line.Text))).Where(pair => pair.value is not null).ToArray();
        int? Near(Func<string, bool> heading)
        {
            var title = lines.FirstOrDefault(line => heading(Key(line.Text)));
            if (title is null)
            {
                return null;
            }

            var near = levels.Where(pair => Math.Abs(pair.line.MiddleY - title.MiddleY) < title.Height * 1.1)
                .OrderBy(pair => Math.Abs(pair.line.MiddleY - title.MiddleY)).ToArray();
            return near.Length == 0 ? null : near[0].value;
        }

        return (Near(key => IsSkill(key) && key.Contains("LIVE")), Near(key => IsSkill(key) && key.Contains("GEK")));
    }

    /// <summary>The number after "Rank", with an optional "/21"-style total that must match when it is readable.</summary>
    public static int? Rank(string text, int most)
    {
        var match = RankNumber().Match(text);
        if (!match.Success)
        {
            return null;
        }

        return int.TryParse(Digits(match.Groups[1].Value), out var rank) && rank >= 1 && rank <= most ? rank : null;
    }

    /// <summary>
    /// A rank shown with its highest value, such as "RANK 7/21", where the slash is often read as a 1 or a gap: "RANK 7121".
    /// "1121" could be 1 or 11, so it is not accepted.
    /// </summary>
    public static int? RankOutOf(string text, int most)
    {
        var match = Regex.Match(text, $@"RANK\s*(\d{{1,2}})\s*([/1Il|]|(?<=\d)\s)\s*{most}\s*$", RegexOptions.IgnoreCase);
        return match.Success && !text.Replace(" ", "").EndsWith($"K11{most}", StringComparison.OrdinalIgnoreCase) && int.Parse(match.Groups[1].Value) is var rank && rank >= 1 && rank <= most ? rank : null;
    }

    /// <summary>
    /// The number in "Lv.15", on its own. The dot can be read as another symbol, such as "Lv€15". That is only accepted
    /// before two clear digits, because in "Lvn5" the symbol has swallowed a 1.
    /// </summary>
    public static int? LevelOnly(string text, int most)
    {
        var match = Regex.Match(text, @"L\w?\s*(?:[.,;:]?\s*(?<level>[\dlI|OoSZ]{1,2})|[^\d\s](?<level>\d{2}))\s*$");
        return match.Success && int.TryParse(Digits(match.Groups["level"].Value), out var level) && level >= 1 && level <= most ? level : null;
    }

    /// <summary>A number that was shown three times in a row, such as "191919". All three must agree.</summary>
    public static int? RepeatedNumber(string text, int most)
    {
        var digits = Digits(text);
        if (digits.Length is 0 or > 18 || digits.Length % 3 != 0 || !digits.All(char.IsAsciiDigit))
        {
            return null;
        }

        var size = digits.Length / 3;
        var one = digits[..size];
        return digits == one + one + one && int.Parse(one) is var number && number >= 1 && number <= most ? number : null;
    }

    private static string Digits(string text) => text.Replace(" ", "").Replace('l', '1').Replace('I', '1').Replace('|', '1')
        .Replace('O', '0').Replace('o', '0').Replace('S', '5').Replace('Z', '2');

    /// <summary>Splits "Member Piece (Name "Title") x 150" into its name and count.</summary>
    public static (string Name, int Count)? Piece(string text)
    {
        var match = PieceCount().Match(text);
        return match.Success && int.TryParse(Digits(match.Groups[2].Value.Replace(",", "")), out var count) ? (match.Groups[1].Value.Trim(), count) : null;
    }

    public static int[]? Powers(IReadOnlyList<TextLine> lines)
    {
        var numbers = lines.OrderBy(line => line.Y).Select(line => NotDigits().Replace(line.Text, "")).Where(text => text.Length is >= 3 and <= 6)
            .Select(int.Parse).ToArray();
        return numbers.Length == 3 ? numbers : null;
    }

    [GeneratedRegex(@"(?<!\d)(\d{1,2})\s*/\s*(\d{2})(?!\d)")] private static partial Regex SlashLevel();
    [GeneratedRegex(@"[Rr][Aa][Nn][Kk]\s*([\dlI|OoSZ](?:\s?[\dlI|OoSZ])?)(?:\s*/\s*\d{1,2})?\s*$")] private static partial Regex RankNumber();
    [GeneratedRegex(@"^(.*?)[\s\)]\s*[xX×]\s*([\dlI|][\dlI|,]{0,6})\s*$")] private static partial Regex PieceCount();
    [GeneratedRegex(@"\d+")] private static partial Regex DigitRun();
    [GeneratedRegex(@"(?<!\d)([1-5])[/|Il1]5$")] private static partial Regex FiveLevel();
    [GeneratedRegex("[^A-Za-z]")] private static partial Regex NotLetters();
    [GeneratedRegex(@"\D")] private static partial Regex NotDigits();
}
