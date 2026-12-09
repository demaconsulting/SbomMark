## SbomMarkLibrary

### Purpose

`SbomMarkLibrary` is the placeholder public type of the scaffold. It gives the package, the public API
analyzer, and the callers one public member to build against: the version of the core library.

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
