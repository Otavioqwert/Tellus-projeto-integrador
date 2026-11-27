using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tellus.Desktop.Infrastructure;

public sealed class JsonIntBoolConverter : JsonConverter<bool>
{
    public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.True   => true,
            JsonTokenType.False  => false,
            JsonTokenType.Number => reader.GetInt64() != 0,
            JsonTokenType.String => bool.TryParse(reader.GetString(), out var b)
                                    ? b
                                    : (long.TryParse(reader.GetString(), out var n) && n != 0),
            JsonTokenType.Null   => false,
            _ => throw new JsonException($"Não foi possível converter {reader.TokenType} em bool.")
        };
    }

    public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options)
    {
        writer.WriteBooleanValue(value);
    }
}