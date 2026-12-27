namespace LeanFake;

/// <summary>
/// Marks a partial class as a recipe for <typeparamref name="T"/>. The generator writes <c>New</c>, one <c>With</c>
/// method pair for each member, <c>Create</c>, and <c>CreateMany</c>.
/// </summary>
/// <param name="rules">
/// The types whose rules this recipe uses. A rule is a static method that takes one <see cref="Gen"/> and has the name
/// of the member that it fills. A rule in the recipe wins over these types, and an earlier type wins over a later one.
/// </param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
#pragma warning disable CS9113 // Only the generator reads the rule types, from the attribute syntax.
public sealed class FakeAttribute<T>(params Type[] rules) : Attribute;
#pragma warning restore CS9113
