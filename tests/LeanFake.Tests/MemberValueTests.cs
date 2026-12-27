using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Shouldly;

namespace LeanFake.Tests;

public enum Color { Red = 3, @default = 5 }

public sealed record Scalars(
    string Text, char Char, bool Flag, Guid Guid, Uri Uri, Color Color, int? Optional, Color? OptionalColor,
    sbyte SByte, byte Byte, short Short, ushort UShort, int Int, uint UInt, long Long, ulong ULong, nint NInt, nuint NUInt,
    Int128 Int128, UInt128 UInt128, BigInteger BigInteger, Half Half, float Float, double Double, decimal Decimal,
    DateTime DateTime, DateTimeOffset DateTimeOffset, DateOnly DateOnly, TimeOnly TimeOnly, TimeSpan TimeSpan);

[Fake<Scalars>] public sealed partial class FakeScalars;

public sealed class Collections
{
    public int[] Array { get; set; } = null!;
    public string[][] Jagged { get; set; } = null!;
    public int[,] Grid { get; set; } = null!;
    public IEnumerable<string> Enumerable { get; set; } = null!;
    public IReadOnlyCollection<string> ReadOnlyCollection { get; set; } = null!;
    public IReadOnlyList<Address> ReadOnlyList { get; set; } = null!;
    public ICollection<string> Collection { get; set; } = null!;
    public IList<string> IList { get; set; } = null!;
    public List<Color> List { get; set; } = null!;
    public ISet<string> ISet { get; set; } = null!;
    public IReadOnlySet<string> ReadOnlySet { get; set; } = null!;
    public HashSet<string> HashSet { get; set; } = null!;
    public SortedSet<string> SortedSet { get; set; } = null!;
    public Queue<string> Queue { get; set; } = null!;
    public Stack<string> Stack { get; set; } = null!;
    public LinkedList<string> LinkedList { get; set; } = null!;
    public ObservableCollection<string> Observable { get; set; } = null!;
    public ReadOnlyCollection<string> ReadOnlyWrapper { get; set; } = null!;
    public ConcurrentBag<string> Bag { get; set; } = null!;
    public ImmutableArray<string> ImmutableArray { get; set; }
    public ImmutableList<string> ImmutableList { get; set; } = null!;
    public IImmutableSet<string> ImmutableSet { get; set; } = null!;
    public FrozenSet<string> FrozenSet { get; set; } = null!;
    public Dictionary<string, Address> Dictionary { get; set; } = null!;
    public IDictionary<string, int> IDictionary { get; set; } = null!;
    public IReadOnlyDictionary<Guid, string[]> ReadOnlyDictionary { get; set; } = null!;
    public SortedDictionary<string, int> SortedDictionary { get; set; } = null!;
    public ConcurrentDictionary<string, int> ConcurrentDictionary { get; set; } = null!;
    public ImmutableDictionary<string, int> ImmutableDictionary { get; set; } = null!;
    public FrozenDictionary<string, int> FrozenDictionary { get; set; } = null!;
    public List<KeyValuePair<string, int>> Pairs { get; set; } = null!;
    public List<(string Name, int Age)> Tuples { get; set; } = null!;
}

[Fake<Collections>] public sealed partial class FakeCollections;

public sealed record Address(string City, GeoPoint Point);

public readonly struct GeoPoint(double latitude, double longitude)
{
    public double Latitude { get; } = latitude;
    public double Longitude { get; } = longitude;
}

public abstract class Entity
{
    public Guid Id { get; init; }
    public virtual string Label { get; set; } = "";
}

public sealed class Order : Entity
{
    private readonly string number;

    public Order(string number) => this.number = number;

    [SetsRequiredMembers]
    public Order(string number, Address shipTo, int ignoredByMembers)
    {
        this.number = number;
        ShipTo = shipTo;
        FromConstructor = ignoredByMembers;
    }

    public string Number => number;
    public required Address ShipTo { get; init; }
    public override string Label => base.Label;
    public int PublicField;
    public int FromConstructor { get; }
    public string Inaccessible { get; private set; } = "unchanged";
}

[Fake<Order>] public sealed partial class FakeOrder;

public sealed class RequiredByCaller(string name)
{
    public required string Name { get; init; } = name;
    public string FromConstructor { get; } = name;
}

[Fake<RequiredByCaller>] public sealed partial class FakeRequiredByCaller;

[Fake<GeoPoint>] public sealed partial class FakeGeoPoint;

public sealed record Category(string Name, Category? Parent, List<Category> Children, Dictionary<string, Category> ByName, Shop Shop);

// The shop is not nullable in the category, so the empty list is the only way out of the cycle.
public sealed record Shop(string Name, Category[] Categories);

[Fake<Category>] public sealed partial class FakeCategory;

[Fake<Shop>] public sealed partial class FakeShop;

public class MemberValueTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);

    [Test]
    public void Each_scalar_type_gets_a_usable_value()
    {
        foreach (var made in FakeScalars.New.CreateMany(200, new Gen(1, Now)))
        {
            made.Text.ShouldNotBeNullOrWhiteSpace();
            made.Char.ShouldBeInRange('a', 'z');
            made.Guid.ShouldNotBe(Guid.Empty);
            made.Uri.IsAbsoluteUri.ShouldBeTrue();
            Enum.IsDefined(made.Color).ShouldBeTrue();
            made.Optional.ShouldNotBeNull();
            made.OptionalColor.ShouldNotBeNull();
            new[]
            {
                made.SByte, made.Byte, made.Short, made.UShort, made.Int, made.UInt, made.Long, made.ULong, made.NInt,
                made.NUInt, (double)made.Int128, (double)made.UInt128, (double)made.BigInteger, (double)made.Half,
                made.Float, made.Double, (double)made.Decimal,
            }.ShouldAllBe(n => n > 0);
            made.TimeSpan.ShouldBeGreaterThan(TimeSpan.Zero);
        }

        FakeScalars.New.CreateMany(100, new Gen(1, Now)).Select(s => s.Color).Distinct().Count().ShouldBe(2);
    }

    [Test]
    public void Each_collection_type_gets_one_item()
    {
        var made = FakeCollections.New.Create();

        made.Array.ShouldHaveSingleItem();
        made.Jagged.ShouldHaveSingleItem().ShouldHaveSingleItem();
        made.Grid.Length.ShouldBe(1);
        made.Enumerable.ShouldHaveSingleItem();
        made.ReadOnlyCollection.ShouldHaveSingleItem();
        made.ReadOnlyList.ShouldHaveSingleItem().City.ShouldNotBeNullOrEmpty();
        made.Collection.ShouldHaveSingleItem();
        made.IList.ShouldHaveSingleItem();
        made.List.ShouldHaveSingleItem();
        made.ISet.ShouldHaveSingleItem();
        made.ReadOnlySet.ShouldHaveSingleItem();
        made.HashSet.ShouldHaveSingleItem();
        made.SortedSet.ShouldHaveSingleItem();
        made.Queue.ShouldHaveSingleItem();
        made.Stack.ShouldHaveSingleItem();
        made.LinkedList.ShouldHaveSingleItem();
        made.Observable.ShouldHaveSingleItem();
        made.ReadOnlyWrapper.ShouldHaveSingleItem();
        made.Bag.ShouldHaveSingleItem();
        made.ImmutableArray.ShouldHaveSingleItem();
        made.ImmutableList.ShouldHaveSingleItem();
        made.ImmutableSet.ShouldHaveSingleItem();
        made.FrozenSet.ShouldHaveSingleItem();
        made.Dictionary.ShouldHaveSingleItem().Value.City.ShouldNotBeNullOrEmpty();
        made.IDictionary.ShouldHaveSingleItem();
        made.ReadOnlyDictionary.ShouldHaveSingleItem().Value.ShouldHaveSingleItem();
        made.SortedDictionary.ShouldHaveSingleItem();
        made.ConcurrentDictionary.ShouldHaveSingleItem();
        made.ImmutableDictionary.ShouldHaveSingleItem();
        made.FrozenDictionary.ShouldHaveSingleItem();
        made.Pairs.ShouldHaveSingleItem().Key.ShouldNotBeNullOrEmpty();
        made.Tuples.ShouldHaveSingleItem().Name.ShouldNotBeNullOrEmpty();
    }

    [Test]
    public void The_longest_constructor_and_the_settable_members_fill_the_object()
    {
        var order = FakeOrder.New.WithNumber("n1").Create();

        order.Number.ShouldBe("n1");
        order.ShipTo.City.ShouldNotBeNullOrEmpty();
        order.ShipTo.Point.Latitude.ShouldBeGreaterThan(0);
        order.FromConstructor.ShouldBeGreaterThan(0);
        order.PublicField.ShouldBeGreaterThan(0);
        order.Id.ShouldNotBe(Guid.Empty);
        order.Label.ShouldNotBeNullOrEmpty();
        order.Inaccessible.ShouldBe("unchanged");
    }

    [Test]
    public void A_required_member_that_the_constructor_also_takes_gets_one_value()
    {
        var made = FakeRequiredByCaller.New.Create();

        made.Name.ShouldNotBeNullOrEmpty();
        made.Name.ShouldBe(made.FromConstructor);
    }

    [Test]
    public void A_struct_can_be_the_target()
        => FakeGeoPoint.New.WithLatitude(1.5).Create().Latitude.ShouldBe(1.5);

    [Test]
    public void A_type_that_contains_itself_ends_in_null_or_an_empty_collection()
    {
        var category = FakeCategory.New.Create();
        category.Name.ShouldNotBeNullOrEmpty();
        category.Parent.ShouldBeNull();
        category.Children.ShouldBeEmpty();
        category.ByName.ShouldBeEmpty();
        category.Shop.Categories.ShouldBeEmpty();

        // The category in the shop has a shop that cannot be null, so the shop has no category.
        FakeShop.New.Create().Categories.ShouldBeEmpty();
    }
}
