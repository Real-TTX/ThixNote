using System.Text.Json;
using System.Text.Json.Serialization;

namespace ThixNote.Domain.Tests;

/// <summary>The items of the general sync: the JSON is what MatCloud's contract wrote before (web defaults, nulls left out), and the hash is the content's.</summary>
public sealed class NoteItemsTests
{
    /// <summary>The options of MatCloud's contract (CloudContract.Json) that both apps used for NoteData before the package.</summary>
    private static readonly JsonSerializerOptions Contract = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
        TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver(),
    };

    [Theory]
    [InlineData("Ordner/Titel.md", "Ä <b>& \"so\"</b>", null, null)]
    [InlineData("geheim.txts", null, "UU5TRUMx", null)]
    [InlineData("frei.txt", "jetzt offen", null, true)]
    public void The_json_is_the_contracts(string path, string? content, string? bytes, bool? unprotected)
    {
        var data = new NoteData(path, content, bytes, unprotected);
        Assert.Equal(JsonSerializer.Serialize(data, Contract), NoteItems.Serialize(data));
        Assert.Equal(data, NoteItems.Parse(JsonSerializer.Serialize(data, Contract)));
    }

    [Fact]
    public void What_is_no_item_is_null()
    {
        Assert.Null(NoteItems.Parse(null));
        Assert.Null(NoteItems.Parse("{nope"));
        Assert.Equal("a.md", NoteItems.Parse("""{"PATH":"a.md","content":"x"}""")!.Path);
    }

    [Fact]
    public void The_hash_is_of_the_text_or_of_the_encrypted_bytes()
    {
        Assert.Equal("9d1fe2c3a4b4b16da5ad1e5cba3bb6fcf2ffd1dc73a1a5f1fae6fdc51e0c4cdd".Length, NoteItems.HashOf("x").Length);
        Assert.Equal(NoteItems.HashOf("Hallo"), NoteItems.HashOf(new NoteData("a.md", "Hallo")));
        Assert.Equal(NoteItems.HashOf(new byte[] { 1, 2, 3 }), NoteItems.HashOf(new NoteData("a.txts", null, Convert.ToBase64String(new byte[] { 1, 2, 3 }))));
        Assert.Equal("185f8db32271fe25f561a6fc938b2e264306ec304eda518007d1764826381969", NoteItems.HashOf("Hello"));
    }
}
