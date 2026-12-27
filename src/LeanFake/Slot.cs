using System.ComponentModel;

namespace LeanFake;

/// <summary>Generated code uses this type. It holds the override of one member: a value, a rule, or nothing.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public readonly struct Slot<T>
{
    private readonly T _value;
    private readonly Func<Gen, T>? _rule;

    public Slot(T value)
    {
        _value = value;
        IsSet = true;
    }

    public Slot(Func<Gen, T> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        _value = default!;
        _rule = rule;
        IsSet = true;
    }

    public bool IsSet { get; }

    public T Get(Gen g) => _rule is null ? _value : _rule(g);
}
