using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AnalyseTool.Sdk
{
    /// <summary>The request payload passed to a command, wrapping the incoming JSON.</summary>
    public sealed class RevitPayload
    {
        private readonly JToken _token;

        internal RevitPayload(JToken? token)
        {
            _token = token ?? JValue.CreateNull();
        }

        /// <summary>Deserializes the payload into <typeparamref name="T"/> (case-insensitive). Returns
        /// the type's default when the payload is null/empty.</summary>
        public T? As<T>() => _token.ToObject<T>();

        /// <summary>The payload as the request of a typed command: no payload is an empty one, so the members
        /// have their defaults.</summary>
        internal T AsRequest<T>() where T : class =>
            (_token.Type == JTokenType.Null ? new JObject() : _token).ToObject<T>()
            ?? throw new InvalidOperationException($"The payload is no {typeof(T).Name}.");

        /// <summary>The raw JSON of the payload, if you'd rather parse it yourself.</summary>
        public string RawJson => _token.ToString(Formatting.None);
    }
}
