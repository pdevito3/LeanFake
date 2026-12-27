using System.Collections.Immutable;
using LeanFake.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Shouldly;

namespace LeanFake.Tests;

/// <summary>Compiles recipes as a consumer project does. The markup {|ID:text|} says where the error must be.</summary>
public class GeneratorTests
{
    private static readonly ReferenceAssemblies Net10 = new(
        "net10.0", new PackageIdentity("Microsoft.NETCore.App.Ref", "10.0.0"), Path.Combine("ref", "net10.0"));

    private static readonly string LeanFakePath = Path.Combine(AppContext.BaseDirectory, "LeanFake.dll");

    [Test]
    [Arguments("[Fake<User>] public sealed class {|LEANFAKE001:FakeUser|};")]
    [Arguments("[Fake<User>] public sealed partial class {|LEANFAKE001:FakeUser|}<T>;")]
    [Arguments("public class Outer { [Fake<User>] public sealed partial class {|LEANFAKE001:FakeUser|}; }")]
    [Arguments("[Fake<User>] public static partial class {|LEANFAKE001:FakeUser|};")]
    [Arguments("[Fake<User>] file partial class {|LEANFAKE001:FakeUser|};")]
    [Arguments("[Fake<User>] public sealed partial class {|LEANFAKE001:FakeUser|}(string token) { public string T => token; }")]
    [Arguments("[Fake<IShape>] public sealed partial class {|LEANFAKE001:FakeShape|};")]
    public Task A_class_that_cannot_be_a_recipe_is_an_error(string recipe) => Verify(recipe);

    [Test]
    [Arguments("IShape Shape")]
    [Arguments("Shape Shape")]
    [Arguments("Hidden Hidden")]
    [Arguments("Node Node")]
    [Arguments("System.Action Callback")]
    [Arguments("System.IO.Stream? Stream")]
    [Arguments("System.Collections.Generic.List<IShape> Shapes")]
    public Task A_member_that_the_generator_cannot_fill_is_an_error(string member) => Verify($$"""
        public record Target({{member}});
        [Fake<Target>] public sealed partial class {|LEANFAKE002:FakeTarget|};
        """);

    [Test]
    public Task The_error_names_the_member_the_nested_cause_and_the_rule_to_add() => Verify("""
        public record Holder(IShape Shape);
        public record Target(string Name, Holder Holder);
        [Fake<Target>] public sealed partial class {|#0:FakeTarget|};
        """, new DiagnosticResult("LEANFAKE002", DiagnosticSeverity.Error).WithLocation(0).WithMessage(
            "LeanFake cannot make a value for 'Target.Holder': its nested member 'Holder.Shape' has no value, because "
            + "'IShape' is an interface. Add a rule for the member: 'static Holder Holder(Gen g)' in the recipe or in one "
            + "of its rule types."));

    [Test]
    public void A_built_recipe_keeps_the_Pure_mark_so_that_CA1806_works_in_other_projects()
    {
        var built = MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, "LeanFake.Tests.dll"));
        var recipe = CSharpCompilation.Create("Consumer", references: [built]).GetTypeByMetadataName("LeanFake.Tests.FakeUserForCreation");

        var copies = recipe.ShouldNotBeNull().GetMembers().OfType<IMethodSymbol>().Where(m => m.Name.StartsWith("With", StringComparison.Ordinal)).ToList();

        copies.ShouldNotBeEmpty();
        copies.ShouldAllBe(m => m.GetAttributes().Any(a => a.AttributeClass!.Name == "PureAttribute"));
    }

    [Test]
    public Task A_rule_makes_a_member_valid_that_the_generator_cannot_fill() => Verify("""
        public record Target(IShape Shape);
        [Fake<Target>] public sealed partial class FakeTarget { private static Circle Shape(Gen g) => new(); }
        """);

    [Test]
    public Task A_rule_in_the_recipe_that_names_no_settable_member_is_an_error() => Verify("""
        [Fake<User>] public sealed partial class FakeUser
        {
            private static string {|LEANFAKE003:Nmae|}(Gen g) => "";
            private static int {|LEANFAKE003:Length|}(Gen g) => 0;
            private static string Helper(string text) => text;
        }
        """);

    [Test]
    [Arguments("private static int {|LEANFAKE004:Name|}(Gen g) => 1;")]
    [Arguments("private static string? {|LEANFAKE004:Name|}(Gen g) => null;")]
    [Arguments("private static int? {|LEANFAKE004:Age|}(Gen g) => null;")]
    [Arguments("private static void {|LEANFAKE004:Age|}(Gen g) { }")]
    public Task A_rule_that_does_not_fit_its_member_is_an_error(string rule)
        => Verify($$"""[Fake<User>] public sealed partial class FakeUser { {{rule}} }""");

    [Test]
    public Task A_rule_that_does_not_fit_in_a_listed_type_is_an_error_at_the_recipe_that_uses_it() => Verify("""
        public static class Rules { public static int Name(Gen g) => 1; static int Age(Gen g) => 1; }
        [Fake<User>(typeof(Rules))] public sealed partial class {|LEANFAKE004:{|LEANFAKE004:FakeUser|}|};
        [Fake<User>(typeof(Rules))] public sealed partial class FakeOther
        {
            private static string Name(Gen g) => "";
            private static short Age(Gen g) => 1;
        }
        """);

    [Test]
    public Task Generated_code_compiles_for_unusual_recipes() => Verify("""
        internal sealed record Hush(int @class, object Payload);
        public sealed class Legacy
        {
        #nullable disable
            public string Text { get; set; }
        #nullable restore
        }
        public partial class Outer<T>
        {
            [Fake<User>] private sealed partial class FakeUser { private static int Age(Gen g) => typeof(T).Name.Length; }
            public string Name => FakeUser.New.WithName("n").Create().Name;
        }
        public partial record struct Tests
        {
            private sealed record Inner(string Name);
            [Fake<Inner>] private sealed partial class FakeInner;
            public string Name => FakeInner.New.WithName("n").Create().Name;
        }
        [Fake<Hush>] public sealed partial class FakeHush { private static object Payload(Gen g) => 1; }
        [Fake<Legacy>] internal sealed partial record FakeLegacy;
        public static class Use
        {
            public static object A() => FakeLegacy.New.WithText(null).Create();
            internal static Hush B() => FakeHush.New.Withclass(1).WithPayload(g => g.Random.Int()).WithPayload("p").Create();
        }
        """);

    [Test]
    public async Task An_edit_elsewhere_does_not_write_the_recipe_again()
    {
        var references = await Net10.ResolveAsync(LanguageNames.CSharp, CancellationToken.None);
        var options = new CSharpParseOptions(LanguageVersion.Preview);
        var compilation = CSharpCompilation.Create("Consumer", [CSharpSyntaxTree.ParseText(WithTypes("""
                [Fake<User>] public sealed partial class FakeUser { private static string Nmae(Gen g) => ""; }
                """), options)],
            [.. references, MetadataReference.CreateFromFile(LeanFakePath)], new(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new FakeGenerator().AsSourceGenerator()],
            parseOptions: options, driverOptions: new(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        driver = driver.RunGenerators(compilation);
        driver = driver.RunGenerators(compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("class Unrelated;", options)));

        driver.GetRunResult().Results.Single().TrackedSteps[FakeGenerator.RecipeStep]
            .SelectMany(step => step.Outputs).ShouldHaveSingleItem().Reason.ShouldBe(IncrementalStepRunReason.Unchanged);
    }

    private static async Task Verify(string source, params DiagnosticResult[] expected)
    {
        var test = new CSharpSourceGeneratorTest<FakeGenerator, DefaultVerifier>
        {
            TestCode = WithTypes(source),
            ReferenceAssemblies = Net10,
            // The tests assert the errors and that the result compiles. RecipeTests assert what the code does.
            TestBehaviors = TestBehaviors.SkipGeneratedSourcesCheck,
            SolutionTransforms =
            {
                (solution, project) => solution.WithProjectParseOptions(project, new CSharpParseOptions(LanguageVersion.CSharp14)),
            },
        };
        test.TestState.AdditionalReferences.Add(MetadataReference.CreateFromFile(LeanFakePath));
        test.ExpectedDiagnostics.AddRange(expected);
        await test.RunAsync();
    }

    private static string WithTypes(string source) => $$"""
        #nullable enable
        using LeanFake;

        public interface IShape;
        public abstract class Shape;
        public sealed class Circle : IShape;
        public sealed class Hidden { private Hidden() { } }
        public sealed class Node { public Node Next { get; set; } = null!; }
        public sealed class User
        {
            public string Name { get; set; } = "";
            public int Age { get; init; }
            public int Length => Name.Length;
        }

        {{source}}
        """;
}
