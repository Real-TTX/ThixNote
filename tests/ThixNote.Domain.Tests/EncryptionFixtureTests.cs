using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ThixNote.Domain.Tests;

/// <summary>
/// The encryption of a protected note against the fixtures (src/ThixNote.Domain/Fixtures/encryption.json): each file opens with its password to its
/// text, and the text with that key and nonce gives exactly that file. MatCloud's browser code (note-crypt-core.js) passes the same file.
/// <c>THIXNOTE_WRITE_FIXTURES=1 dotnet test --filter Fixture</c> writes it anew (a changed file is a changed format: never for a published version).
/// </summary>
public sealed class EncryptionFixtureTests
{
    private static readonly (string Password, int Iterations, string Text)[] Inputs =
    [
        ("geheim", 1000, "Hallo Welt"),
        ("Pässwört mit Ümlaut €", 1000, "# Tagebuch\n\nÄpfel, Birnen und 🍐 – ein Test mit Umlauten.\n"),
        ("x", 1000, ""),
        ("lang", 2000, string.Concat(Enumerable.Repeat("Eine lange Zeile mit Text. ", 400))),
        ("standard", 600_000, "Mit der Standardzahl an Runden geschützt."),
    ];

    private static readonly JsonSerializerOptions Write = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [Fact]
    public void Fixture_encryption()
    {
        var expected = new JsonObject
        {
            ["about"] = "Protected notes of ThixNote (.txts, ThixNote.Domain NoteEncryption): \"QNSEC1\" | iterations (int32 LE) | salt (16) | nonce (12) | tag (16) | " +
                        "ciphertext; PBKDF2-SHA256 of the UTF-8 password, AES-256-GCM with the magic as additional data. Each case: the file (base64) opens with " +
                        "the password to the text, and the text with salt, iterations and nonce gives exactly the file. Written by ThixNote.Domain's tests.",
            ["cases"] = new JsonArray([.. Inputs.Select((input, index) => (JsonNode)Case(index, input.Password, input.Iterations, input.Text))]),
            ["refused"] = new JsonArray(
                new JsonObject { ["why"] = "wrong password", ["password"] = "falsch", ["file"] = (string)Case(0, "geheim", 1000, "Hallo Welt")["file"]!, ["error"] = "password" },
                new JsonObject { ["why"] = "no magic", ["password"] = "geheim", ["file"] = Convert.ToBase64String(Encoding.UTF8.GetBytes("Hallo Welt, kein Schutz")), ["error"] = "format" },
                new JsonObject { ["why"] = "too short", ["password"] = "geheim", ["file"] = Convert.ToBase64String("QNSEC1"u8.ToArray()), ["error"] = "format" },
                new JsonObject { ["why"] = "no iterations", ["password"] = "geheim", ["file"] = Convert.ToBase64String(NoIterations()), ["error"] = "format" }),
        };

        var text = expected.ToJsonString(Write).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
        if (Environment.GetEnvironmentVariable("THIXNOTE_WRITE_FIXTURES") == "1")
        {
            File.WriteAllText(Path.Combine(SourceFolder(), "encryption.json"), text);
            return;
        }

        var stored = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "encryption.json")).Replace("\r\n", "\n", StringComparison.Ordinal);
        Assert.Equal(stored, text);

        // and every stored case is read by the public functions as the format says
        var file = JsonNode.Parse(stored)!;
        foreach (var c in file["cases"]!.AsArray())
        {
            var (content, key) = NoteEncryption.Decrypt(Convert.FromBase64String((string)c!["file"]!), (string)c["password"]!);
            Assert.Equal((string)c["text"]!, content);
            Assert.Equal((int)c["iterations"]!, key.Iterations);
        }

        foreach (var c in file["cases"]!.AsArray())
        {
            Assert.True(NoteEncryption.IsWellFormed(Convert.FromBase64String((string)c!["file"]!)));
        }

        foreach (var r in file["refused"]!.AsArray())
        {
            var bytes = Convert.FromBase64String((string)r!["file"]!);
            Assert.Equal((string)r["error"]! == "password", NoteEncryption.IsWellFormed(bytes));
            if ((string)r["error"]! == "password")
            {
                Assert.Throws<InvalidPasswordException>(() => NoteEncryption.Decrypt(bytes, (string)r["password"]!));
            }
            else
            {
                Assert.Throws<InvalidNoteFileException>(() => NoteEncryption.Decrypt(bytes, (string)r["password"]!));
            }
        }
    }

    /// <summary>A whole header with 0 iterations: no key can be derived from it, so it is no protected note.</summary>
    private static byte[] NoIterations()
    {
        var bytes = new byte[6 + 4 + 16 + 12 + 16 + 4];
        "QNSEC1"u8.CopyTo(bytes);
        return bytes;
    }

    [Fact]
    public void Well_formed_is_the_whole_header_with_iterations_and_nothing_is_derived()
    {
        Assert.False(NoteEncryption.IsWellFormed(null));
        Assert.False(NoteEncryption.IsWellFormed([]));
        Assert.False(NoteEncryption.IsWellFormed(NoIterations()));
        Assert.True(NoteEncryption.IsWellFormed(NoteEncryption.Encrypt("x", NoteEncryption.CreateKey("p"))));
        Assert.Throws<InvalidNoteFileException>(() => NoteEncryption.Decrypt(NoIterations(), "geheim"));
    }

    [Fact]
    public void A_new_encryption_opens_again_and_takes_a_fresh_nonce()
    {
        var key = NoteEncryption.CreateKey("geheim");
        var a = NoteEncryption.Encrypt("Text", key);
        var b = NoteEncryption.Encrypt("Text", key);
        Assert.NotEqual(Convert.ToBase64String(a), Convert.ToBase64String(b));
        Assert.Equal("Text", NoteEncryption.Decrypt(a, key));
        Assert.Equal("Text", NoteEncryption.Decrypt(b, "geheim").Content);
        Assert.True(NoteEncryption.LooksEncrypted(a));
    }

    private static JsonObject Case(int index, string password, int iterations, string text)
    {
        // salt and nonce from the case's number: the same input always gives the same file
        var salt = Enumerable.Range(0, 16).Select(i => (byte)(index * 31 + i * 7 + 1)).ToArray();
        var nonce = Enumerable.Range(0, 12).Select(i => (byte)(index * 17 + i * 11 + 3)).ToArray();
        var key = new EncryptionKey(salt, NoteEncryption.DeriveKey(password, salt, iterations), iterations);
        return new JsonObject
        {
            ["password"] = password,
            ["iterations"] = iterations,
            ["salt"] = Convert.ToBase64String(salt),
            ["nonce"] = Convert.ToBase64String(nonce),
            ["text"] = text,
            ["file"] = Convert.ToBase64String(NoteEncryption.Encrypt(text, key, nonce)),
        };
    }

    private static string SourceFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ThixNote.slnx")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir?.FullName ?? throw new InvalidOperationException("ThixNote.slnx not found"), "src", "ThixNote.Domain", "Fixtures");
    }
}
