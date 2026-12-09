## CycloneDX.Spdx

This document describes the integration and usage design for the `CycloneDX.Spdx` OTS software item (the NuGet
package of the same name).

### Purpose

CycloneDX.Spdx provides an SPDX 2.3 object model and JSON serializer. SbomMarkCore uses its model inside the Formats
subsystem to read SPDX 2.2 and 2.3 documents and to write SPDX 2.3 documents natively from the neutral model.
The companion conversion package (`CycloneDX.Spdx.Interop`) is deliberately not used, because converting from CycloneDX
loses relationships, suppliers and creators and produces invalid SPDX. SbomMark also has no dependency on SpdxModel.

### Features Used

- **SPDX 2.3 model** (`CycloneDX.Spdx.Models.v2_3`): the document, creation information, packages, files, checksums,
  relationships with their comments, external references and extracted licensing information.
- **JSON serializer** (`CycloneDX.Spdx.Serialization.JsonSerializer`): `Deserialize` reads the SPDX JSON form into the
  2.3 model for `SpdxReader`, and `Serialize` writes the documents of `SpdxWriter`. The version written is fixed at
  2.3; `FormatDetector` probes the `spdxVersion` in the raw JSON first, so that 2.2 documents load through the 2.3
  model and unsupported versions are rejected before the serializer is called.
- **Validation** (`CycloneDX.Spdx.Validation.JsonValidator`): checks the schema only, and only the core library tests
  use it. The official SPDX validator (`pyspdxtools`) is the real gate in CI.

### Integration Pattern

Only the Formats subsystem references the package, with the same architecture rules as for CycloneDX.Core. It is used
through the `Models.v2_3` model and the `Serialization.JsonSerializer` only, never through the conversion package. The
package is a runtime package dependency of the core library; the Tool package redistributes it and acknowledges it in
`THIRD-PARTY-NOTICES.md` (decision D25). The semantic rules that the validator does not check (a SHA-1 on every file,
`filesAnalyzed` consistent with the files, prefixed suppliers, a DESCRIBES relationship, text for every `LicenseRef-`)
are the responsibility of `SpdxWriter`. The `netstandard2.0` build of the library also runs on .NET Framework, which
the OTS tests and the core library tests exercise on `net481`. The package is pinned in the project file.
