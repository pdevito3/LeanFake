using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;

namespace LeanFake;

public readonly struct NameGen
{
    private readonly Gen _g;
    internal NameGen(Gen g) => _g = g;

    public string FirstName() => _g.PickRandom(Words.FirstNames);
    public string LastName() => _g.PickRandom(Words.LastNames);
    public string FullName() => $"{FirstName()} {LastName()}";
}

public readonly struct InternetGen
{
    private readonly Gen _g;
    internal InternetGen(Gen g) => _g = g;

    /// <summary>An address such as <c>ana.lind48213377@example.com</c>. The domain is reserved, so no mail can arrive.</summary>
    public string Email() => Handle('.', _g.PickRandom(Words.MailDomains));

    /// <summary>A name such as <c>ana_lind48213377</c>.</summary>
    public string UserName() => Handle('_', "");

    /// <summary>A domain label with no dot, such as <c>quietharbor</c>.</summary>
    public string DomainWord() => _g.PickRandom(Words.Adjectives) + _g.PickRandom(Words.Nouns);

    // Tests put these values in unique columns, so eight digits keep repeats rare.
    private string Handle(char separator, string suffix)
    {
        const int digitCount = 8;
        var first = _g.Name.FirstName();
        var last = _g.Name.LastName();
        var number = _g.Random.Int(10_000_000, 99_999_999);

        return string.Create(first.Length + 1 + last.Length + digitCount + suffix.Length,
            (first, separator, last, number, suffix), static (span, parts) =>
            {
                Ascii.ToLower(parts.first, span, out var written);
                span[written] = parts.separator;
                span = span[(written + 1)..];
                Ascii.ToLower(parts.last, span, out written);
                span = span[written..];
                parts.number.TryFormat(span, out written, provider: System.Globalization.CultureInfo.InvariantCulture);
                parts.suffix.CopyTo(span[written..]);
            });
    }
}

public readonly struct RandomGen
{
    private const string LowercaseAlphaNumeric = "abcdefghijklmnopqrstuvwxyz0123456789";

    private readonly Gen _g;
    internal RandomGen(Gen g) => _g = g;

    /// <summary>An integer from <paramref name="min"/> to <paramref name="max"/>. Both bounds are included.</summary>
    public int Int(int min = int.MinValue, int max = int.MaxValue) => (int)Long(min, max);

    /// <summary>An integer from <paramref name="min"/> to <paramref name="max"/>. Both bounds are included.</summary>
    public long Long(long min = long.MinValue, long max = long.MaxValue)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(min, max);
        var count = unchecked((ulong)max - (ulong)min + 1);
        // The full range has 2^64 values, which wraps to 0.
        return unchecked(min + (long)(count == 0 ? _g.Next() : _g.Below(count)));
    }

    public bool Bool() => (_g.Next() >> 63) == 1;

    /// <summary>A version 4 GUID.</summary>
    public Guid Guid()
    {
        Span<byte> bytes = stackalloc byte[16];
        BinaryPrimitives.WriteUInt64BigEndian(bytes, _g.Next());
        BinaryPrimitives.WriteUInt64BigEndian(bytes[8..], _g.Next());
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x40);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }

    /// <summary>Lowercase letters and digits.</summary>
    public string AlphaNumeric(int length) => FromAlphabet(LowercaseAlphaNumeric, length);

    internal string FromAlphabet(string alphabet, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        return string.Create(length, (_g, alphabet), static (span, state) =>
        {
            foreach (ref var c in span)
                c = state.alphabet[(int)state._g.Below((ulong)state.alphabet.Length)];
        });
    }
}

public readonly struct CommerceGen
{
    private readonly Gen _g;
    internal CommerceGen(Gen g) => _g = g;

    /// <summary>A name such as <c>Compact Walnut Lamp</c>.</summary>
    public string ProductName()
        => $"{_g.PickRandom(Words.ProductAdjectives)} {_g.PickRandom(Words.Materials)} {_g.PickRandom(Words.Products)}";
}

public readonly struct CompanyGen
{
    private readonly Gen _g;
    internal CompanyGen(Gen g) => _g = g;

    /// <summary>A name such as <c>Lind Freight Group</c>.</summary>
    public string CompanyName()
        => $"{_g.Name.LastName()} {_g.PickRandom(Words.Trades)} {_g.PickRandom(Words.CompanySuffixes)}";
}

public readonly struct FinanceGen
{
    private readonly Gen _g;
    internal FinanceGen(Gen g) => _g = g;

    /// <summary>A name such as <c>Joint Savings Account</c>.</summary>
    public string AccountName()
        => $"{_g.PickRandom(Words.AccountOwners)} {_g.PickRandom(Words.AccountKinds)} Account";
}

public readonly struct LoremGen
{
    private readonly Gen _g;
    internal LoremGen(Gen g) => _g = g;

    public string Word() => _g.PickRandom(Words.Lorem);

    /// <summary>Five to nine words with a capital at the start and a period at the end.</summary>
    public string Sentence()
    {
        var sentence = new StringBuilder(80);
        var count = _g.Random.Int(5, 9);
        for (var i = 0; i < count; i++)
            sentence.Append(i == 0 ? "" : " ").Append(Word());
        sentence[0] = char.ToUpperInvariant(sentence[0]);
        return sentence.Append('.').ToString();
    }

    /// <summary>Lowercase letters.</summary>
    public string Letter(int count = 1) => _g.Random.FromAlphabet("abcdefghijklmnopqrstuvwxyz", count);
}

public readonly struct HackerGen
{
    private readonly Gen _g;
    internal HackerGen(Gen g) => _g = g;

    public string Noun() => _g.PickRandom(Words.TechNouns);
    public string Adjective() => _g.PickRandom(Words.TechAdjectives);
}

public readonly struct AddressGen
{
    private readonly Gen _g;
    internal AddressGen(Gen g) => _g = g;

    public string City() => _g.PickRandom(Words.Cities);
}

/// <summary>
/// Dates and times in UTC. The relative ones keep a distance from <see cref="Gen.Now"/>, so a test that compares them with
/// the clock does not depend on when or where it runs. Each time is a whole millisecond, because a database or JSON can
/// drop smaller parts.
/// </summary>
public readonly struct DateGen
{
    private readonly Gen _g;
    internal DateGen(Gen g) => _g = g;

    /// <summary>A time from <paramref name="days"/> days to 1 hour before <see cref="Gen.Now"/>.</summary>
    public DateTimeOffset PastOffset(int days = 365)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        var now = _g.Now;
        return Between(now.AddDays(-days), now.AddHours(-1));
    }

    /// <summary>A time from 1 hour to <paramref name="days"/> days after <see cref="Gen.Now"/>.</summary>
    public DateTimeOffset FutureOffset(int days = 365)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        var now = _g.Now;
        return Between(now.AddHours(1), now.AddDays(days));
    }

    /// <summary>A date that is before today in each time zone: 2 to <paramref name="days"/> + 1 days before the UTC date.</summary>
    public DateOnly PastDateOnly(int days = 365)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        var today = DateOnly.FromDateTime(_g.Now.UtcDateTime);
        return Between(today.AddDays(-1 - days), today.AddDays(-2));
    }

    /// <summary>A date that is after today in each time zone: 3 to <paramref name="days"/> + 2 days after the UTC date.</summary>
    public DateOnly FutureDateOnly(int days = 365)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        var today = DateOnly.FromDateTime(_g.Now.UtcDateTime);
        return Between(today.AddDays(3), today.AddDays(2).AddDays(days));
    }

    /// <inheritdoc cref="PastOffset"/>
    public DateTime Past(int days = 365) => PastOffset(days).UtcDateTime;

    /// <inheritdoc cref="FutureOffset"/>
    public DateTime Future(int days = 365) => FutureOffset(days).UtcDateTime;

    /// <inheritdoc cref="PastOffset"/>
    public DateTime Recent(int days = 1) => Past(days);

    /// <inheritdoc cref="PastOffset"/>
    public DateTimeOffset RecentOffset(int days = 1) => PastOffset(days);

    /// <inheritdoc cref="PastDateOnly"/>
    public DateOnly RecentDateOnly(int days = 1) => PastDateOnly(days);

    /// <inheritdoc cref="FutureOffset"/>
    public DateTime Soon(int days = 1) => Future(days);

    /// <inheritdoc cref="FutureOffset"/>
    public DateTimeOffset SoonOffset(int days = 1) => FutureOffset(days);

    /// <inheritdoc cref="FutureDateOnly"/>
    public DateOnly SoonDateOnly(int days = 1) => FutureDateOnly(days);

    /// <summary>
    /// A whole millisecond in the range, in UTC. Both bounds are included. When the range holds no whole millisecond, the
    /// result is <paramref name="from"/>.
    /// </summary>
    public DateTimeOffset Between(DateTimeOffset from, DateTimeOffset to)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(to, from);

        // The first is rounded up and the last is rounded down, so the result cannot leave the range.
        var first = (from.UtcTicks + TimeSpan.TicksPerMillisecond - 1) / TimeSpan.TicksPerMillisecond;
        var last = to.UtcTicks / TimeSpan.TicksPerMillisecond;
        return first > last
            ? from.ToUniversalTime()
            : new DateTimeOffset(_g.Random.Long(first, last) * TimeSpan.TicksPerMillisecond, TimeSpan.Zero);
    }

    /// <inheritdoc cref="Between(DateTimeOffset, DateTimeOffset)"/>
    /// <remarks>A bound with no kind counts as UTC. A local bound throws.</remarks>
    public DateTime Between(DateTime from, DateTime to) => Between(Utc(from), Utc(to)).UtcDateTime;

    /// <summary>A date in the range. Both bounds are included.</summary>
    public DateOnly Between(DateOnly from, DateOnly to)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(to, from);
        return DateOnly.FromDayNumber(_g.Random.Int(from.DayNumber, to.DayNumber));
    }

    // A comparison of two DateTime values ignores the kind. If a local bound became UTC, a test that compares the result
    // with that bound would pass or fail by the time zone of the machine.
    private static DateTimeOffset Utc(DateTime bound, [CallerArgumentExpression(nameof(bound))] string? name = null)
        => bound.Kind == DateTimeKind.Local
            ? throw new ArgumentException("The time is local. Use a UTC time or a DateTimeOffset.", name)
            : new DateTimeOffset(bound.Ticks, TimeSpan.Zero);
}
