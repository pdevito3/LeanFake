using Shouldly;

namespace LeanFake.Tests;

public sealed record Appointment(
    DateTimeOffset FirstNow, DateTimeOffset Booked, DateTime Confirmed, DateOnly Birthday, DateTimeOffset Starts, DateTime Ends,
    DateOnly Expires, Reminder Reminder, DateTimeOffset LastNow);

public sealed record Reminder(DateTimeOffset Now, DateTimeOffset SendAt);

[Fake<Reminder>]
public sealed partial class FakeReminder
{
    private static DateTimeOffset Now(Gen g) => DateTests.NowThenWaitForTheClock(g);
    private static DateTimeOffset SendAt(Gen g) => g.Date.SoonOffset();
}

[Fake<Appointment>]
public sealed partial class FakeAppointment
{
    private static DateTimeOffset FirstNow(Gen g) => DateTests.NowThenWaitForTheClock(g);
    private static DateTimeOffset Booked(Gen g) => g.Date.PastOffset();
    private static DateTime Confirmed(Gen g) => g.Date.Recent();
    private static DateOnly Birthday(Gen g) => g.Date.PastDateOnly();
    private static DateTimeOffset Starts(Gen g) => g.Date.SoonOffset();
    private static DateTime Ends(Gen g) => g.Date.Future();
    private static DateOnly Expires(Gen g) => g.Date.SoonDateOnly();
    private static Reminder Reminder(Gen g) => FakeReminder.New.Create(g);
    private static DateTimeOffset LastNow(Gen g) => g.Now;
}

public class DateTests
{
    private const int Seeds = 2_000;

    // The first random number of these seeds is almost 0 and almost 2^64, so the first date is the lowest and the highest.
    private const ulong LowestSeed = 0x7AF8EED8E1B6A176;
    private const ulong HighestSeed = 0xC1AD353D8245F667;

    private static readonly DateTimeOffset Midnight = new(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);

    public static IEnumerable<DateTimeOffset> EdgeTimes() =>
    [
        Midnight.AddTicks(-1),
        Midnight,
        Midnight.AddTicks(1),
        new(2028, 2, 29, 12, 0, 0, TimeSpan.Zero),
        new(2026, 12, 31, 23, 59, 59, TimeSpan.Zero),
        new DateTimeOffset(2026, 6, 15, 10, 30, 0, 123, TimeSpan.Zero).AddTicks(4_567),
        new(2027, 1, 1, 5, 0, 0, TimeSpan.FromHours(14)),
    ];

    [Test]
    [MethodDataSource(nameof(EdgeTimes))]
    public void A_relative_time_is_at_least_one_hour_and_at_most_the_days_from_now(DateTimeOffset now)
    {
        foreach (var seed in (ulong[])[LowestSeed, HighestSeed, .. Enumerable.Range(0, Seeds).Select(i => (ulong)i)])
        {
            foreach (var days in (int[])[1, 30, 365])
            {
                Gen New() => new(seed, now);
                Instant(New().Date.PastOffset(days)).ShouldBeInRange(now.AddDays(-days), now.AddHours(-1));
                Instant(New().Date.Past(days)).ShouldBeInRange(now.AddDays(-days), now.AddHours(-1));
                Instant(New().Date.RecentOffset(days)).ShouldBeInRange(now.AddDays(-days), now.AddHours(-1));
                Instant(New().Date.Recent(days)).ShouldBeInRange(now.AddDays(-days), now.AddHours(-1));
                Instant(New().Date.SoonOffset(days)).ShouldBeInRange(now.AddHours(1), now.AddDays(days));
                Instant(New().Date.Soon(days)).ShouldBeInRange(now.AddHours(1), now.AddDays(days));
                Instant(New().Date.FutureOffset(days)).ShouldBeInRange(now.AddHours(1), now.AddDays(days));
                Instant(New().Date.Future(days)).ShouldBeInRange(now.AddHours(1), now.AddDays(days));
            }
        }
    }

    [Test]
    [MethodDataSource(nameof(EdgeTimes))]
    public void A_relative_date_is_past_or_future_in_each_time_zone_also_one_hour_later(DateTimeOffset now)
    {
        DateOnly[] localDates = [.. from time in (DateTimeOffset[])[now, now.AddHours(1)]
                                    from offset in (int[])[-12, 0, 14]
                                    select DateOnly.FromDateTime(time.ToOffset(TimeSpan.FromHours(offset)).DateTime)];
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        // Three days give three possible dates, so the seeds reach both bounds.
        DateOnly[] past = [today.AddDays(-4), today.AddDays(-3), today.AddDays(-2)];
        DateOnly[] future = [today.AddDays(3), today.AddDays(4), today.AddDays(5)];
        past.ShouldAllBe(date => date < localDates.Min());
        future.ShouldAllBe(date => date > localDates.Max());
        Dates(g => g.Date.PastDateOnly(3)).ShouldBe(past);
        Dates(g => g.Date.RecentDateOnly(3)).ShouldBe(past);
        Dates(g => g.Date.SoonDateOnly(3)).ShouldBe(future);
        Dates(g => g.Date.FutureDateOnly(3)).ShouldBe(future);

        IEnumerable<DateOnly> Dates(Func<Gen, DateOnly> make)
            => Enumerable.Range(0, Seeds).Select(seed => make(new Gen((ulong)seed, now))).Distinct().Order();
    }

    [Test]
    public void The_near_and_far_bounds_are_reachable_and_the_defaults_are_a_year_and_a_day()
    {
        static DateGen Lowest() => new Gen(LowestSeed, Midnight).Date;
        static DateGen Highest() => new Gen(HighestSeed, Midnight).Date;
        var today = new DateOnly(2026, 12, 25);

        (Lowest().PastOffset(), Highest().PastOffset()).ShouldBe((Midnight.AddDays(-365), Midnight.AddHours(-1)));
        (Lowest().RecentOffset(), Highest().RecentOffset()).ShouldBe((Midnight.AddDays(-1), Midnight.AddHours(-1)));
        (Lowest().SoonOffset(), Highest().SoonOffset()).ShouldBe((Midnight.AddHours(1), Midnight.AddDays(1)));
        (Lowest().FutureOffset(), Highest().FutureOffset()).ShouldBe((Midnight.AddHours(1), Midnight.AddDays(365)));

        (Lowest().Past(), Highest().Recent()).ShouldBe((Midnight.UtcDateTime.AddDays(-365), Midnight.UtcDateTime.AddHours(-1)));
        (Lowest().Recent(), Highest().Soon()).ShouldBe((Midnight.UtcDateTime.AddDays(-1), Midnight.UtcDateTime.AddDays(1)));
        Highest().Future().ShouldBe(Midnight.UtcDateTime.AddDays(365));

        (Lowest().PastDateOnly(), Highest().PastDateOnly()).ShouldBe((today.AddDays(-366), today.AddDays(-2)));
        (Lowest().RecentDateOnly(), Highest().RecentDateOnly()).ShouldBe((today.AddDays(-2), today.AddDays(-2)));
        (Lowest().SoonDateOnly(), Highest().SoonDateOnly()).ShouldBe((today.AddDays(3), today.AddDays(3)));
        (Lowest().FutureDateOnly(), Highest().FutureDateOnly()).ShouldBe((today.AddDays(3), today.AddDays(367)));
    }

    [Test]
    public void Fewer_than_one_day_throws()
    {
        var date = new Gen(1, Midnight).Date;

        foreach (var make in (Action[])[
            () => date.Past(0), () => date.PastOffset(0), () => date.PastDateOnly(0),
            () => date.Recent(0), () => date.RecentOffset(0), () => date.RecentDateOnly(0),
            () => date.Soon(0), () => date.SoonOffset(0), () => date.SoonDateOnly(0),
            () => date.Future(0), () => date.FutureOffset(0), () => date.FutureDateOnly(-1)])
            Should.Throw<ArgumentOutOfRangeException>(make);
    }

    [Test]
    public void Between_includes_both_bounds()
    {
        var g = new Gen(1, Midnight);
        var from = Midnight.UtcDateTime;
        var day = new DateOnly(2028, 2, 28);

        Values(() => g.Date.Between(Midnight, Midnight.AddMilliseconds(2)))
            .ShouldBe([Midnight, Midnight.AddMilliseconds(1), Midnight.AddMilliseconds(2)]);
        Values(() => g.Date.Between(from, from.AddMilliseconds(1))).ShouldBe([from, from.AddMilliseconds(1)]);
        Values(() => g.Date.Between(day, day.AddDays(2))).ShouldBe([day, new(2028, 2, 29), new(2028, 3, 1)]);
        g.Date.Between(day, day).ShouldBe(day);

        Should.Throw<ArgumentOutOfRangeException>(() => g.Date.Between(Midnight, Midnight.AddTicks(-1)));
        Should.Throw<ArgumentOutOfRangeException>(() => g.Date.Between(from, from.AddTicks(-1)));
        Should.Throw<ArgumentOutOfRangeException>(() => g.Date.Between(day, day.AddDays(-1)));

        static IEnumerable<T> Values<T>(Func<T> make) => Enumerable.Range(0, 200).Select(_ => make()).Distinct().Order();
    }

    [Test]
    public void Between_stays_in_the_range_when_the_bounds_are_not_whole_milliseconds()
    {
        var g = new Gen(1, Midnight);
        var millisecond = Midnight.AddMilliseconds(1);

        for (var i = 0; i < 100; i++)
            Instant(g.Date.Between(millisecond.AddTicks(-1), millisecond.AddTicks(9_999))).ShouldBe(millisecond);

        var from = Midnight.AddTicks(1).ToOffset(TimeSpan.FromHours(14));
        var noMillisecond = g.Date.Between(from, from.AddTicks(5));
        noMillisecond.ShouldBe(from);
        noMillisecond.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Test]
    public void Between_reads_a_bound_with_no_kind_as_utc_and_rejects_a_local_bound()
    {
        var g = new Gen(1, Midnight);
        var noKind = new DateTime(2026, 3, 8, 2, 30, 0, DateTimeKind.Unspecified);

        Instant(g.Date.Between(noKind, noKind)).ShouldBe(new DateTimeOffset(2026, 3, 8, 2, 30, 0, TimeSpan.Zero));
        Should.Throw<ArgumentException>(() => g.Date.Between(DateTime.SpecifyKind(noKind, DateTimeKind.Local), noKind.AddDays(1)));
        Should.Throw<ArgumentException>(() => g.Date.Between(noKind, DateTime.SpecifyKind(noKind.AddDays(1), DateTimeKind.Local)));
    }

    [Test]
    public void A_date_with_no_rule_is_from_2000_to_2019_and_does_not_depend_on_the_clock()
    {
        for (ulong seed = 0; seed < Seeds; seed++)
        {
            var made = FakeScalars.New.Create(new Gen(seed, Midnight));

            Instant(made.DateTimeOffset).Year.ShouldBeInRange(2000, 2019);
            Instant(made.DateTime).Year.ShouldBeInRange(2000, 2019);
            made.DateOnly.Year.ShouldBeInRange(2000, 2019);
            (made.TimeOnly.Ticks % TimeSpan.TicksPerMillisecond).ShouldBe(0);
            FakeScalars.New.Create(new Gen(seed, Midnight.AddYears(-50).AddTicks(1))).ShouldBe(made);
        }
    }

    [Test]
    public void One_object_has_one_now()
    {
        // The wait in the rules makes the clock move between two members.
        foreach (var made in (Appointment[])[
            FakeAppointment.New.Create(), FakeAppointment.New.Create(Gen.Shared),
            .. FakeAppointment.New.CreateMany(2), .. FakeAppointment.New.CreateMany(2, Gen.Shared)])
        {
            var now = made.FirstNow;
            now.ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(10));
            ShouldAgreeWith(now, made);
        }

        var many = FakeAppointment.New.CreateMany(2);
        many[1].FirstNow.ShouldNotBe(many[0].FirstNow);
    }

    [Test]
    public void A_frozen_clock_sets_now_and_keeps_the_values_random()
    {
        var frozen = new DateTimeOffset(2031, 3, 1, 5, 0, 0, TimeSpan.FromHours(14)).AddTicks(1);
        var g = Gen.At(frozen);

        g.Now.ShouldBe(frozen);
        g.Now.Offset.ShouldBe(TimeSpan.Zero);
        foreach (var made in FakeAppointment.New.CreateMany(100, g))
            ShouldAgreeWith(frozen, made);

        var ids = Enumerable.Range(0, 1_000).AsParallel().Select(i => (i % 2 == 0 ? g : Gen.At(frozen)).Random.Guid());
        ids.Distinct().Count().ShouldBe(1_000);
    }

    internal static DateTimeOffset NowThenWaitForTheClock(Gen g)
    {
        var now = g.Now;
        var clock = DateTimeOffset.UtcNow;
        while (DateTimeOffset.UtcNow == clock)
            Thread.SpinWait(1);
        return now;
    }

    private static void ShouldAgreeWith(DateTimeOffset now, Appointment made)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        made.LastNow.ShouldBe(now);
        made.Reminder.Now.ShouldBe(now);
        Instant(made.Booked).ShouldBeInRange(now.AddDays(-365), now.AddHours(-1));
        Instant(made.Confirmed).ShouldBeInRange(now.AddDays(-1), now.AddHours(-1));
        made.Birthday.ShouldBeInRange(today.AddDays(-366), today.AddDays(-2));
        Instant(made.Starts).ShouldBeInRange(now.AddHours(1), now.AddDays(1));
        Instant(made.Ends).ShouldBeInRange(now.AddHours(1), now.AddDays(365));
        made.Expires.ShouldBe(today.AddDays(3));
        Instant(made.Reminder.SendAt).ShouldBeInRange(now.AddHours(1), now.AddDays(1));
    }

    /// <summary>Checks what each generated time promises: it is in UTC, and it is a whole millisecond.</summary>
    private static DateTimeOffset Instant(DateTimeOffset time)
    {
        time.Offset.ShouldBe(TimeSpan.Zero);
        (time.Ticks % TimeSpan.TicksPerMillisecond).ShouldBe(0);
        return time;
    }

    private static DateTimeOffset Instant(DateTime time)
    {
        time.Kind.ShouldBe(DateTimeKind.Utc);
        return Instant(new DateTimeOffset(time));
    }
}
