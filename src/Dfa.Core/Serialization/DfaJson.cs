using System.Text.Json;
using System.Text.Json.Serialization;
using Dfa.Core.Models;

namespace Dfa.Core.Serialization;

public static class DfaJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };
    public static string Serialize(DfaDocument document) => JsonSerializer.Serialize(document, Options);
    public static DfaDocument Deserialize(string json) => JsonSerializer.Deserialize<DfaDocument>(json, Options)
        ?? throw new InvalidDataException("Fișierul nu conține un document AFD valid.");
    public static Task SaveAsync(DfaDocument document, Stream stream, CancellationToken token = default) =>
        JsonSerializer.SerializeAsync(stream, document, Options, token);
    public static async Task<DfaDocument> LoadAsync(Stream stream, CancellationToken token = default) =>
        await JsonSerializer.DeserializeAsync<DfaDocument>(stream, Options, token)
        ?? throw new InvalidDataException("Fișierul JSON este gol sau invalid.");
}
