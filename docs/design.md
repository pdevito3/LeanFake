# LeanFake design

Goal: test data for .NET test suites that replaces Bogus and AutoBogus. No reflection, Native AOT, and at least 1000x faster than AutoBogus for "make a new faker, then generate one object", which is how the tests use it.

## Consumer code

```csharp
// Core: a rule is a pure function from a Gen to a value. The method name is the member that it fills.
public static class UserRules
{
    public static string FirstName(Gen g) => g.Name.FirstName();
    public static string Email(Gen g) => g.Internet.Email();
}

// A recipe. The generator writes the other part. Rules in the class win over rules in the listed types,
// an earlier listed type wins over a later one, and a member with no rule gets a value for its type.
[Fake<UserForCreation>(typeof(UserRules))]
public sealed partial class FakeUserForCreation
{
    private static string? Id(Gen g) => null;
}

// Shell
var user  = FakeUserForCreation.New.Create();
var admin = FakeUserForCreation.New.WithRole("Admin").WithEmail(g => g.Internet.Email()).Create();
var three = FakeUserForCreation.New.WithTenantId(tenant.Id).CreateMany(3);
var same  = FakeUserForCreation.New.Create(new Gen(seed: 42, now));   // pure: same recipe, seed, and now give an equal object
```

## Generated part

```csharp
sealed partial class FakeUserForCreation
{
    public static FakeUserForCreation New { get; }              // one shared immutable instance
    public FakeUserForCreation WithRole(string value);          // returns a changed copy, never mutates
    public FakeUserForCreation WithRole(Func<Gen, string> rule);
    public UserForCreation Create();                            // shell: Create(Gen.Shared)
    public UserForCreation Create(Gen g);                       // core
    public UserForCreation[] CreateMany(int count);
    public UserForCreation[] CreateMany(int count, Gen g);
}
```

- One `Slot<P>` (value or rule, or unset) for each member. `Create` is one `new T(...) { A = ..., B = ... }`. An unset slot calls the rule method directly, not through a delegate.
- `WithId(null)` and `WithRoles(["Admin"])` and `WithRoles([])` must compile with no cast. The value overload has `[OverloadResolutionPriority(1)]`.
- Works for classes, records, positional records, structs, `init`, `required`, and constructor parameters. A member that a constructor parameter fills is not set twice. Get-only and inaccessible members are skipped.

## Gen

- `new Gen(ulong seed, DateTimeOffset now)` is a deterministic source (SplitMix64). It never reads a clock or other randomness.
- `Gen.Shared` works like `Random.Shared`: one instance that any thread can use and that a static field can hold. Its state is per thread, and each thread starts from OS entropy. Its `Now` is the UTC clock.
- The vocabulary keeps the Bogus names, and contains only what the test suites that it was made for use: `Name.{FirstName,LastName,FullName}`, `Internet.{Email,UserName,DomainWord}`, `Random.{Int,Long,Guid,Bool,AlphaNumeric}` with inclusive bounds as in Bogus, `PickRandom` (params, or any collection), `Commerce.ProductName`, `Company.CompanyName`, `Finance.AccountName`, `Lorem.{Word,Sentence,Letter}`, `Hacker.{Noun,Adjective}`, `Address.City`, `Date.SoonOffset(days)`. `Random.Number` becomes `Random.Int`.
- Emails and user names hold enough random digits that 100,000 values from one Gen have very few repeats. Emails use reserved domains (`example.com`, `example.org`, `example.net`).
- The word lists are original to this repo, not copied from Bogus. ASCII only.

## Value for a member with no rule

string, all numeric types, bool, char, Guid, DateTime (UTC), DateTimeOffset (UTC), DateOnly, TimeOnly, TimeSpan, Uri, enums (a declared member), `Nullable<V>` (a value), arrays, the common list, set, and dictionary types and their interfaces (one item), and nested classes, records, and structs (built the same way). When a type contains itself, the nested member is null or an empty collection.

## Diagnostics (all errors, reported at the recipe)

- A member needs a value and the generator cannot make one (interface, abstract type, no accessible constructor, a cycle that cannot be null). The message names the member and says to add a rule.
- A rule method in the recipe class (`static`, one `Gen` parameter) that names no member of the target.
- A rule whose return type does not convert to the type of its member, or can return null for a member that is not nullable.
- A recipe that is not `partial`, or is generic, or nested in a type that is not partial.

## Projects

- `src/LeanFake` (net10.0, `IsAotCompatible`, no package dependencies), which packs the generator in `analyzers/dotnet/cs`.
- `src/LeanFake.Generator` (netstandard2.0, incremental, value-equatable models, no symbols or syntax held in the pipeline).
- `tests/LeanFake.Tests` (TUnit), `tests/LeanFake.AotSmoke` (console app, `PublishAot`), `benchmarks/LeanFake.Benchmarks`.
- `BannedApiAnalyzers` bans `System.Reflection` and `System.Activator` in the library as errors. Warnings are errors.

## Measured before the design (with a prototype that is now deleted)

M1 Max, .NET 11, 61 interleaved runs, busy machine, 8-member record. Medians: AutoBogus new and generate 621,957 ns. Recipe 80 ns. A cached AutoBogus faker takes 3,183 ns, so that case is about 40x and cannot be 1000x: one GUID string alone takes 11 ns.

## Rejected

- `RuleFor(x => x.Email, rule)` with a generated member map. Call sites stay the same, but it took 170 ns, needs a delegate for each rule on each construction, and is mutable.
- Interceptors for `AutoFaker.Generate<T>()`. No repo uses that call.
- Locales, rule sets, configurable depth and repeat count. No repo needs them.
