## SbomMarkLibrary

### Purpose

`SbomMarkLibrary` is the one public source of the informational version of the core library. Callers (the MSBuild task
and the command-line tool) print it so that a build log or a support request names the engine version, and the
generation engines stamp it into the tool version of the creation information of every SBOM they write. It gives the
package, the public API analyzer and the callers one stable public member to build against; it holds no SBOM logic.

### Data Model

`SbomMarkLibrary` is a static class with one read-only property:

- `Version` (`string`): the informational version of the core library, read once when the class is first
  used. It is never null or empty.

### Key Methods

**Version** (property getter): returns the stored version.

**ReadVersion** (private): reads the `AssemblyInformationalVersionAttribute` of the core library assembly.
When the attribute is absent it falls back to the assembly version, and then to `0.0.0`.

### Error Handling

N/A - reading the attributes of the library's own assembly cannot fail.

### Dependencies

N/A - uses only `System.Reflection` of the .NET base class library.

### Callers

- `SbomMarkTask` (SbomMarkMsbuild) reports the version in the build log.
- `Program` (SbomMarkTool) reports the version when the tool runs its main function.
- `GenerationEngine` and `FolderEngine` (Generation) record it as the version of the SbomMark tool in the creation
  information of the SBOM.
