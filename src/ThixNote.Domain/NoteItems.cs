using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ThixNote.Domain;

/// <summary>
/// The data of a note in MatCloud's general sync (app <c>note</c>, collection <see cref="NoteItems.NotesCollection"/>, key = a GUID): the path and the
/// text of a .md or .txt note, or the encrypted bytes (base64) of a .txts note – the cloud never sees the text of a protected note.
/// <see cref="Unprotected"/> (<c>"unprotected": true</c>) is written only on the one push of a deliberate "Schutz aufheben" of a protected note.
/// </summary>
public sealed record NoteData(string Path, string? Content = null, string? Bytes = null, bool? Unprotected = null);

/// <summary>
/// The items of ThixNote in the general sync, once for ThixNote and MatCloud's module Note: the collections, the JSON of <see cref="NoteData"/>
/// (camelCase, nulls left out – source-generated, the same as MatCloud's contract writes it) and the content hash (SHA-256 hex of the UTF-8 text, or of
/// the encrypted bytes).
/// </summary>
public static class NoteItems
{
    public const string NotesCollection = "notes";

    /// <summary>Every folder is an item of its own (key = its path, data <c>{}</c>).</summary>
    public const string FoldersCollection = "folders";

    public static string Serialize(NoteData data) => JsonSerializer.Serialize(data, NoteJsonContext.Default.NoteData);

    /// <summary>The data of an item, or null when it is none (missing or not JSON); what a caller needs of it (a path, text or bytes) it checks itself.</summary>
    public static NoteData? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(json, NoteJsonContext.Default.NoteData);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string HashOf(string text) => HashOf(Encoding.UTF8.GetBytes(text));

    public static string HashOf(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    /// <summary>The hash of an item's content: of the encrypted bytes when it has them, else of its text.</summary>
    public static string HashOf(NoteData data) => data.Bytes is { } bytes ? HashOf(Convert.FromBase64String(bytes)) : HashOf(data.Content ?? string.Empty);
}

/// <summary>The source-generated JSON of <see cref="NoteData"/> (the web defaults of MatCloud's contract: camelCase, case-insensitive, nulls left out).</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(NoteData))]
internal sealed partial class NoteJsonContext : JsonSerializerContext;
