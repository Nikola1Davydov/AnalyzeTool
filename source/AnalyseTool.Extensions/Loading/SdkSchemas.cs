using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.AI;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace AnalyseTool.Extensions.Loading;

/// <summary>
///     The JSON schemas of extension commands. The payload and the result travel through Newtonsoft, the schema generator reads
///     System.Text.Json: here it is told what Newtonsoft really writes, because an MCP client checks a result against its schema.
/// </summary>
internal static class SdkSchemas
{
    /// <summary>What a caller sends: camelCase names (they are matched without regard to case), enums by name.</summary>
    public static JsonElement? Input(Type? type, ICollection<string> problems)
    {
        return Create(type, false, problems);
    }

    /// <summary>What comes back: the names and the enums as Newtonsoft writes them.</summary>
    public static JsonElement? Output(Type? type, ICollection<string> problems)
    {
        return Create(type, true, problems);
    }

    private static JsonElement? Create(Type? type, bool output, ICollection<string> problems)
    {
        if (type is null)
        {
            return null;
        }

        try
        {
            var schema = JsonNode.Parse(AIJsonUtilities.CreateJsonSchema(type, serializerOptions: Options(output)).GetRawText())!;
            RelaxNullableRequired(schema);
            if (output)
            {
                // A command may return null, which reaches an AI client as an empty object: that must fit the schema too
                (schema as JsonObject)?.Remove("required");
            }

            return JsonSerializer.SerializeToElement(schema);
        }
        catch (Exception exception)
        {
            problems.Add($"No JSON schema for {type.FullName}: {exception.Message}");
            return null;
        }
    }

    /// <summary>New ones for every schema: they keep the types they saw, which would keep the extension from unloading.</summary>
    private static JsonSerializerOptions Options(bool output)
    {
        var newtonsoft = new DefaultContractResolver();
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            IncludeFields = true,
            NumberHandling = JsonNumberHandling.Strict,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { info => Follow(info, newtonsoft, output) } }
        };
        options.Converters.Add(new EnumNames(newtonsoft, output));
        return options;
    }

    private static void Follow(JsonTypeInfo info, DefaultContractResolver newtonsoft, bool output)
    {
        if (info.Kind != JsonTypeInfoKind.Object || newtonsoft.ResolveContract(info.Type) is not JsonObjectContract contract)
        {
            return;
        }

        for (var index = info.Properties.Count - 1; index >= 0; index--)
        {
            var property = info.Properties[index];
            var name = (property.AttributeProvider as MemberInfo)?.Name;
            var written = contract.Properties.FirstOrDefault(item => item.UnderlyingName == name);
            if (written is null || written.Ignored)
            {
                info.Properties.RemoveAt(index);
                continue;
            }

            if (output || written.PropertyName != name)
            {
                property.Name = written.PropertyName!;
            }

            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (output && type.IsEnum && written.Converter is StringEnumConverter)
            {
                property.CustomConverter = new JsonStringEnumConverter();
            }
        }
    }

    /// <summary>A nullable property is optional for a caller: «required» stays only for what cannot be null.</summary>
    private static void RelaxNullableRequired(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["required"] is JsonArray required && obj["properties"] is JsonObject properties)
                {
                    for (var index = required.Count - 1; index >= 0; index--)
                    {
                        if (required[index]?.GetValue<string>() is { } name && properties[name] is JsonObject property
                                                                             && property["type"] is JsonArray kinds
                                                                             && kinds.Any(kind => kind?.GetValue<string>() == "null"))
                        {
                            required.RemoveAt(index);
                        }
                    }

                    if (required.Count == 0)
                    {
                        obj.Remove("required");
                    }
                }

                foreach (var (_, child) in obj.ToList())
                {
                    if (child is not null)
                    {
                        RelaxNullableRequired(child);
                    }
                }

                break;
            case JsonArray array:
                foreach (var child in array.OfType<JsonNode>())
                {
                    RelaxNullableRequired(child);
                }

                break;
        }
    }

    /// <summary>Enums by name: always in the input, in the output only where Newtonsoft is told to write names, not numbers.</summary>
    private sealed class EnumNames(DefaultContractResolver newtonsoft, bool output) : JsonConverterFactory
    {
        private readonly JsonStringEnumConverter _names = new();

        public override bool CanConvert(Type typeToConvert)
        {
            return typeToConvert.IsEnum && (!output || newtonsoft.ResolveContract(typeToConvert).Converter is StringEnumConverter);
        }

        public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            return _names.CreateConverter(typeToConvert, options);
        }
    }
}
