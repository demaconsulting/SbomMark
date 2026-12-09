## CycloneDX.Core

This document describes the integration and usage design for the `CycloneDX.Core` OTS software item (the NuGet
package of the same name).

### Purpose

CycloneDX.Core provides the CycloneDX object model, JSON serializer and schema validator. SbomMarkCore uses it inside
the Formats subsystem to read CycloneDX 1.4 to 1.7 documents and to write CycloneDX 1.6 documents, so that the
neutral model never depends on a third-party type. It is chosen because it is the reference .NET library of the
CycloneDX project and ships a `netstandard2.0` build, which the core library needs (decision D9).

### Features Used

- **JSON serializer**: reads CycloneDX 1.4 to 1.7 and writes 1.6; the writer never writes below 1.6.
- **JSON validator**: validates a 1.6 document against the embedded schema; the self-validation and the tests use it,
  and the official schema validates the corpus in CI as an independent check.
- **Object model**: components, dependencies, compositions, licenses, external references and metadata, which the
  CycloneDX reader and writer map from and to the neutral model.

### Integration Pattern

Only the Formats subsystem references the package, and an architecture test checks that no other subsystem does and
that no type of the library appears in the public API. The package is a runtime dependency of the core library
and ships with it; the Tool and MSBuild packages redistribute it and list it in their third-party notices
(decision D25). Output normalization (LF line endings, one final newline, a byte order mark is never written) is
applied by `JsonOutput` after serialization. The package is pinned in the project file, so an upgrade needs a re-run
of the OTS tests on every target framework, including `net481`, and a review of this design.
