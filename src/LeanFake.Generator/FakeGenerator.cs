using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace LeanFake.Generator;

/// <summary>Writes the other part of each class with a <c>[Fake&lt;T&gt;]</c> attribute.</summary>
[Generator]
public sealed class FakeGenerator : IIncrementalGenerator
{
    /// <summary>The pipeline step that holds the output of each recipe.</summary>
    public const string RecipeStep = "Recipe";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var recipes = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "LeanFake.FakeAttribute`1",
                static (node, _) => node is TypeDeclarationSyntax,
                static (attributed, cancellation) => RecipeCompiler.Compile(attributed, cancellation))
            .WithTrackingName(RecipeStep);

        context.RegisterSourceOutput(recipes, static (production, recipe) =>
        {
            foreach (var diagnostic in recipe.Diagnostics)
                production.ReportDiagnostic(diagnostic.ToDiagnostic());
            if (recipe.Source is not null)
                production.AddSource(recipe.HintName, SourceText.From(recipe.Source, Encoding.UTF8));
        });
    }
}

/// <summary>All that one recipe adds to the compilation. It holds only text and positions, so equal recipes compare equal.</summary>
internal sealed record RecipeOutput(string HintName, string? Source, EquatableArray<DiagnosticInfo> Diagnostics);
