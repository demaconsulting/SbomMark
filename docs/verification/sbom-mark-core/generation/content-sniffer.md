### ContentSniffer

#### Verification Approach

`ContentSniffer` is verified with a unit test in `Generation/ContentSnifferTests.cs`. The test calls `Sniff` with the
leading bytes of each file kind and a file name; the unit has no dependency, so nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- PE and ELF images are executable binaries; a `#!` line is an executable script that is not a binary.
- A zip is an archive, and is structured only when its extension is one with a defined manifest.
- A Java class file is not executable, and a Markdown file is documentation.

#### Test Scenarios

**ContentSniffer_Sniff_MagicNumbers_ClassifyByContent**: `Sniff` classifies a PE (`MZ`) and an ELF image as binaries, a
`#!` file as an executable that is not a binary, a zip as an archive that is not structured, a `.nupkg` zip as an
archive that is structured, a `CAFEBABE` file named `.class` as not executable, and a Markdown file as not executable
with the kind documentation. This scenario is tested by `ContentSniffer_Sniff_MagicNumbers_ClassifyByContent`.

**ContentSniffer_Sniff_StaticLibraryMagic_IsStaticLibraryNotBinaryImage**: An `!<arch>` file named `.lib` and one named
`.A` are static libraries that are binary file types and neither executable nor archive, so `IsBinary` is false; the
same bytes under `.deb`, and a `.lib` that has only the start of the magic number, are not. This scenario is tested by
`ContentSniffer_Sniff_StaticLibraryMagic_IsStaticLibraryNotBinaryImage`.
