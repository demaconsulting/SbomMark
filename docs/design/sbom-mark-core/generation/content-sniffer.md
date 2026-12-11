### ContentSniffer

![Generation Structure](GenerationView.svg)

#### Purpose

`ContentSniffer` classifies a file by its content for the BSI TR-03183-2 properties executable, archive and structured
(decision D22). Its single responsibility is to look at the first bytes of a file and answer, offline and
deterministically, from a fixed magic number table.

The unit is in `ContentSniffer.cs`, which also holds the record `ContentClass`.

#### Data Model

**ContentClass**: `sealed record` — the classification: `Executable`, `Archive` and `Structured` (booleans) and `Kind`
(a `FileKind` of the model: binary, application, archive, source, documentation, image, text or other). `IsBinary`
(derived) is true for an executable whose kind is binary, that is, a PE, ELF or Mach-O image as opposed to a script.
`StaticLibrary` (decision D39) is true for a static library: an `!<arch>` archive that is named `.lib` or `.a`, whose
kind is binary and which is neither executable nor an archive, so it is not an `IsBinary` image.

**HeadLength**: `const int` — 512, the number of leading bytes the sniffer needs (the tar magic ends at offset 262).

**Extension tables**: private arrays of the extensions of structured archives (`.nupkg`, `.snupkg`, `.msi`, `.msix`,
`.jar`, `.vsix`, `.docx`, `.xlsx`, `.pptx`), source, text, documentation and image files.

Generation records the executable, archive and structured flags. It does not record the content kind of a file:
CycloneDX has no field for it, and every save would then warn with SBM2015 (see *Generation Design*). The unit is
stateless and thread-safe.

#### Key Methods

**Sniff**: Classifies a file.

- *Parameters*: `string path` — the file path, used only for its extension; `byte[] head` — the first bytes;
  `int length` — the number of valid bytes in `head`.
- *Returns*: `ContentClass`.
- *Preconditions*: `head` is not null; `length` is at most the length of `head`.
- *Postconditions*: None (pure function).

The rules are applied in this order:

1. The magic numbers of a PE (`MZ`), ELF, Mach-O (both byte orders and widths) and the universal binary image mean an
   executable binary; the universal magic `CAFEBABE` is a Java class file, not an executable, when the extension is
   `.class`.
2. A static library: the eight bytes `!<arch>` and a line feed at the start of a file named `.lib` or `.a` (another ar
   archive, such as a `.deb`, is not a library). It is a binary file type that is neither executable nor an archive.
3. A leading `#!` means an executable script.
4. The magic numbers of zip (including the empty archive form), gzip, cab, compound file (MSI), 7-Zip, RAR and the
   `ustar` tar signature at offset 257 mean an archive; the archive is structured when its extension is one of the
   structured extensions, because those formats have a defined manifest.
5. Anything else is neither executable nor archive; the kind comes from the extension.

#### Error Handling

N/A - the unit has no failure mode. A file shorter than a magic number simply does not match it, and an unknown
content is classified as other.

#### Dependencies

- **SbomModel** — the `FileKind` enumeration (see *SbomModel Design*).
- **.NET BCL** — `Path.GetExtension` and `Array.IndexOf`.

#### Callers

- **PayloadReader** — classifies every payload file (it passes `HeadLength` bytes).
- **DependencyClassifier** — uses `IsBinary` to find the binaries of a project reference.
- **GenerationEngine** — records the flags of each file and attributes the binaries and the static libraries.
