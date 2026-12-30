## Polyfill

This document describes the integration and usage design for the `Polyfill` OTS software item (the source-only NuGet
package of the same name).

### Purpose

Polyfill supplies modern language support, such as `required` members, `init` accessors, records and nullable
attributes, and the modern argument guards to the `netstandard2.0` build of the MSBuild task assembly at compile time
(decision D9; since decision D52 the core library targets `net10.0` and `net11.0` and no longer uses it). The task
source then uses the same modern language level as the rest of the repository.

### Features Used

- **Language support types**: the attribute and helper types that the compiler expects for `required` and `init`
  members, records and the nullable annotations, and that the `netstandard2.0` reference assemblies lack.
- **Argument guards**: the `ArgumentNullException.ThrowIfNull` family, enabled by the `PolyArgumentExceptions`
  property of the project.

### Integration Pattern

The MSBuild task project references the package as a private (`PrivateAssets="All"`), compile-time-only dependency and
imports the `Polyfills` namespace globally. Its source is compiled into the task assembly, so the package ships as
embedded code (decision D6): it appears in the SBOM and in `THIRD-PARTY-NOTICES.md` of the MSBuild extension, and
nothing of the package flows to the consumers as a dependency. There is no separate assembly. The task runs in the .NET
Framework MSBuild of Visual Studio as well as in the .NET SDK MSBuild, so the OTS test project uses the same
configuration, so that its tests prove the features on `net481`. The package is referenced by a plain version in the
project file.
