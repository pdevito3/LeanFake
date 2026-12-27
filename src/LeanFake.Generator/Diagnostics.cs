using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace LeanFake.Generator;

internal static class Descriptors
{
    public static readonly DiagnosticDescriptor InvalidRecipe = Error("LEANFAKE001",
        "The class cannot be a recipe",
        "'{0}' cannot be a recipe: {1}");

    public static readonly DiagnosticDescriptor MemberNeedsRule = Error("LEANFAKE002",
        "The member needs a rule",
        "LeanFake cannot make a value for '{0}': {1}. Add a rule for the member: 'static {2} {3}(Gen g)' in the recipe or in one of its rule types.");

    public static readonly DiagnosticDescriptor UnknownMember = Error("LEANFAKE003",
        "The rule names no member",
        "The rule '{0}' fills no member, because '{1}' has no member with this name that a recipe can set. Rename the rule, or move a helper method to another class.");

    public static readonly DiagnosticDescriptor RuleDoesNotFit = Error("LEANFAKE004",
        "The rule does not fit its member",
        "The rule '{0}' cannot fill '{1}': {2}");

    private static DiagnosticDescriptor Error(string id, string title, string message)
        => new(id, title, message, "LeanFake", DiagnosticSeverity.Error, isEnabledByDefault: true);
}

/// <summary>A diagnostic with no symbol or syntax in it, so that the pipeline can cache it.</summary>
internal sealed record DiagnosticInfo(
    DiagnosticDescriptor Descriptor, string Path, TextSpan Span, LinePositionSpan Lines, EquatableArray<string> Arguments)
{
    public static DiagnosticInfo Create(DiagnosticDescriptor descriptor, Location location, params string[] arguments)
        => new(descriptor, location.SourceTree?.FilePath ?? "", location.SourceSpan, location.GetLineSpan().Span,
            new(ImmutableArray.Create(arguments)));

    public Diagnostic ToDiagnostic()
        => Diagnostic.Create(Descriptor, Location.Create(Path, Span, Lines), [.. Arguments]);
}
