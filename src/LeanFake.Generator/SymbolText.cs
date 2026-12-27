using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LeanFake.Generator;

/// <summary>The C# text of a symbol in generated code.</summary>
internal static class SymbolText
{
    private static readonly SymbolDisplayFormat WithNullability = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>The type with its top-level nullability, for a parameter or a cast. Code with nullable off allows null.</summary>
    public static string Reference(ITypeSymbol type)
        => (CanBeNull(type) ? type.WithNullableAnnotation(NullableAnnotation.Annotated) : type)
            .ToDisplayString(WithNullability);

    /// <summary>The type with no top-level nullability, for a <c>new</c> expression.</summary>
    public static string Plain(ITypeSymbol type)
        => type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(WithNullability);

    /// <summary>The type as a message shows it.</summary>
    public static string Short(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

    public static string Identifier(string name)
        => SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;

    public static bool CanBeNull(ITypeSymbol type)
        => type.IsReferenceType
            ? type.NullableAnnotation != NullableAnnotation.NotAnnotated
            : type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
}
