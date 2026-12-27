using Shouldly;

namespace LeanFake.Tests;

public sealed record UserForCreation
{
    public string? Id { get; init; }
    public string TenantId { get; init; } = default!;
    public string FirstName { get; init; } = default!;
    public string Email { get; init; } = default!;
    public string Role { get; init; } = default!;
    public IReadOnlyList<string> Roles { get; init; } = default!;
    public uint Version { get; init; }
}

public static class UserRules
{
    public static string FirstName(Gen g) => g.Name.FirstName();
    public static string Email(Gen g) => g.Internet.Email();
    public static string Role(Gen g) => "first listed type";
    public static string TenantId(Gen g) => "first listed type";

    // No member of the target has this name. A listed type can hold rules for other targets.
    public static string Nickname(Gen g) => "unused";
}

public static class LaterRules
{
    public static string Role(Gen g) => "second listed type";
    public static uint Version(Gen g) => 7;
}

[Fake<UserForCreation>(typeof(UserRules), typeof(LaterRules))]
public sealed partial class FakeUserForCreation
{
    private static string? Id(Gen g) => null;
    private static string TenantId(Gen g) => "recipe";
}

public class RecipeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);

    [Test]
    public void The_recipe_wins_over_listed_types_and_an_earlier_type_wins_over_a_later_one()
    {
        var user = FakeUserForCreation.New.Create();

        user.Id.ShouldBeNull();
        user.TenantId.ShouldBe("recipe");
        user.Role.ShouldBe("first listed type");
        user.Version.ShouldBe(7u);
        user.Email.ShouldContain("@example.");
        user.Roles.ShouldHaveSingleItem().ShouldNotBeNullOrEmpty();
    }

    [Test]
    public void An_override_returns_a_changed_copy()
    {
        var admin = FakeUserForCreation.New.WithRole("Admin");
        var owner = admin.WithRole("Owner").WithTenantId("t1");

        FakeUserForCreation.New.Create().Role.ShouldBe("first listed type");
        admin.Create().Role.ShouldBe("Admin");
        admin.Create().TenantId.ShouldBe("recipe");
        owner.Create().Role.ShouldBe("Owner");
        owner.Create().TenantId.ShouldBe("t1");
    }

    [Test]
    public void An_override_takes_null_a_collection_expression_or_a_rule_with_no_cast()
    {
        FakeUserForCreation.New.WithId("u1").WithId(null).Create().Id.ShouldBeNull();
        FakeUserForCreation.New.WithRoles(["Admin", "User"]).Create().Roles.ShouldBe(["Admin", "User"]);
        FakeUserForCreation.New.WithRoles([]).Create().Roles.ShouldBeEmpty();
        FakeUserForCreation.New.WithRoles(_ => ["Auditor"]).Create().Roles.ShouldBe(["Auditor"]);
        FakeUserForCreation.New.WithEmail(g => "x-" + UserRules.Email(g)).Create().Email.ShouldStartWith("x-");
        FakeUserForCreation.New.WithEmail(UserRules.Email).Create().Email.ShouldContain("@example.");
    }

    [Test]
    public void The_same_recipe_seed_and_time_give_an_equal_object()
    {
        var recipe = FakeUserForCreation.New.WithRoles([]).WithFirstName(g => g.Lorem.Letter(20));

        recipe.Create(new Gen(42, Now)).ShouldBe(recipe.Create(new Gen(42, Now)));
        recipe.Create(new Gen(42, Now)).ShouldNotBe(recipe.Create(new Gen(43, Now)));
    }

    [Test]
    public void CreateMany_makes_the_count_of_different_objects()
    {
        var users = FakeUserForCreation.New.WithTenantId("t1").CreateMany(3);

        users.Length.ShouldBe(3);
        users.ShouldAllBe(u => u.TenantId == "t1");
        users.Select(u => u.Email).Distinct().Count().ShouldBe(3);
        FakeUserForCreation.New.CreateMany(0).ShouldBeEmpty();
        Should.Throw<ArgumentOutOfRangeException>(() => FakeUserForCreation.New.CreateMany(-1));
        FakeUserForCreation.New.WithRoles([]).CreateMany(2, new Gen(1, Now))
            .ShouldBe(FakeUserForCreation.New.WithRoles([]).CreateMany(2, new Gen(1, Now)));
    }
}
