# LeanFake dates

Addition to design.md. Where the two differ, this file wins. Goal: a test that compares a fake date with "now", "today", another fake date, or a value read back from the database never fails because of when or where it runs.

## API

`g.Date` has four relative families and one range. Each relative family has a `DateTime`, a `DateTimeOffset`, and a `DateOnly` form, with the Bogus names: `Past`, `PastOffset`, `PastDateOnly`, and the same for `Recent`, `Soon`, `Future`. `Past` and `Future` take `days = 365`. `Recent` and `Soon` take `days = 1`. `days` less than 1 throws. `Between(from, to)` is inclusive for all three types, and throws when `to` is before `from`.

## Guarantees

| Cause of a flaky test | Rule |
|---|---|
| The clock moves between the fake and the assertion, or the clock of a container differs | Past and Recent instants are at least 1 hour before `g.Now`. Soon and Future instants are at least 1 hour after it. The far bound is `days` from `g.Now`. |
| "Today" differs by time zone (UTC-12 to UTC+14), or midnight passes during the test | Past and Recent dates are in [today - 1 - days, today - 2]. Soon and Future dates are in [today + 3, today + 2 + days]. "today" is the UTC date of `g.Now`. |
| Two members of one object read the clock at different times | `Create()`, `Create(Gen.Shared)`, and each item of `CreateMany` read the clock once, before the first rule. `g.Now` does not change while one object is built, nested objects included. |
| The test has a frozen clock, but the fake uses the real one | The static `Gen.At(now)` gives the entropy of `Gen.Shared` with a fixed `Now`, and any thread can use it. `Create(Gen.At(clock.GetUtcNow()))` is the documented form. `now` with an offset is converted to UTC. |
| Postgres keeps microseconds and JavaScript keeps milliseconds, but .NET keeps 100 ns | Each generated time is a whole millisecond, so a round trip gives an equal value. This includes values for members with no rule. `Between` returns `from` when no whole millisecond is in the range. |
| Npgsql rejects a local time, or a DST change makes a local time invalid | `DateTime` has `Kind.Utc`, and `DateTimeOffset` has offset zero. No API makes a local time. |
| A date member with no rule lands near now | Its value is in 2000-01-01 to 2019-12-31, and does not depend on the clock. It is always in the past. |
| Leap days | All offsets are in days, never in years or months. |

Not guaranteed, and said in the README: `Past` and `Recent` can overlap, so two independent rules do not give an order. For an order, use `Between`, or set the second value from the first.

## Tests

Test the pure core at the edges, not with sleeps or a loop over the real clock. For fixed `Now` values (one tick before and after UTC midnight, 29 February, 31 December, a value with sub-millisecond ticks, a value with a +14:00 offset), run many seeds and assert each guarantee. For dates, assert past and future against the local date in UTC-12 and UTC+14, both at `Now` and one hour later. Test that the near and far bounds are reachable. Test that all relative members of one object agree with one `Now`.
