using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using System.Runtime.InteropServices;
using AutoBogus;
using LeanFake.Benchmarks;

// The machine can be busy, so each round measures every side once, one directly after the other. Both sides of a case
// then see the same noise. The report gives the median of the rounds and their range. It gives the ratio two times, because
// other processes slow the long AutoBogus rounds more than the short LeanFake rounds. The fastest rounds have the least
// noise, so the second ratio is the careful one.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var rounds = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 61;
const double Target = 1000;

// The configuration of the three test suites.
AutoFaker.Configure(b => b.WithDateTimeKind(DateTimeKind.Utc).WithRecursiveDepth(3).WithTreeDepth(1).WithRepeatCount(1));

var cached = new BogusUser();
Case[] cases =
[
    new("New faker + generate",
        new(40, () => new BogusUser().Generate()),
        new(40_000, () => LeanUser.New.Create())),
    new("New faker + 2 overrides + generate",
        new(40, () => new BogusUser().RuleFor(x => x.Email, _ => "a@example.com").RuleFor(x => x.Role, _ => "Admin").Generate()),
        new(40_000, () => LeanUser.New.WithEmail("a@example.com").WithRole("Admin").Create())),
    new("Cached faker + generate",
        new(2_000, () => cached.Generate()),
        new(40_000, () => LeanUser.New.Create())),
    new("No rules, new faker + generate",
        new(40, () => new BogusUserWithNoRules().Generate()),
        new(40_000, () => LeanUserWithNoRules.New.Create())),
];

Console.WriteLine($"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}, "
    + $"{RuntimeInformation.ProcessArchitecture}, {Environment.ProcessorCount} cores, server GC {GCSettings.IsServerGC}, "
    + $"{rounds} rounds");
Console.WriteLine($"AutoBogus sample: {cases[0].Bogus.Make()}");
Console.WriteLine($"LeanFake sample:  {cases[0].Lean.Make()}");

// Tiered compilation needs many calls and some time in the background before the code is final.
for (var i = 0; i < 40; i++)
{
    foreach (var side in cases.SelectMany(c => c.Sides))
        side.Run(Math.Max(20, side.Calls / 10));
    Thread.Sleep(50);
}

for (var i = 0; i < rounds; i++)
{
    foreach (var side in cases.SelectMany(c => c.Sides))
        side.Measure();
}

Console.WriteLine();
Console.WriteLine("| Case | Library | Median | Range | Allocated | Ratio of medians | Ratio of fastest rounds |");
Console.WriteLine("| --- | --- | ---: | ---: | ---: | ---: | ---: |");
foreach (var (name, bogus, lean) in cases)
{
    Console.WriteLine($"| {name} | AutoBogus | {bogus.Report} | | |");
    Console.WriteLine($"| | LeanFake | {lean.Report} | {Ratio(bogus.Median / lean.Median)} | {Ratio(bogus.Fastest / lean.Fastest)} |");
}
Console.WriteLine();
Console.WriteLine($"Objects made and checked in the measured rounds: {cases.SelectMany(c => c.Sides).Sum(s => s.Checked):N0}");

static string Ratio(double ratio) => $"{ratio:N0}x{(ratio < Target ? " (below 1000x)" : "")}";

internal sealed record Case(string Name, Side Bogus, Side Lean)
{
    public Side[] Sides => [Bogus, Lean];
}

/// <summary>One library in one case. A round makes <see cref="Calls"/> objects, and a check reads each object.</summary>
internal sealed class Side(int calls, Func<UserForCreation> make)
{
    private readonly List<double> _nanoseconds = [];
    private double _bytes;

    public int Calls => calls;
    public Func<UserForCreation> Make => make;
    public long Checked { get; private set; }

    public double Median => _nanoseconds.Order().ElementAt(_nanoseconds.Count / 2);
    public double Fastest => _nanoseconds.Min();
    public string Report => $"{Median:N0} ns | {Fastest:N0} to {_nanoseconds.Max():N0} ns | {_bytes:N0} B";

    public void Measure()
    {
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        Run(calls);
        _nanoseconds.Add(Stopwatch.GetElapsedTime(start).TotalNanoseconds / calls);
        _bytes = (GC.GetAllocatedBytesForCurrentThread() - bytes) / (double)calls;
        Checked += calls;
    }

    public void Run(int count)
    {
        for (var i = 0; i < count; i++)
        {
            var user = make();
            if (user is not { TenantId.Length: > 0, FirstName.Length: > 0, LastName.Length: > 0, Identifier.Length: > 0,
                Email.Length: > 0, Username.Length: > 0, Role.Length: > 0 })
                throw new InvalidOperationException($"An object is not complete: {user}");
        }
    }
}
