using Microsoft.CodeAnalysis;

namespace LeanFake.Generator;

/// <summary>A value that an object needs, and the place where the generated expression puts it.</summary>
/// <param name="Name">The name of the member, or of the constructor parameter with a capital when no member matches.</param>
/// <param name="InConstructor">A constructor parameter takes the value.</param>
/// <param name="InInitializer">The object initializer sets the value.</param>
internal sealed record Settable(string Name, ITypeSymbol Type, bool InConstructor, bool InInitializer);

/// <summary>How to build an object: the values for the constructor in order, then the values for the initializer.</summary>
internal sealed class ObjectShape(IReadOnlyList<Settable> settables)
{
    public IReadOnlyList<Settable> Settables => settables;

    /// <summary>The shape of a type, or null when <paramref name="within"/> can call no constructor of it.</summary>
    public static ObjectShape? Read(INamedTypeSymbol type, INamedTypeSymbol within, Compilation compilation)
    {
        if (ChooseConstructor(type, within, compilation) is not { } constructor)
            return null;

        var members = MembersOf(type, within, compilation);
        var setsRequired = constructor.GetAttributes().Any(a => a.AttributeClass?.Name == "SetsRequiredMembersAttribute");
        var settables = new List<Settable>();

        foreach (var parameter in constructor.Parameters)
        {
            var member = members.FirstOrDefault(m => m.Name == parameter.Name)
                ?? members.FirstOrDefault(m => string.Equals(m.Name, parameter.Name, StringComparison.OrdinalIgnoreCase));
            var name = member?.Name ?? char.ToUpperInvariant(parameter.Name[0]) + parameter.Name.Substring(1);
            // C# makes each caller set a required member, also when the constructor sets it.
            settables.Add(new(name, parameter.Type, InConstructor: true,
                InInitializer: member is not null && !setsRequired && IsRequired(member)));
        }

        foreach (var member in members)
        {
            if (settables.All(s => s.Name != member.Name) && SettableType(member, within, compilation) is { } memberType)
                settables.Add(new(member.Name, memberType, InConstructor: false, InInitializer: true));
        }
        return new(settables);
    }

    /// <summary>The expression that builds the object.</summary>
    /// <param name="valueOf">The expression for each value.</param>
    /// <param name="declareLocal">Declares a local of the type and returns its name.</param>
    /// <param name="lineStart">The text before each value, for one value on each line.</param>
    public string Construct(INamedTypeSymbol type, Func<Settable, string> valueOf, Func<ITypeSymbol, string> declareLocal,
        string lineStart = "")
    {
        var arguments = new List<string>();
        var assignments = new List<string>();
        foreach (var settable in settables)
        {
            var value = valueOf(settable);
            if (settable is { InConstructor: true, InInitializer: true })
            {
                var local = declareLocal(settable.Type);
                arguments.Add($"{lineStart}{local} = {value}");
                value = local;
            }
            else if (settable.InConstructor)
            {
                arguments.Add(lineStart + value);
            }
            if (settable.InInitializer)
                assignments.Add($"{lineStart}{SymbolText.Identifier(settable.Name)} = {value}");
        }

        var initializer = assignments.Count == 0 ? "" : $" {{ {string.Join(", ", assignments)} }}";
        return $"new {SymbolText.Plain(type)}({string.Join(", ", arguments)}){initializer}";
    }

    // The parameterless constructor wins, as in AutoBogus. If there is none, the longest one fills the most members. The
    // implicit constructor of a struct comes last, because it leaves the get-only members of the struct empty.
    private static IMethodSymbol? ChooseConstructor(INamedTypeSymbol type, INamedTypeSymbol within, Compilation compilation)
    {
        var callable = type.InstanceConstructors
            .Where(c => compilation.IsSymbolAccessibleWithin(c, within)
                && c.Parameters.All(p => p.RefKind is RefKind.None or RefKind.In && !p.Type.IsRefLikeType)
                && !IsCopyConstructor(c, type))
            .OrderByDescending(c => c.Parameters.Length)
            .ToList();
        return callable.FirstOrDefault(c => c.Parameters.Length == 0 && !(type.IsValueType && c.IsImplicitlyDeclared))
            ?? callable.FirstOrDefault();
    }

    private static bool IsCopyConstructor(IMethodSymbol constructor, INamedTypeSymbol type)
        => constructor.Parameters.Length == 1
            && SymbolEqualityComparer.Default.Equals(constructor.Parameters[0].Type, type);

    /// <summary>
    /// The properties and fields that the recipe can name, those of the bases first. A hidden or overridden member is
    /// left out. A private field is left out too, so that the parameter <c>name</c> means the property <c>Name</c>.
    /// </summary>
    private static List<ISymbol> MembersOf(INamedTypeSymbol type, INamedTypeSymbol within, Compilation compilation)
    {
        var hidden = new HashSet<string>();
        var levels = new Stack<List<ISymbol>>();
        for (var level = type; level is not null; level = level.BaseType)
        {
            var declared = level.GetMembers()
                .Where(m => m is IPropertySymbol { IsStatic: false, IsIndexer: false }
                    or IFieldSymbol { IsStatic: false, IsImplicitlyDeclared: false })
                .Where(m => !hidden.Contains(m.Name) && compilation.IsSymbolAccessibleWithin(m, within))
                .ToList();
            levels.Push(declared);
            hidden.UnionWith(declared.Select(m => m.Name));
        }
        return levels.SelectMany(level => level).ToList();
    }

    private static ITypeSymbol? SettableType(ISymbol member, INamedTypeSymbol within, Compilation compilation) => member switch
    {
        IFieldSymbol { IsReadOnly: false } field => field.Type,
        IPropertySymbol property when FindSetter(property) is { } setter
            && compilation.IsSymbolAccessibleWithin(setter, within) => property.Type,
        _ => null,
    };

    // An override can declare only the getter. The setter of the base then still works.
    private static IMethodSymbol? FindSetter(IPropertySymbol property)
        => property.SetMethod ?? (property.OverriddenProperty is { } overridden ? FindSetter(overridden) : null);

    private static bool IsRequired(ISymbol member)
        => member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true };
}
