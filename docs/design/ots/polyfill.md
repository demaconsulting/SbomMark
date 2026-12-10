## Polyfill

This document describes the integration and usage design for the `Polyfill` OTS software item (the source-only NuGet
package of the same name).

### Purpose

Polyfill supplies modern language support, such as `required` members, `init` accessors, records and nullable
attributes, and the modern argument guards to the `netstandard2.0` build of SbomMarkCore at compile time
(decision D9). The core library source then uses one modern language level for all target frameworks.

### Features Used

- **Language support types**: the attribute and helper types that the compiler expects for `required` and `init`
  members, records and the nullable annotations, and that the `netstandard2.0` reference assemblies lack.
- **Argument guards**: the `ArgumentNullException.ThrowIfNull` family, enabled by the `PolyArgumentExceptions`
  property of the project.

### Integration Pattern

The core library references the package as a private (`PrivateAssets="All"`), compile-time-only dependency and imports
the `Polyfills` namespace globally. Its source is compiled into the core library assembly, so the package ships as
embedded code (decision D6): it stays a runtime OTS item of SbomMarkCore, appears in the SBOM and in
`THIRD-PARTY-NOTICES.md`, and nothing of the package flows to the consumers of the core library as a dependency (the
package layout test checks that the package manifest does not name it). There is no separate assembly; on `net10.0`
and `net11.0` the framework already provides almost everything, so Polyfill adds little there. The OTS test project
uses the same configuration, so that its tests prove the features on `net481`. The package is pinned in the project
file.
