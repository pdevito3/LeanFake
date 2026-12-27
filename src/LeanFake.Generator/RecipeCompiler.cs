using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LeanFake.Generator;

/// <summary>Turns one recipe class into its generated part and its diagnostics.</summary>
internal sealed class RecipeCompiler
{
    private readonly INamedTypeSymbol _recipe;
    private readonly INamedTypeSymbol _target;
    private readonly INamedTypeSymbol _gen;
    private readonly ImmutableArray<INamedTypeSymbol> _ruleTypes;
    private readonly Compilation _compilation;
    private readonly CancellationToken _cancellation;
    private readonly List<DiagnosticInfo> _diagnostics = [];
    private readonly StringBuilder _locals = new();
    private int _localCount;

    private RecipeCompiler(INamedTypeSymbol recipe, INamedTypeSymbol target, INamedTypeSymbol gen,
        ImmutableArray<INamedTypeSymbol> ruleTypes, Compilation compilation, CancellationToken cancellation)
    {
        _recipe = recipe;
        _target = target;
        _gen = gen;
        _ruleTypes = ruleTypes;
        _compilation = compilation;
        _cancellation = cancellation;
    }

    public static RecipeOutput Compile(GeneratorAttributeSyntaxContext context, CancellationToken cancellation)
    {
        var recipe = (INamedTypeSymbol)context.TargetSymbol;
        var syntax = (TypeDeclarationSyntax)context.TargetNode;
        var hintName = HintName(recipe);
        var attribute = context.Attributes[0];
        var compilation = context.SemanticModel.Compilation;

        RecipeOutput Invalid(string reason) => new(hintName, null, new([
            DiagnosticInfo.Create(Descriptors.InvalidRecipe, syntax.Identifier.GetLocation(), recipe.Name, reason)]));

        if (FindShapeProblem(recipe, syntax) is { } problem)
            return Invalid(problem);

        var targetType = attribute.AttributeClass!.TypeArguments[0];
        if (targetType.TypeKind == TypeKind.Error)
            return new(hintName, null, new([]));
        if (targetType is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct, IsAbstract: false } target
            || ObjectShape.Read(target, recipe, compilation) is not { } shape)
            return Invalid($"it cannot construct '{SymbolText.Short(targetType)}', because that type is not a class, record, "
                + "or struct with a constructor that the recipe can call");

        var gen = attribute.AttributeClass.ContainingAssembly.GetTypeByMetadataName("LeanFake.Gen")!;
        var ruleTypes = attribute.ConstructorArguments
            .SelectMany(a => a.Kind == TypedConstantKind.Array && !a.IsNull ? a.Values : [])
            .Select(v => v.Value).OfType<INamedTypeSymbol>().ToImmutableArray();
        if (ruleTypes.FirstOrDefault(t => t.IsUnboundGenericType) is { } open)
            return Invalid($"the rule type '{SymbolText.Short(open)}' has no type arguments");

        var compiler = new RecipeCompiler(recipe, target, gen, ruleTypes, compilation, cancellation);
        return new(hintName, compiler.Write(shape, syntax), new([.. compiler._diagnostics]));
    }

    private static string? FindShapeProblem(INamedTypeSymbol recipe, TypeDeclarationSyntax syntax)
    {
        if (!syntax.Modifiers.Any(SyntaxKind.PartialKeyword))
            return "the class must be partial";
        if (recipe.TypeParameters.Length > 0)
            return "the class must not be generic";
        if (syntax.Ancestors().OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(t => !t.Modifiers.Any(SyntaxKind.PartialKeyword)) is { } container)
            return $"the containing type '{container.Identifier.ValueText}' must be partial";
        if (recipe.IsStatic || recipe.IsAbstract)
            return "the class must not be static or abstract";
        if (recipe.IsFileLocal || recipe.ContainingType is { IsFileLocal: true })
            return "a file-local class cannot have a generated part";
        if (recipe.InstanceConstructors.All(c => c.Parameters.Length > 0))
            return "the class must have a constructor with no parameters";
        return null;
    }

    private string Write(ObjectShape shape, TypeDeclarationSyntax syntax)
    {
        ReportUnknownRules(shape);

        var defaults = new DefaultExpressions(_recipe, _compilation, DeclareLocal, _cancellation);
        var recipe = SymbolText.Plain(_recipe);
        var target = SymbolText.Plain(_target);
        var slots = new StringBuilder();
        var overrides = new StringBuilder();

        var created = shape.Construct(_target, settable =>
        {
            var type = SymbolText.Reference(settable.Type);
            var slot = "__" + settable.Name;
            slots.AppendLine($"    private global::LeanFake.Slot<{type}> {slot};");
            WriteOverrides(overrides, settable, recipe, type, slot);
            return $"{slot}.IsSet ? {slot}.Get(g) : {UnsetExpression(settable, defaults)}";
        }, DeclareLocal, lineStart: "\n            ");

        var access = Access(_target);
        var source = new StringBuilder();
        source.AppendLine("// <auto-generated/>");
        // The compiler drops Pure from the assembly without this symbol, and then CA1806 is silent in other projects.
        source.AppendLine("#define CONTRACTS_FULL");
        source.AppendLine("#nullable enable");
        source.AppendLine("#pragma warning disable");
        source.AppendLine();
        var closing = Open(source, syntax);
        source.Append(slots);
        source.AppendLine($$"""

                /// <summary>The recipe with no overrides. It never changes, so all callers share it.</summary>
                public static {{recipe}} New { get; } = new {{recipe}}();

                /// <summary>Makes one object from new random values.</summary>
                {{access}} {{target}} Create() => Create(global::LeanFake.Gen.Shared);

                /// <summary>Makes one object. Equal recipes and equal sources give equal values.</summary>
                {{access}} {{target}} Create(global::LeanFake.Gen g)
                {
                    global::System.ArgumentNullException.ThrowIfNull(g);
                    // The shared source reads the clock on each call. One object uses one time.
                    if (g == global::LeanFake.Gen.Shared)
                        g = global::LeanFake.Gen.At(g.Now);
            {{_locals}}        return {{created}};
                }

                /// <summary>Makes an array of objects from new random values.</summary>
                {{access}} {{target}}[] CreateMany(int count) => CreateMany(count, global::LeanFake.Gen.Shared);

                /// <summary>Makes an array of objects.</summary>
                {{access}} {{target}}[] CreateMany(int count, global::LeanFake.Gen g)
                {
                    global::System.ArgumentOutOfRangeException.ThrowIfNegative(count);
                    var items = new {{target}}[count];
                    for (var i = 0; i < items.Length; i++)
                        items[i] = Create(g);
                    return items;
                }
            """);
        source.Append(overrides);
        source.Append(closing);
        return source.ToString().Replace("\r\n", "\n");
    }

    private void WriteOverrides(StringBuilder source, Settable settable, string recipe, string type, string slot)
    {
        var access = Access(settable.Type);
        // Pure makes CA1806 report a call that drops the copy.
        // The value overload wins for null. If the member can hold a delegate, a lambda must stay a rule.
        var rule = _compilation.GetTypeByMetadataName("System.Func`2")?.Construct(_gen, settable.Type);
        var priority = _compilation.HasImplicitConversion(rule, settable.Type)
            ? ""
            : "    [global::System.Runtime.CompilerServices.OverloadResolutionPriority(1)]\n";

        source.Append($$"""

                /// <summary>Returns a copy of the recipe that uses the value for <c>{{settable.Name}}</c>.</summary>
                [global::System.Diagnostics.Contracts.Pure]
            {{priority}}    {{access}} {{recipe}} With{{settable.Name}}({{type}} value)
                {
                    var copy = ({{recipe}})MemberwiseClone();
                    copy.{{slot}} = new global::LeanFake.Slot<{{type}}>(value);
                    return copy;
                }

                /// <summary>Returns a copy of the recipe that calls the rule for <c>{{settable.Name}}</c>.</summary>
                [global::System.Diagnostics.Contracts.Pure]
                {{access}} {{recipe}} With{{settable.Name}}(global::System.Func<global::LeanFake.Gen, {{type}}> rule)
                {
                    var copy = ({{recipe}})MemberwiseClone();
                    copy.{{slot}} = new global::LeanFake.Slot<{{type}}>(rule);
                    return copy;
                }

            """);
    }

    private string UnsetExpression(Settable settable, DefaultExpressions defaults)
    {
        var type = SymbolText.Reference(settable.Type);
        if (FindRule(settable.Name) is { } rule)
        {
            if (FindMismatch(rule, settable.Type) is { } mismatch)
            {
                Report(Descriptors.RuleDoesNotFit, LocationOf(rule), $"{rule.ContainingType.Name}.{rule.Name}",
                    $"{_target.Name}.{settable.Name}", mismatch);
                return $"default({type})";
            }
            return $"({type}){SymbolText.Plain(rule.ContainingType)}.{SymbolText.Identifier(rule.Name)}(g)";
        }

        var made = defaults.ForTargetMember(_target, settable.Type);
        if (made.Expression is not null)
            return made.Expression;

        Report(Descriptors.MemberNeedsRule, _recipe.Locations[0], $"{_target.Name}.{settable.Name}",
            made.Member is null ? made.Problem! : $"its nested member '{made.Member}' has no value, because {made.Problem}",
            SymbolText.Short(settable.Type), settable.Name);
        return $"default({type})";
    }

    private IMethodSymbol? FindRule(string name) => _ruleTypes.Prepend(_recipe)
        .Select(type => type.GetMembers(name).OfType<IMethodSymbol>().FirstOrDefault(IsRule))
        .FirstOrDefault(rule => rule is not null);

    private bool IsRule(IMethodSymbol method)
        => method is { IsStatic: true, MethodKind: MethodKind.Ordinary, IsGenericMethod: false, Parameters.Length: 1 }
            && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, _gen);

    private string? FindMismatch(IMethodSymbol rule, ITypeSymbol member)
    {
        if (!_compilation.IsSymbolAccessibleWithin(rule, _recipe))
            return "the recipe cannot access the rule, so make it public or internal";
        if (rule.ReturnsVoid)
            return "the rule returns nothing";
        if (!_compilation.HasImplicitConversion(rule.ReturnType, member))
            return $"'{SymbolText.Short(rule.ReturnType)}' does not convert to '{SymbolText.Short(member)}'";
        if (rule.ReturnType.NullableAnnotation == NullableAnnotation.Annotated && member.IsReferenceType && !SymbolText.CanBeNull(member))
            return "the rule can return null, and the member does not allow null";
        return null;
    }

    private void ReportUnknownRules(ObjectShape shape)
    {
        foreach (var rule in _recipe.GetMembers().OfType<IMethodSymbol>().Where(IsRule))
        {
            if (shape.Settables.All(s => s.Name != rule.Name))
                Report(Descriptors.UnknownMember, LocationOf(rule), rule.Name, SymbolText.Short(_target));
        }
    }

    /// <summary>A rule in the recipe gets the error itself. A rule in another file gets it at the recipe that uses it.</summary>
    private Location LocationOf(IMethodSymbol rule)
        => SymbolEqualityComparer.Default.Equals(rule.ContainingType, _recipe) ? rule.Locations[0] : _recipe.Locations[0];

    private void Report(DiagnosticDescriptor descriptor, Location location, params string[] arguments)
        => _diagnostics.Add(DiagnosticInfo.Create(descriptor, location, arguments));

    private string DeclareLocal(ITypeSymbol type)
    {
        var name = $"__local{_localCount++}";
        _locals.AppendLine($"        {SymbolText.Reference(type)} {name};");
        return name;
    }

    // A public method cannot name an internal type, so its overload is internal too.
    private static string Access(ITypeSymbol type) => IsPublic(type) ? "public" : "internal";

    private static bool IsPublic(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => IsPublic(array.ElementType),
        INamedTypeSymbol named => named.DeclaredAccessibility == Accessibility.Public
            && (named.ContainingType is null || IsPublic(named.ContainingType))
            && named.TypeArguments.All(IsPublic),
        _ => true,
    };

    /// <summary>Opens the namespace, the containing types, and the recipe. Returns the text that closes them.</summary>
    private string Open(StringBuilder source, TypeDeclarationSyntax syntax)
    {
        var closing = "}\n";
        if (!_recipe.ContainingNamespace.IsGlobalNamespace)
        {
            var name = _recipe.ContainingNamespace.ToDisplayString(
                SymbolDisplayFormat.FullyQualifiedFormat.WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted));
            source.AppendLine($"namespace {name};").AppendLine();
        }
        foreach (var container in syntax.Ancestors().OfType<TypeDeclarationSyntax>().Reverse())
        {
            source.AppendLine($"partial {Keyword(container)} {container.Identifier.Text}{container.TypeParameterList}").AppendLine("{");
            closing += "}\n";
        }
        source.AppendLine($"partial {Keyword(syntax)} {syntax.Identifier.Text}").AppendLine("{");
        return closing;
    }

    private static string Keyword(TypeDeclarationSyntax type)
        => type is RecordDeclarationSyntax record && record.ClassOrStructKeyword.Text is { Length: > 0 } kind
            ? $"record {kind}"
            : type.Keyword.Text;

    private static string HintName(INamedTypeSymbol recipe)
    {
        var name = recipe.MetadataName;
        for (var container = recipe.ContainingType; container is not null; container = container.ContainingType)
            name = $"{container.MetadataName}.{name}";
        if (!recipe.ContainingNamespace.IsGlobalNamespace)
            name = $"{recipe.ContainingNamespace.ToDisplayString()}.{name}";
        return name.Replace('`', '_') + ".g.cs";
    }
}
