using Microsoft.CodeAnalysis;

namespace LeanFake.Generator;

/// <summary>The result of a search for a value: an expression, or the reason that there is none.</summary>
/// <param name="IsCycle">The type contains itself, so null or an empty collection on the way in solves the problem.</param>
/// <param name="Member">The nested member with the problem, or null when the type itself has it.</param>
internal readonly record struct DefaultExpression(
    string? Expression, string? Problem = null, bool IsCycle = false, string? Member = null)
{
    public static DefaultExpression Fail(string problem) => new(null, problem);
}

/// <summary>Writes the expression that makes a value for a type with no rule. The expression reads a <c>Gen g</c>.</summary>
internal sealed class DefaultExpressions(
    INamedTypeSymbol recipe, Compilation compilation, Func<ITypeSymbol, string> declareLocal, CancellationToken cancellation)
{
    private const int MaxNestedObjects = 500;

    private static readonly SymbolDisplayFormat MetadataName = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

    private readonly HashSet<ITypeSymbol> _open = new(SymbolEqualityComparer.Default);
    private int _nestedObjects;

    /// <summary>The value for a member of <paramref name="target"/>.</summary>
    public DefaultExpression ForTargetMember(INamedTypeSymbol target, ITypeSymbol type)
    {
        _open.Clear();
        _open.Add(target);
        _nestedObjects = 0;
        return ForMember(type);
    }

    private DefaultExpression ForMember(ITypeSymbol type)
    {
        var made = For(type);
        return made.IsCycle && SymbolText.CanBeNull(type) ? new($"({SymbolText.Reference(type)})null") : made;
    }

    private DefaultExpression For(ITypeSymbol type)
    {
        cancellation.ThrowIfCancellationRequested();

        if (type is IArrayTypeSymbol array)
            return ForArray(array);
        if (type is not INamedTypeSymbol named || named.IsRefLikeType || named.TypeKind == TypeKind.Delegate)
            return DefaultExpression.Fail($"LeanFake has no value for the type '{SymbolText.Short(type)}'");
        if (named.TypeKind == TypeKind.Error)
            return DefaultExpression.Fail(
                $"the generator does not know the type '{SymbolText.Short(type)}', for example because another generator writes it");
        if (named.TypeKind == TypeKind.Enum)
            return ForEnum(named);
        if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            return Wrap(For(named.TypeArguments[0]), value => $"({SymbolText.Reference(named)}){value}");
        if (named.IsTupleType)
            return ForTuple(named);
        if (ScalarMethod(named) is { } method)
            return new($"global::LeanFake.DefaultFor.{method}(g)");
        return ForCollection(named) ?? ForObject(named);
    }

    private static string? ScalarMethod(INamedTypeSymbol type)
    {
        if (type.ContainingNamespace?.ToDisplayString() is not ("System" or "System.Numerics") || type.IsGenericType)
            return null;
        return type.Name switch
        {
            "String" or "Char" or "Boolean" or "Guid" or "Uri"
                or "SByte" or "Byte" or "Int16" or "UInt16" or "Int32" or "UInt32" or "Int64" or "UInt64"
                or "IntPtr" or "UIntPtr" or "Int128" or "UInt128" or "BigInteger"
                or "Decimal" or "Double" or "Single" or "Half"
                or "DateTime" or "DateTimeOffset" or "DateOnly" or "TimeOnly" or "TimeSpan" => type.Name,
            _ => null,
        };
    }

    private static DefaultExpression ForEnum(INamedTypeSymbol type)
    {
        var name = SymbolText.Plain(type);
        var members = type.GetMembers().OfType<IFieldSymbol>()
            .Where(f => f.IsConst && !IsObsoleteError(f))
            .Select(f => $"{name}.{SymbolText.Identifier(f.Name)}")
            .ToList();
        return members.Count == 0
            ? DefaultExpression.Fail($"the enum '{SymbolText.Short(type)}' has no members")
            : new($"g.PickRandom<{name}>({string.Join(", ", members)})");
    }

    private static bool IsObsoleteError(IFieldSymbol field) => field.GetAttributes()
        .Any(a => a.AttributeClass?.Name == "ObsoleteAttribute" && a.ConstructorArguments.Any(argument => argument.Value is true));

    private DefaultExpression ForArray(IArrayTypeSymbol type)
    {
        var name = SymbolText.Plain(type);
        var open = new string('{', type.Rank);
        var close = new string('}', type.Rank);
        return Items(For(type.ElementType),
            item => $"new {name} {open} {item} {close}",
            empty: $"new {name} {open} {close}");
    }

    private DefaultExpression ForTuple(INamedTypeSymbol type)
    {
        var items = new List<string>();
        foreach (var element in type.TupleElements)
        {
            var made = ForMember(element.Type);
            if (made.Expression is null)
                return made;
            items.Add(made.Expression);
        }
        return new($"({string.Join(", ", items)})");
    }

    /// <summary>A collection with one item, or null when the type is not a collection.</summary>
    private DefaultExpression? ForCollection(INamedTypeSymbol type)
    {
        const string generic = "global::System.Collections.Generic.";
        var name = SymbolText.Plain(type);
        var metadataName = type.OriginalDefinition.ToDisplayString(MetadataName);

        if ((FindInterface(type, "System.Collections.Generic.IDictionary")
            ?? FindInterface(type, "System.Collections.Generic.IReadOnlyDictionary")) is { } dictionary)
        {
            var pair = $"<{SymbolText.Reference(dictionary.TypeArguments[0])}, {SymbolText.Reference(dictionary.TypeArguments[1])}>";
            Func<string, string>? convert = metadataName switch
            {
                "System.Collections.Generic.IDictionary" or "System.Collections.Generic.IReadOnlyDictionary" => items => items,
                "System.Collections.Immutable.ImmutableDictionary" or "System.Collections.Immutable.IImmutableDictionary"
                    => items => $"global::System.Collections.Immutable.ImmutableDictionary.CreateRange{pair}({items})",
                "System.Collections.Immutable.ImmutableSortedDictionary"
                    => items => $"global::System.Collections.Immutable.ImmutableSortedDictionary.CreateRange{pair}({items})",
                "System.Collections.Frozen.FrozenDictionary"
                    => items => $"global::System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary{pair}({items})",
                "System.Collections.ObjectModel.ReadOnlyDictionary" => items => $"new {name}({items})",
                _ => null,
            };
            if (convert is null && !HasConstructor(type))
                return UnknownCollection(type);

            var created = convert is null ? $"new {name}()" : $"new {generic}Dictionary{pair}()";
            convert ??= items => items;
            return Items(Entry(dictionary), entry => convert($"{created} {{ {entry} }}"), convert(created));
        }

        if (FindInterface(type, "System.Collections.Generic.IEnumerable") is not { } sequence)
            return type.AllInterfaces.Any(i => i.SpecialType == SpecialType.System_Collections_IEnumerable)
                ? UnknownCollection(type)
                : null;

        var element = sequence.TypeArguments[0];
        var elementName = SymbolText.Reference(element);
        if (metadataName is "System.Collections.Generic.ISet" or "System.Collections.Generic.IReadOnlySet")
            return Items(For(element), item => $"new {generic}HashSet<{elementName}>() {{ {item} }}", $"new {generic}HashSet<{elementName}>()");
        if (TakesCollectionExpression(type))
            return Items(For(element), item => $"({name})[{item}]", $"({name})[]");
        if (HasConstructor(type, compilation.CreateArrayTypeSymbol(element)))
            return Items(For(element), item => $"new {name}(new {elementName}[] {{ {item} }})", $"new {name}(new {elementName}[] {{ }})");
        return UnknownCollection(type);
    }

    private DefaultExpression Entry(INamedTypeSymbol dictionary)
    {
        var key = For(dictionary.TypeArguments[0]);
        if (key.Expression is null)
            return key;
        return Wrap(For(dictionary.TypeArguments[1]), value => $"[{key.Expression}] = {value}");
    }

    private static DefaultExpression UnknownCollection(INamedTypeSymbol type)
        => DefaultExpression.Fail($"LeanFake cannot fill the collection type '{SymbolText.Short(type)}'");

    private bool TakesCollectionExpression(INamedTypeSymbol type)
        => type.OriginalDefinition.SpecialType is SpecialType.System_Collections_Generic_IEnumerable_T
                or SpecialType.System_Collections_Generic_ICollection_T or SpecialType.System_Collections_Generic_IList_T
                or SpecialType.System_Collections_Generic_IReadOnlyCollection_T
                or SpecialType.System_Collections_Generic_IReadOnlyList_T
            || type.GetAttributes().Any(a => a.AttributeClass?.Name == "CollectionBuilderAttribute")
            || (HasConstructor(type) && HasAdd(type));

    private bool HasAdd(INamedTypeSymbol? type)
    {
        for (; type is not null; type = type.BaseType)
        {
            if (type.GetMembers("Add").OfType<IMethodSymbol>()
                .Any(m => m is { IsStatic: false, Parameters.Length: 1 } && compilation.IsSymbolAccessibleWithin(m, recipe)))
                return true;
        }
        return false;
    }

    private bool HasConstructor(INamedTypeSymbol type, ITypeSymbol? argument = null)
        => type is { TypeKind: TypeKind.Class or TypeKind.Struct, IsAbstract: false }
            && type.InstanceConstructors.Any(c => compilation.IsSymbolAccessibleWithin(c, recipe)
                && c.Parameters.Length == (argument is null ? 0 : 1)
                && (argument is null || compilation.HasImplicitConversion(argument, c.Parameters[0].Type)));

    private static INamedTypeSymbol? FindInterface(INamedTypeSymbol type, string metadataName)
        => type.AllInterfaces.Prepend(type).FirstOrDefault(i => i is { TypeKind: TypeKind.Interface, IsGenericType: true }
            && i.OriginalDefinition.ToDisplayString(MetadataName) == metadataName);

    private DefaultExpression ForObject(INamedTypeSymbol type)
    {
        var name = SymbolText.Short(type);
        if (type.TypeKind == TypeKind.Interface)
            return DefaultExpression.Fail($"'{name}' is an interface");
        if (type.IsAbstract)
            return DefaultExpression.Fail($"'{name}' is abstract");
        // A random argument can make a framework type throw at run time, for example new CultureInfo("k3x9").
        if (IsFrameworkType(type) && !type.Name.Equals("KeyValuePair", StringComparison.Ordinal))
            return DefaultExpression.Fail($"LeanFake has no value for the type '{name}'");
        if (!_open.Add(type))
            return new(null, $"'{name}' contains itself, and no member on the way can be null or empty", IsCycle: true);

        try
        {
            if (++_nestedObjects > MaxNestedObjects)
                return DefaultExpression.Fail($"the value holds more than {MaxNestedObjects} nested objects");
            if (ObjectShape.Read(type, recipe, compilation) is not { } shape)
                return DefaultExpression.Fail($"'{name}' has no constructor that the recipe can call");

            var values = new Dictionary<Settable, string>();
            foreach (var settable in shape.Settables)
            {
                var made = ForMember(settable.Type);
                if (made.Expression is null)
                    return made with { Member = made.Member ?? $"{name}.{settable.Name}" };
                values.Add(settable, made.Expression);
            }
            return new(shape.Construct(type, settable => values[settable], declareLocal));
        }
        finally
        {
            _open.Remove(type);
        }
    }

    private static bool IsFrameworkType(INamedTypeSymbol type)
    {
        var space = type.ContainingNamespace;
        while (space is { IsGlobalNamespace: false, ContainingNamespace.IsGlobalNamespace: false })
            space = space.ContainingNamespace;
        return space?.Name == "System";
    }

    private static DefaultExpression Items(DefaultExpression item, Func<string, string> withItem, string empty)
        => item.IsCycle ? new(empty) : Wrap(item, withItem);

    private static DefaultExpression Wrap(DefaultExpression made, Func<string, string> wrap)
        => made.Expression is null ? made : new(wrap(made.Expression));
}
