## Polyfill

This document describes the integration and usage design for the `Polyfill` OTS software item (the source-only NuGet
package of the same name).

### Purpose

Polyfill supplies modern language support, such as `required` members, `init` accessors and nullable attributes, to the
`netstandard2.0` build of SbomMarkCore at compile time (decision D9). The core library source then uses one modern
language level for all target frameworks.

### Features Used

- **Language support types**: the attribute and helper types that the compiler expects and that the `netstandard2.0`
  reference assemblies lack.

### Integration Pattern

The core library references the package as a private, source-only dependency. Its source is compiled into the
`netstandard2.0` assembly, so the package ships as embedded code (decision D6): it stays a runtime OTS item of
SbomMarkCore, appears in the SBOM and in the third-party notices, and nothing of the package flows to the consumers of
the core library as a dependency. There is no separate assembly and no effect on `net10.0` and `net11.0`. The package
is pinned in the project file.
