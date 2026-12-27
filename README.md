# LeanFake

LeanFake makes test data for .NET. You declare a recipe for a type, and a source generator writes the code that builds the object. It uses no reflection, works with Native AOT, and has no dependencies. It replaces Bogus and AutoBogus in test suites that make a new faker for each object.

## Install

LeanFake needs .NET 10 or later and C# 13 or later.

```bash
dotnet add package LeanFake
```

## Use it

A rule is a static method that takes a `Gen`. Its name is the name of the member that it fills.

```csharp
using LeanFake;

public static class UserRules
{
	public static string FirstName(Gen g) => g.Name.FirstName();
	public static string Email(Gen g) => g.Internet.Email();
}

[Fake<UserForCreation>(typeof(UserRules))]
public sealed partial class FakeUserForCreation
{
	private static string? Id(Gen g) => null;
}
```

The generator writes `New`, `Create`, `CreateMany`, and two `With` methods for each member.

```csharp
var user  = FakeUserForCreation.New.Create();
var admin = FakeUserForCreation.New.WithRole("Admin").WithEmail(g => g.Internet.Email()).Create();
var three = FakeUserForCreation.New.WithTenantId(tenant.Id).CreateMany(3);
var same  = FakeUserForCreation.New.Create(new Gen(seed: 42, now));
```

- **Rules.** A rule in the recipe wins over the listed types. An earlier listed type wins over a later one.
- **Members with no rule.** Each one gets a value for its type: a random string, a positive number, a UTC date from 2000 to 2019, a declared enum member, a collection with one item, or a nested object. When a type contains itself, the nested member is null or an empty collection.
- **Overrides.** `With` returns a changed copy. The recipe itself never changes, so tests can share it.
- **Seeds.** The same recipe, seed, and time give the same values, as long as your own rules read only the `Gen`.
- **Threads.** Any thread can use `Gen.Shared`, also from a static field. A `Gen` with a seed belongs to one thread.

A mistake is a build error at the recipe:

| ID | Cause |
| --- | --- |
| `LEANFAKE001` | The class cannot be a recipe, for example because it is not `partial`. |
| `LEANFAKE002` | A member needs a rule, because LeanFake cannot make a value for it. An interface is one example. |
| `LEANFAKE003` | A rule in the recipe names no member that a recipe can set. |
| `LEANFAKE004` | A rule does not fit its member: the type does not convert, the rule can return null, or the recipe cannot access it. |

## Dates

A test that compares a fake date with the clock, or with the same value from the database, does not depend on when or where it runs.

| Method | Result |
| --- | --- |
| `Past(days = 365)`, `Recent(days = 1)` | A time from `days` days to 1 hour before `g.Now` |
| `Soon(days = 1)`, `Future(days = 365)` | A time from 1 hour to `days` days after `g.Now` |
| `PastDateOnly`, `RecentDateOnly` | A date that is before today in each time zone: at least 2 days before the UTC date |
| `SoonDateOnly`, `FutureDateOnly` | A date that is after today in each time zone: at least 3 days after the UTC date |
| `Between(from, to)` | A value in the range, with both bounds included |

`Past`, `Recent`, `Soon`, and `Future` return a UTC `DateTime`. `PastOffset`, `RecentOffset`, `SoonOffset`, and `FutureOffset` return a `DateTimeOffset` with offset zero. `Between` takes and returns a `DateTime`, a `DateTimeOffset`, or a `DateOnly`. It throws for a `DateTime` of kind `Local`. To compare with today, use a `DateOnly` method, because a `Recent` time can be from today.

- **One time for each object.** `Create` reads the clock once, and `CreateMany` reads it once for each item. A nested recipe has the same `g.Now` when the rule passes its source: `FakeAddress.New.Create(g)`.
- **Whole milliseconds.** Postgres and JSON do not change a generated time. If `Between` has no whole millisecond in its range, it returns `from`. `g.Now` itself keeps the full precision of the clock.
- **Members with no rule.** Their dates are from 2000 to 2019 and do not depend on the clock. They are in the past for each clock from 2020 on.

Two limits remain:

- **A frozen clock needs `Gen.At`.** LeanFake cannot see the clock of your test, so pass its time. The other values stay random.

  ```csharp
  var user = FakeUser.New.Create(Gen.At(clock.GetUtcNow()));
  ```

- **Independent dates have no order.** `Past` and `Recent` can overlap. For an order, use `Between`, or make the second date from the first.

## Port a Bogus fake

1. In each shared rule class, replace the parameter type `Faker` with `Gen`, and `using Bogus;` with `using LeanFake;`.
2. Replace the `AutoFaker<T>` base class with the attribute, and list the rule classes in it.
3. Delete each `RuleFor` that only calls a shared rule with the name of the member. Turn each other `RuleFor` into a static method.
4. Replace the calls in the tests as the table shows.
5. Delete the `AutoFaker.Configure` call.

```csharp
// Before
public sealed class FakeUserForCreation : AutoFaker<UserForCreation>
{
	public FakeUserForCreation()
	{
		RuleFor(x => x.Id, _ => null);
		RuleFor(x => x.FirstName, UserRules.FirstName);
		RuleFor(x => x.Email, UserRules.Email);
	}
}

// After
[Fake<UserForCreation>(typeof(UserRules))]
public sealed partial class FakeUserForCreation
{
	private static string? Id(Gen g) => null;
}
```

| Bogus | LeanFake |
| --- | --- |
| `new FakeUser().Generate()` | `FakeUser.New.Create()` |
| `new FakeUser().Generate(3)` | `FakeUser.New.CreateMany(3)` |
| `.RuleFor(x => x.Role, "Admin")` or `.RuleFor(x => x.Role, _ => "Admin")` | `.WithRole("Admin")` |
| `.RuleFor(x => x.Email, f => f.Internet.Email())` | `.WithEmail(g => g.Internet.Email())` |
| `static readonly Faker Faker = new();` | `static readonly Gen Faker = Gen.Shared;` |
| `f.Random.Number(1, 20)` | `g.Random.Int(1, 20)` |
| `f.Date.Past(2)`, `f.Date.Future(2)` (years) | `g.Date.Past(730)`, `g.Date.Future(730)` (days) |
| `f.Date.BetweenOffset(a, b)`, `f.Date.BetweenDateOnly(a, b)` | `g.Date.Between(a, b)` |
| A fake with a constructor parameter, `new FakeClaim(token)` | `FakeClaim.New.WithToken(token)` |

Two differences can change a test:

- `RuleFor` changes the faker, and `With` does not. Write `recipe = recipe.WithRole("Admin");`, because a call that drops the result has no effect. The .NET analyzers report such a call as `CA1806`, which is a warning when `AnalysisMode` is `Recommended`.
- Each rule makes its value alone. `Email` does not contain the `FirstName` of the same object.

`Gen` has only these methods: `Name.{FirstName,LastName,FullName}`, `Internet.{Email,UserName,DomainWord}`, `Random.{Int,Long,Guid,Bool,AlphaNumeric}`, `PickRandom`, `Commerce.ProductName`, `Company.CompanyName`, `Finance.AccountName`, `Lorem.{Word,Sentence,Letter}`, `Hacker.{Noun,Adjective}`, `Address.City`, and the `Date` methods in [Dates](#dates). The bounds of `Int` and `Long` are inclusive, as in Bogus.

## Benchmark

Each side makes the same record of 8 strings with equivalent rules. AutoBogus has the configuration of the test suites that LeanFake was made for: `WithRecursiveDepth(3)`, `WithTreeDepth(1)`, `WithRepeatCount(1)`.

| Case | AutoBogus | LeanFake | Ratio | AutoBogus memory | LeanFake memory |
| --- | ---: | ---: | ---: | ---: | ---: |
| New faker, generate one | 626,892 ns (596,955 to 1,326,575) | 151 ns (145 to 342) | 4,162x | 786,105 B | 376 B |
| New faker, 2 overrides, generate one | 627,680 ns (593,292 to 1,327,920) | 175 ns (170 to 842) | 3,592x | 786,157 B | 704 B |
| No rules, new faker, generate one | 663,702 ns (611,640 to 1,479,305) | 366 ns (350 to 836) | 1,813x | 823,921 B | 512 B |
| Cached faker, generate one | 3,200 ns (2,956 to 6,296) | 149 ns (144 to 532) | **21x** | 6,329 B | 376 B |

The ratio is large because a new AutoBogus faker costs about 0.6 ms and a LeanFake recipe is one shared object. If you cache the Bogus faker, that cost goes away and the ratio is 21x. LeanFake then spends most of its time on the text of the GUID, the email, and the user name.

Conditions: AutoBogusLifesupport 2.14.0, Bogus 35.6.1, .NET 10.0.16 with the JIT, Apple M1 Max, macOS 27. The numbers are the median and the range of 61 rounds. Each round runs all sides in turn, because the machine was busy (load average about 310 on 10 cores). Run it on your machine:

```bash
dotnet run -c Release --project benchmarks/LeanFake.Benchmarks
```

## License

MIT
