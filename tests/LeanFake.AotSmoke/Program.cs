using System.Runtime.CompilerServices;
using LeanFake;

// A native binary has no JIT, so this program proves that the generated code needs none.
var now = new DateTimeOffset(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);
var order = FakeOrder.New.WithStatus(Status.Paid).Create(new Gen(42, now));
var again = FakeOrder.New.WithStatus(Status.Paid).Create(new Gen(42, now));
var shared = FakeOrder.New.WithNote(null).WithTags([]).CreateMany(2);

Console.WriteLine($"Native code: {!RuntimeFeature.IsDynamicCodeSupported}");
Print("Seed 42", order);
Print("Seed 42 again", again);
foreach (var item in shared)
    Print("Shared", item);

(string Name, bool Passed)[] checks =
[
    ("the binary is native", !RuntimeFeature.IsDynamicCodeSupported),
    ("equal seeds give equal objects", Describe(order) == Describe(again)),
    ("the override wins", order.Status == Status.Paid),
    ("the rule fills its member", order.Email.Contains("@example.", StringComparison.Ordinal)),
    ("the nested record is filled", order.ShipTo.City.Length > 0),
    ("the collections have one item", order is { Tags.Count: 1, Prices.Count: 1 }),
    ("the date is before now", order.PlacedAt < now),
    ("a null override stays null", shared.All(o => o.Note is null)),
    ("an empty override stays empty", shared.All(o => o.Tags.Count == 0)),
    ("shared objects differ", shared[0].Id != shared[1].Id),
];
foreach (var (name, _) in checks.Where(c => !c.Passed))
    Console.Error.WriteLine($"FAILED: {name}");
Console.WriteLine($"{checks.Count(c => c.Passed)} of {checks.Length} checks passed");
return checks.All(c => c.Passed) ? 0 : 1;

static void Print(string title, Order order) => Console.WriteLine($"{title}: {Describe(order)}");

static string Describe(Order o) => $"{o.Id} {o.Email} {o.Status} {o.PlacedAt:O} note={o.Note ?? "null"} "
    + $"city={o.ShipTo.City} tags=[{string.Join(", ", o.Tags)}] prices=[{string.Join(", ", o.Prices)}]";

internal enum Status { Draft, Paid, Shipped }

internal sealed record Address(string City, string Street);

internal sealed record Order(Guid Id, string Email, Status Status, Address ShipTo, IReadOnlyList<string> Tags)
{
    public string? Note { get; init; }
    public required DateTimeOffset PlacedAt { get; init; }
    public Dictionary<string, decimal> Prices { get; init; } = [];
}

[Fake<Order>]
internal sealed partial class FakeOrder
{
    private static string Email(Gen g) => g.Internet.Email();
}
