using System.Text.Json;
using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// HashSet reuses holes after removals. Its enumeration order is not a saved
// gameplay property and changes after restoring a compact JSON array.
internal sealed class PcFlagSetConverter : JsonConverter<HashSet<string>>
{
    public override HashSet<string> Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)=>
        new(JsonSerializer.Deserialize<string[]>(ref reader,options)??throw new JsonException("Missing flags."),StringComparer.Ordinal);
    public override void Write(Utf8JsonWriter writer,HashSet<string> value,JsonSerializerOptions options)
    {writer.WriteStartArray();foreach(var flag in value.Order(StringComparer.Ordinal))writer.WriteStringValue(flag);writer.WriteEndArray();}
}
