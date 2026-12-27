using System.Collections.Concurrent;
using Shouldly;

namespace LeanFake.Tests;

public class GenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 8, 30, 0, TimeSpan.FromHours(-5));

    // The consumers hold one source in a static field and use it from parallel tests.
    private static readonly Gen Held = Gen.Shared;

    [Test]
    public void The_same_seed_gives_the_same_values_and_another_seed_does_not()
    {
        Sample(new Gen(42, Now)).ShouldBe(Sample(new Gen(42, Now)));
        Sample(new Gen(42, Now)).ShouldNotBe(Sample(new Gen(43, Now)));

        static string Sample(Gen g) => string.Join('|', g.Name.FullName(), g.Internet.Email(), g.Internet.UserName(),
            g.Internet.DomainWord(), g.Random.Int(), g.Random.Long(), g.Random.Guid(), g.Random.Bool(),
            g.Random.AlphaNumeric(8), g.PickRandom("a", "b", "c"), g.Commerce.ProductName(), g.Company.CompanyName(),
            g.Finance.AccountName(), g.Lorem.Word(), g.Lorem.Sentence(), g.Lorem.Letter(4), g.Hacker.Noun(),
            g.Hacker.Adjective(), g.Address.City(), g.Date.SoonOffset(30).ToString("O"));
    }

    [Test]
    public void The_seed_sequence_does_not_change_between_versions()
    {
        // A stored seed must give the same data after an upgrade. These are the published SplitMix64 outputs for seed 0.
        var g = new Gen(0, Now);

        g.Random.Long().ShouldBe(unchecked((long)0xE220A8397B1DCDAF + long.MinValue));
        g.Random.Long().ShouldBe(unchecked((long)0x6E789E6AA1B965F4 + long.MinValue));
    }

    [Test]
    public async Task Threads_that_share_one_source_get_different_values()
    {
        const int threads = 16;
        const int valuesPerThread = 20_000;
        var values = new ConcurrentBag<Guid[]>();
        using var start = new Barrier(threads);

        await Task.WhenAll(Enumerable.Range(0, threads).Select(_ => Task.Factory.StartNew(() =>
        {
            start.SignalAndWait();
            values.Add([.. Enumerable.Range(0, valuesPerThread).Select(_ => Held.Random.Guid())]);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

        values.SelectMany(v => v).Distinct().Count().ShouldBe(threads * valuesPerThread);
    }

    [Test]
    public void Integer_bounds_are_both_included()
    {
        var g = new Gen(1, Now);

        Enumerable.Range(0, 200).Select(_ => g.Random.Int(-1, 2)).Distinct().Order().ShouldBe([-1, 0, 1, 2]);
        Enumerable.Range(0, 200).Select(_ => g.Random.Long(long.MaxValue - 1, long.MaxValue)).Distinct().Order()
            .ShouldBe([long.MaxValue - 1, long.MaxValue]);
        g.Random.Int(7, 7).ShouldBe(7);
        Should.Throw<ArgumentOutOfRangeException>(() => g.Random.Int(2, 1));
    }

    [Test]
    public void Emails_and_user_names_rarely_repeat()
    {
        const int count = 100_000;
        var g = new Gen(7, Now);
        var emails = Enumerable.Range(0, count).Select(_ => g.Internet.Email()).ToHashSet();
        var userNames = Enumerable.Range(0, count).Select(_ => g.Internet.UserName()).ToHashSet();

        emails.Count.ShouldBeGreaterThan(count - 5);
        userNames.Count.ShouldBeGreaterThan(count - 5);
        emails.ShouldAllBe(e => e.EndsWith("@example.com") || e.EndsWith("@example.org") || e.EndsWith("@example.net"));
    }

    [Test]
    public void PickRandom_takes_arguments_an_array_or_a_list_and_can_pick_each_item()
    {
        var g = new Gen(3, Now);
        List<string> list = ["x", "y", "z"];
        IReadOnlyList<string> readOnly = list;
        string[] array = ["x", "y", "z"];

        Distinct(() => g.PickRandom("x", "y", "z")).ShouldBe(list);
        Distinct(() => g.PickRandom(array)).ShouldBe(list);
        Distinct(() => g.PickRandom(list)).ShouldBe(list);
        Distinct(() => g.PickRandom(readOnly)).ShouldBe(list);
        Should.Throw<ArgumentException>(() => g.PickRandom(new List<string>()));

        static IEnumerable<string> Distinct(Func<string> pick) => Enumerable.Range(0, 100).Select(_ => pick()).Distinct().Order();
    }

    [Test]
    public void PickRandom_picks_an_item_of_each_kind_of_collection()
    {
        var g = new Gen(3, Now);
        string[] items = ["x", "y", "z"];
        HashSet<string> set = [.. items];
        ICollection<string> collection = set;
        IReadOnlyCollection<string> readOnly = items;
        IEnumerable<string> sequence = items;

        // The type of the result is a part of the test. With the wrong overload, it is the type of the collection.
        Distinct(() => g.PickRandom(set)).ShouldBe(items);
        Distinct(() => g.PickRandom(collection)).ShouldBe(items);
        Distinct(() => g.PickRandom(readOnly)).ShouldBe(items);
        Distinct(() => g.PickRandom(sequence)).ShouldBe(items);
        Distinct(() => g.PickRandom(items.Select(i => i))).ShouldBe(items);
        Should.Throw<ArgumentException>(() => g.PickRandom(new HashSet<string>()));

        static IEnumerable<object> Distinct(Func<object> pick) => Enumerable.Range(0, 100).Select(_ => pick()).Distinct().Order();
    }

    [Test]
    public void PickRandom_does_not_pick_a_character_of_one_string()
    {
        object picked = Gen.Shared.PickRandom("abc");

        picked.ShouldBe("abc");
    }

    [Test]
    public void PickRandom_with_a_count_picks_different_items_and_keeps_the_list()
    {
        var g = new Gen(3, Now);
        List<int> list = [1, 2, 3, 4];

        g.PickRandom(list, 0).ShouldBeEmpty();
        g.PickRandom(list, 3).Distinct().Count().ShouldBe(3);
        g.PickRandom(list, 4).Order().ShouldBe(list);
        list.ShouldBe([1, 2, 3, 4]);
        Should.Throw<ArgumentOutOfRangeException>(() => g.PickRandom(list, 5));
    }

    [Test]
    public void Now_is_the_given_time_in_utc_and_the_clock_for_the_shared_source()
    {
        var g = new Gen(5, Now);

        g.Now.ShouldBe(Now);
        g.Now.Offset.ShouldBe(TimeSpan.Zero);
        Gen.Shared.Now.ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Test]
    public void Text_has_the_promised_shape()
    {
        var g = new Gen(9, Now);

        g.Random.AlphaNumeric(24).ShouldMatch("^[a-z0-9]{24}$");
        g.Lorem.Letter(12).ShouldMatch("^[a-z]{12}$");
        g.Lorem.Sentence().ShouldMatch(@"^[A-Z][a-z]*( [a-z]+){4,8}\.$");
        g.Internet.DomainWord().ShouldMatch("^[a-z]+$");
        g.Internet.UserName().ShouldMatch("^[a-z]+_[a-z]+[0-9]{8}$");
        g.Random.Guid().ToString().ShouldMatch("^.{8}-.{4}-4.{3}-[89ab].{3}-.{12}$");
    }
}
