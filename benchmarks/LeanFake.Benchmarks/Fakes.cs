using AutoBogus;
using LeanFake;

namespace LeanFake.Benchmarks;

/// <summary>The shape of UserForCreation in the three test suites.</summary>
public sealed record UserForCreation
{
    public string? Id { get; init; }
    public string TenantId { get; init; } = default!;
    public string FirstName { get; init; } = default!;
    public string LastName { get; init; } = default!;
    public string Identifier { get; init; } = default!;
    public string Email { get; init; } = default!;
    public string Username { get; init; } = default!;
    public string Role { get; init; } = default!;
}

public static class TestContext
{
    public static string DefaultTenantId { get; set; } = "ten_" + new string('1', 32);
    public static readonly string[] Roles = ["Admin", "User"];
}

public sealed class BogusUser : AutoFaker<UserForCreation>
{
    public BogusUser()
    {
        RuleFor(x => x.Id, _ => null);
        RuleFor(x => x.TenantId, _ => TestContext.DefaultTenantId);
        RuleFor(x => x.FirstName, f => f.Name.FirstName());
        RuleFor(x => x.LastName, f => f.Name.LastName());
        RuleFor(x => x.Identifier, f => f.Random.Guid().ToString());
        RuleFor(x => x.Email, f => f.Internet.Email());
        RuleFor(x => x.Username, f => f.Internet.UserName());
        RuleFor(x => x.Role, f => f.PickRandom(TestContext.Roles));
    }
}

public sealed class BogusUserWithNoRules : AutoFaker<UserForCreation>;

[Fake<UserForCreation>]
public sealed partial class LeanUser
{
    private static string? Id(Gen g) => null;
    private static string TenantId(Gen g) => TestContext.DefaultTenantId;
    private static string FirstName(Gen g) => g.Name.FirstName();
    private static string LastName(Gen g) => g.Name.LastName();
    private static string Identifier(Gen g) => g.Random.Guid().ToString();
    private static string Email(Gen g) => g.Internet.Email();
    private static string Username(Gen g) => g.Internet.UserName();
    private static string Role(Gen g) => g.PickRandom(TestContext.Roles);
}

[Fake<UserForCreation>]
public sealed partial class LeanUserWithNoRules;
