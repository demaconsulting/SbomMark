## CycloneDX.Core

This document describes the integration and usage design for the `CycloneDX.Core` OTS software item (the NuGet
package of the same name).

### Purpose

CycloneDX.Core provides the CycloneDX object model, JSON serializer and schema validator. SbomMarkCore uses it inside
the Formats subsystem to read CycloneDX 1.4 to 1.6 documents and to write CycloneDX 1.6 documents, so that the
neutral model never depends on a third-party type. It is chosen because it is the reference .NET library of the
CycloneDX project and ships a `netstandard2.0` build, which the core library needs (decision D9).

### Features Used

- **JSON serializer** (`CycloneDX.Json.Serializer`): `Deserialize` reads CycloneDX 1.4 to 1.6, including the legacy
  `tools` array of 1.4, for `CycloneDxReader`; `Serialize` writes the documents of `CycloneDxWriter` with the
  specification version fixed at 1.6, so the writer never writes below 1.6. CycloneDX 1.7 input is designed for PR 4
  (decision D24); until then `FormatDetector` rejects it before the serializer is called.
- **Object model** (`CycloneDX.Models`): the BOM, metadata, components and their scopes, hashes, licenses with
  acknowledgement, external references, properties, dependencies and compositions, which the reader and writer map
  from and to the neutral model.
- **JSON validator** (`CycloneDX.Json.Validator`): validates a document against the embedded CycloneDX 1.6 schema,
  offline. The core library tests use it to check every written document; the library does not call it at run time.
  The official schema files are applied again in CI by the Python `jsonschema` package as an independent check.

### Integration Pattern

Only the Formats subsystem references the package, and the architecture tests check that no type of the library
appears in the public API or in the Model subsystem. The package is a runtime package dependency of the core library;
the Tool package redistributes it with its own dependencies and acknowledges them in `THIRD-PARTY-NOTICES.md`
(decision D25). On `netstandard2.0` the package brings System.Text.Json and its compatibility packages; on `net10.0`
and `net11.0` System.Text.Json is part of the framework. The `netstandard2.0` build of the library also runs on .NET
Framework, which the OTS tests and the core library tests exercise on `net481`. Output normalization (LF line endings,
one final newline, no byte order mark) is applied by `JsonOutput` after serialization. The package is pinned in the
project file, so an upgrade needs a re-run of the OTS tests on every target framework, including `net481`, and a
review of this design.
