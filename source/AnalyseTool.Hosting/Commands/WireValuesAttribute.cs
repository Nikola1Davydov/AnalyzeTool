namespace AnalyseTool.Hosting.Commands;

/// <summary>
///     The only values a text property has on the wire: the generated TypeScript type is their union instead of
///     <c>string</c>, so a page cannot compare with a value that never comes.
/// </summary>
/// <param name="values">The values, as they are written.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property)]
public sealed class WireValuesAttribute(params string[] values) : Attribute
{
    /// <summary>Gets the values.</summary>
    public IReadOnlyList<string> Values { get; } = values;
}
