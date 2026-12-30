using System.Collections;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AnalyseTool.Hosting.Commands;

namespace AnalyseTool.Tests.WireTypes;

/// <summary>
///     Writes the TypeScript types of the commands: what the pages send and get is what the C# records say. The rules are
///     those of the serializer of the pipeline — camelCase names, enums as strings, null written as null.
/// </summary>
internal sealed class TypeScriptWriter(SourceComments comments)
{
    private readonly NullabilityInfoContext _nullability = new();
    private readonly SortedDictionary<string, Type> _types = new(StringComparer.Ordinal);
    private readonly HashSet<Type> _responses = [];
    private readonly Queue<(Type Type, bool Response)> _open = new();

    /// <summary>Writes the file.</summary>
    /// <param name="commands">The command classes with their request (or <see langword="null" />), their response and whether it can be null.</param>
    /// <param name="events">What the pages get without asking.</param>
    public string Write(IReadOnlyList<(string Name, Type? Request, Type Response, bool Nullable)> commands, IReadOnlyList<Type> events)
    {
        var map = new StringBuilder();
        foreach (var (name, request, response, nullable) in commands.OrderBy(command => command.Name, StringComparer.Ordinal))
        {
            map.Append($"  {name}: {{ request: {(request is null ? "void" : Name(request, false))}; response: {Name(response, true)}{(nullable ? " | null" : "")} }};\n");
        }

        events.ToList().ForEach(type => Name(type, true));
        // Every type a page can get first: one that is sent back too has all its properties
        var bodies = new HashSet<(Type, bool)>();
        while (_open.TryDequeue(out var next))
        {
            if (bodies.Add(next))
            {
                foreach (var property in Properties(next.Type))
                {
                    PropertyType(property, next.Response);
                }
            }
        }

        var text = new StringBuilder("""
                                     // Generated from the C# records of the commands — do not edit.
                                     // Change the record, then run: UPDATE_WIRE_TYPES=1 dotnet run --project tests/AnalyseTool.Tests -c Release.R25
                                     // (PowerShell: $env:UPDATE_WIRE_TYPES=1). The test WireTypes_AreCurrent fails while this file is behind.

                                     """.ReplaceLineEndings("\n"));
        foreach (var type in _types.Values)
        {
            text.Append('\n').Append(Comment(comments.OfType(type), ""));
            text.Append(type.IsEnum ? $"export type {type.Name} = {string.Join(" | ", Enum.GetNames(type).Select(Quote))};\n" : Interface(type));
        }

        text.Append("\n/** Request and response of every command; `void` for a command without input. */\nexport interface Commands {\n").Append(map).Append("}\n");
        text.Append("\nexport type CommandName = keyof Commands;\n");
        return text.ToString();
    }

    private string Interface(Type type)
    {
        var response = _responses.Contains(type);
        var text = new StringBuilder($"export interface {type.Name} {{\n");
        foreach (var property in Properties(type))
        {
            var name = property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(property.Name);
            var (value, nullable) = PropertyType(property, response);
            var omittedWhenNull = property.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition is JsonIgnoreCondition.WhenWritingNull or JsonIgnoreCondition.WhenWritingDefault;
            var optional = response ? omittedWhenNull : nullable || HasDefault(property);
            text.Append(Comment(property.GetCustomAttribute<DescriptionAttribute>()?.Description ?? comments.OfProperty(type, property.Name), "  "));
            text.Append($"  {name}{(optional ? "?" : "")}: {value}{(nullable && !(response && omittedWhenNull) ? " | null" : "")};\n");
        }

        return text.Append("}\n").ToString();
    }

    private static IEnumerable<PropertyInfo> Properties(Type type)
    {
        return type.IsEnum
            ? []
            : type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.GetIndexParameters().Length == 0 && property.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition != JsonIgnoreCondition.Always)
                .OrderBy(property => property.MetadataToken);
    }

    /// <summary>Whether a page may leave the property out: the record has a value for it.</summary>
    private static bool HasDefault(PropertyInfo property)
    {
        var parameter = property.DeclaringType!.GetConstructors()
            .SelectMany(constructor => constructor.GetParameters())
            .FirstOrDefault(parameter => string.Equals(parameter.Name, property.Name, StringComparison.OrdinalIgnoreCase));
        return parameter?.HasDefaultValue ?? property.GetCustomAttribute<RequiredMemberAttribute>() is null;
    }

    private (string Name, bool Nullable) PropertyType(PropertyInfo property, bool response)
    {
        var info = _nullability.Create(property);
        var values = property.GetCustomAttribute<WireValuesAttribute>()?.Values;
        var name = values is null ? Name(info, response) : string.Join(" | ", values.Select(Quote));
        // unknown says null already
        return (name, name != "unknown" && Nullable(info));
    }

    private static bool Nullable(NullabilityInfo info)
    {
        // A property is read by the page (what C# promises), a request property written by it: both sides say the same here
        return System.Nullable.GetUnderlyingType(info.Type) is not null || (!info.Type.IsValueType && info.ReadState == NullabilityState.Nullable);
    }

    private string Name(NullabilityInfo info, bool response)
    {
        var type = info.Type;
        if (Element(type) is not null && (info.ElementType ?? info.GenericTypeArguments.FirstOrDefault()) is { } element)
        {
            var name = Name(element, response);
            return Nullable(element) || name.Contains('|') ? $"({name}{(Nullable(element) ? " | null" : "")})[]" : $"{name}[]";
        }

        if (IsDictionary(type) && info.GenericTypeArguments.Length == 2)
        {
            return $"Record<string, {Name(info.GenericTypeArguments[1], response)}{(Nullable(info.GenericTypeArguments[1]) ? " | null" : "")}>";
        }

        return Name(type, response);
    }

    private string Name(Type type, bool response)
    {
        type = System.Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(Empty))
        {
            return "null";
        }

        if (type == typeof(object) || type == typeof(JsonElement) || typeof(JsonNode).IsAssignableFrom(type))
        {
            return "unknown";
        }

        if (type == typeof(string) || type == typeof(Guid) || type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan) || type == typeof(Uri) || type == typeof(byte[]))
        {
            return "string";
        }

        if (type == typeof(bool))
        {
            return "boolean";
        }

        if (type.IsPrimitive || type == typeof(decimal))
        {
            return "number";
        }

        if (IsDictionary(type))
        {
            return $"Record<string, {Name(type.GetGenericArguments()[1], response)}>";
        }

        if (Element(type) is { } element)
        {
            return $"{Name(element, response)}[]";
        }

        if (type.IsGenericType)
        {
            throw new NotSupportedException($"{type} has no TypeScript name: give the result a record of its own.");
        }

        if (_types.TryGetValue(type.Name, out var known) && known != type)
        {
            throw new NotSupportedException($"{type} and {known} have one name on the wire: rename one of them.");
        }

        _types.TryAdd(type.Name, type);
        if (response)
        {
            _responses.Add(type);
        }

        _open.Enqueue((type, response));
        return type.Name;
    }

    private static bool IsDictionary(Type type)
    {
        return type.IsGenericType && type.GetGenericArguments().Length == 2 && type.GetInterfaces().Append(type)
            .Any(item => item.IsGenericType && (item.GetGenericTypeDefinition() == typeof(IDictionary<,>) || item.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>)));
    }

    private static Type? Element(Type type)
    {
        return type == typeof(string) || type == typeof(byte[]) || IsDictionary(type) || !typeof(IEnumerable).IsAssignableFrom(type) ? null
            : type.IsArray ? type.GetElementType()
            : type.IsGenericType ? type.GetGenericArguments()[0] : null;
    }

    private static string Quote(string value) => $"\"{value}\"";

    private static string Comment(string? text, string indent)
    {
        return string.IsNullOrWhiteSpace(text) ? "" : $"{indent}/** {text.Replace("*/", "*\\/")} */\n";
    }
}
