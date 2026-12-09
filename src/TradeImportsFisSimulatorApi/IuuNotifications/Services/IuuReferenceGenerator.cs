using System.Text.RegularExpressions;

namespace TradeImportsFisSimulatorApi.IuuNotifications.Services;

/// <summary>
/// FIS references, as the Fish Import Service numbers its notifications: <c>GBN-FIS-YY-XXXXXX</c>, where YY is the
/// two digit year and XXXXXX a sequence number in Crockford base 32 (0-9 and A-Z without I, L, O and U), zero padded,
/// e.g. <c>GBN-FIS-26-00001A</c>.
/// </summary>
public static partial class IuuReferenceGenerator
{
    public const string Format = "GBN-FIS-YY-XXXXXX";

    public const string Pattern = "^GBN-FIS-[0-9]{2}-[0-9A-HJKMNP-TV-Z]{6}$";

    private const string Prefix = "GBN-FIS-";

    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    private const int SequenceLength = 6;

    /// <summary>The largest sequence number that fits in six base 32 characters, ZZZZZZ.</summary>
    public const long MaxSequence = (1L << (5 * SequenceLength)) - 1;

    public static bool IsValid(string reference) => ReferenceFormat().IsMatch(reference);

    /// <summary>
    /// Gets the two digit year and the sequence number of a reference, e.g. 26 and 42 for "GBN-FIS-26-00001A".
    /// Returns false if the reference is not in the FIS format.
    /// </summary>
    public static bool TryParse(string reference, out int year, out long sequence)
    {
        year = 0;
        sequence = 0;
        if (!IsValid(reference))
        {
            return false;
        }

        year = int.Parse(reference.AsSpan(Prefix.Length, 2));
        foreach (var character in reference.AsSpan(Prefix.Length + 3))
        {
            sequence = sequence * Alphabet.Length + Alphabet.IndexOf(character);
        }

        return true;
    }

    /// <summary>
    /// The reference for a two digit year and sequence number, e.g. "GBN-FIS-26-00001A" for 26 and 42.
    /// </summary>
    public static string ToReference(int year, long sequence)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(year);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 99);
        ArgumentOutOfRangeException.ThrowIfNegative(sequence);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sequence, MaxSequence);

        Span<char> characters = stackalloc char[SequenceLength];
        for (var i = SequenceLength - 1; i >= 0; i--)
        {
            characters[i] = Alphabet[(int)(sequence % Alphabet.Length)];
            sequence /= Alphabet.Length;
        }

        return $"{Prefix}{year:D2}-{characters}";
    }

    /// <summary>
    /// The reference after <paramref name="lastReference"/> in the year of <paramref name="now"/>, e.g.
    /// "GBN-FIS-26-00001A" becomes "GBN-FIS-26-00001B". The first of the year, or after a reference not in the FIS
    /// format or from another year, is the year's 000001.
    /// </summary>
    public static string Next(string? lastReference, DateTimeOffset now)
    {
        var year = TwoDigitYear(now);
        var sequence =
            lastReference is not null
            && TryParse(lastReference, out var lastYear, out var lastSequence)
            && lastYear == year
                ? lastSequence + 1
                : 1;

        if (sequence > MaxSequence)
        {
            throw new InvalidOperationException($"There are no FIS references left for 20{year:D2}");
        }

        return ToReference(year, sequence);
    }

    public static int TwoDigitYear(DateTimeOffset now) => now.UtcDateTime.Year % 100;

    // Pattern, but ending in \z: in .NET $ also matches before a final newline.
    [GeneratedRegex(@"^GBN-FIS-[0-9]{2}-[0-9A-HJKMNP-TV-Z]{6}\z")]
    private static partial Regex ReferenceFormat();
}
