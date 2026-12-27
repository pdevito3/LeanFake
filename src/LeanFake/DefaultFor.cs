using System.ComponentModel;
using System.Numerics;

namespace LeanFake;

/// <summary>
/// Generated code uses this type. It holds the value of each type for a member with no rule. Numbers are positive, so a
/// sum does not overflow and a "greater than zero" check passes.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class DefaultFor
{
    private const int MaxNumber = 1_000_000;
    private static readonly DateTimeOffset FirstDefault = new(2000, 1, 1, 0, 0, 0, System.TimeSpan.Zero);
    private static readonly DateTimeOffset LastDefault = new(2019, 12, 31, 23, 59, 59, 999, System.TimeSpan.Zero);

    public static string String(Gen g) => g.Random.AlphaNumeric(12);
    public static char Char(Gen g) => (char)g.Random.Int('a', 'z');
    public static bool Boolean(Gen g) => g.Random.Bool();
    public static Guid Guid(Gen g) => g.Random.Guid();
    public static Uri Uri(Gen g) => new($"https://example.com/{String(g)}");

    public static sbyte SByte(Gen g) => (sbyte)g.Random.Int(1, sbyte.MaxValue);
    public static byte Byte(Gen g) => (byte)g.Random.Int(1, byte.MaxValue);
    public static short Int16(Gen g) => (short)g.Random.Int(1, short.MaxValue);
    public static ushort UInt16(Gen g) => (ushort)g.Random.Int(1, ushort.MaxValue);
    public static int Int32(Gen g) => g.Random.Int(1, MaxNumber);
    public static uint UInt32(Gen g) => (uint)Int32(g);
    public static long Int64(Gen g) => Int32(g);
    public static ulong UInt64(Gen g) => (ulong)Int32(g);
    public static nint IntPtr(Gen g) => Int32(g);
    public static nuint UIntPtr(Gen g) => (nuint)Int32(g);
    public static Int128 Int128(Gen g) => Int32(g);
    public static UInt128 UInt128(Gen g) => (UInt128)Int32(g);
    public static BigInteger BigInteger(Gen g) => Int32(g);
    public static decimal Decimal(Gen g) => new(Int32(g), 0, 0, isNegative: false, scale: 2);
    public static double Double(Gen g) => Int32(g) / 100d;
    public static float Single(Gen g) => Int32(g) / 100f;
    public static Half Half(Gen g) => (Half)(g.Random.Int(1, 10_000) / 100f);

    /// <summary>A UTC time from 2000 to 2019. It does not depend on <see cref="Gen.Now"/>.</summary>
    public static DateTimeOffset DateTimeOffset(Gen g) => g.Date.Between(FirstDefault, LastDefault);

    public static DateTime DateTime(Gen g) => DateTimeOffset(g).UtcDateTime;
    public static DateOnly DateOnly(Gen g) => System.DateOnly.FromDateTime(DateTime(g));
    public static TimeOnly TimeOnly(Gen g) => System.TimeOnly.FromDateTime(DateTime(g));

    /// <summary>One second to one day.</summary>
    public static TimeSpan TimeSpan(Gen g) => System.TimeSpan.FromSeconds(g.Random.Int(1, 86_400));
}
