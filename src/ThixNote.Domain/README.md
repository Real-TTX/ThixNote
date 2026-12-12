# ThixNote.Domain

The domain of [ThixNote](https://github.com/Real-TTX/ThixNote), once for the desktop app and MatCloud's module Note:

- `NoteEncryption`, `EncryptionKey`, `InvalidPasswordException`, `InvalidNoteFileException` – a protected note (.txts): `QNSEC1` | iterations | salt |
  nonce | tag | ciphertext, PBKDF2-SHA256, AES-256-GCM; `IsWellFormed` (since 1.1) checks the form without a password – what a server keeps without opening it
- `NoteData`, `NoteItems` – the items of MatCloud's general sync (collections, JSON, content hash)

`fixtures/encryption.json` (in the package too) are the cases MatCloud's browser code must pass. The rules: MatDesign `docs/DOMAIN-PACKAGES.md`.
