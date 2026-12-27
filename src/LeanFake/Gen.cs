using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace LeanFake;

/// <summary>
/// A source of test values. A <see cref="Gen"/> with a seed gives the same values on each run and belongs to one thread.
/// <see cref="Shared"/> gives new values on each run, and any thread can use it.
/// </summary>
public sealed class Gen
{
    [ThreadStatic] private static ulong t_state;
    [ThreadStatic] private static bool t_started;

    private readonly bool _usesThreadState;
    private readonly DateTimeOffset _now;
    private ulong _state;

    /// <summary>Makes a deterministic source. Equal arguments give equal values in the same order.</summary>
    /// <param name="seed">The start of the sequence.</param>
    /// <param name="now">The time that <see cref="Now"/> and each relative date use. The source never reads a clock.</param>
    public Gen(ulong seed, DateTimeOffset now)
    {
        _state = seed;
        _now = now.ToUniversalTime();
    }

    private Gen(DateTimeOffset now)
    {
        _usesThreadState = true;
        _now = now.ToUniversalTime();
    }

    /// <summary>
    /// One instance for all threads. Each thread has its own state, which starts from the entropy of the operating system.
    /// </summary>
    public static Gen Shared { get; } = new(now: default);

    /// <summary>
    /// A source with the random values of <see cref="Shared"/> and a fixed <see cref="Now"/>. Any thread can use it.
    /// A test with a frozen clock passes the time of that clock.
    /// </summary>
    public static Gen At(DateTimeOffset now) => new(now);

    /// <summary>
    /// The fixed time of this source in UTC. <see cref="Shared"/> has no fixed time and reads the UTC clock on each call,
    /// but a recipe reads it once for each object.
    /// </summary>
    public DateTimeOffset Now => this == Shared ? DateTimeOffset.UtcNow : _now;

    public NameGen Name => new(this);
    public InternetGen Internet => new(this);
    public RandomGen Random => new(this);
    public CommerceGen Commerce => new(this);
    public CompanyGen Company => new(this);
    public FinanceGen Finance => new(this);
    public LoremGen Lorem => new(this);
    public HackerGen Hacker => new(this);
    public AddressGen Address => new(this);
    public DateGen Date => new(this);

    /// <summary>Picks one of the arguments.</summary>
    public T PickRandom<T>(params ReadOnlySpan<T> items) => items[Index(items.Length)];

    /// <summary>Picks one item of the array.</summary>
    [OverloadResolutionPriority(1)]
    public T PickRandom<T>(T[] items) => items[Index(items.Length)];

    /// <summary>Picks one item of the list.</summary>
    // Without the priority, PickRandom(list) picks the params overload and returns the list itself.
    [OverloadResolutionPriority(1)]
    public T PickRandom<T>(IReadOnlyList<T> items) => items[Index(items.Count)];

    /// <summary>Picks one item of the collection. It reads the complete collection once.</summary>
    [OverloadResolutionPriority(1)]
    public T PickRandom<T>(IEnumerable<T> items) => PickRandom(items as IReadOnlyList<T> ?? [.. items]);

    /// <summary>Returns the string, because it is the only item.</summary>
    // A string is also a sequence of characters. Without this overload, PickRandom("abc") returns a character.
    [EditorBrowsable(EditorBrowsableState.Never)]
    [OverloadResolutionPriority(1)]
    public string PickRandom(string item) => PickRandom<string>(item);

    /// <summary>Picks <paramref name="count"/> different items of the list, in a random order.</summary>
    public T[] PickRandom<T>(IReadOnlyList<T> items, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, items.Count);

        T[] pool = [.. items];
        for (var i = 0; i < count; i++)
        {
            var other = i + (int)Below((ulong)(pool.Length - i));
            (pool[i], pool[other]) = (pool[other], pool[i]);
        }
        return pool[..count];
    }

    // SplitMix64. Threads share the increment and differ in the 64-bit start, so two streams do not meet in practice.
    internal ulong Next()
    {
        if (!_usesThreadState)
            return Mix(_state += 0x9E3779B97F4A7C15);

        if (!t_started)
            Start();
        return Mix(t_state += 0x9E3779B97F4A7C15);
    }

    /// <summary>A value from 0 to <paramref name="bound"/> - 1, each with the same chance (Lemire's method).</summary>
    internal ulong Below(ulong bound)
    {
        var high = Math.BigMul(Next(), bound, out var low);
        if (low < bound)
        {
            var rejected = (0 - bound) % bound;
            while (low < rejected)
                high = Math.BigMul(Next(), bound, out low);
        }
        return high;
    }

    private int Index(int count)
    {
        if (count == 0)
            throw new ArgumentException("There is no item to pick from.");
        return (int)Below((ulong)count);
    }

    private static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Start()
    {
        Span<byte> entropy = stackalloc byte[sizeof(ulong)];
        RandomNumberGenerator.Fill(entropy);
        t_state = BitConverter.ToUInt64(entropy);
        t_started = true;
    }
}
