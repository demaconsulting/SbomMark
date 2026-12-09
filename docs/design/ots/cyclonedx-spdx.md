## CycloneDX.Spdx

This document describes the integration and usage design for the `CycloneDX.Spdx` OTS software item (the NuGet
package of the same name).

### Purpose

CycloneDX.Spdx provides an SPDX 2.3 object model and JSON serializer. SbomMarkCore uses its model inside the Formats
subsystem to read SPDX 2.2 and 2.3 documents and to write SPDX 2.3 documents natively from the neutral model.
The companion conversion package (`CycloneDX.Spdx.Interop`) is deliberately not used, because converting from CycloneDX
loses relationships, suppliers and creators and produces invalid SPDX. SbomMark also has no dependency on SpdxModel.

### Features Used

- **SPDX 2.3 model**: packages, files, checksums, relationships, creation info, external references and extracted
  licensing information.
- **JSON serializer**: reads and writes the SPDX JSON form. The version written is fixed at 2.3, and the
  `spdxVersion` is probed in the raw JSON first when reading, so that 2.2 documents load.
- **Validation**: the library validates the schema only. The official SPDX validator (`pyspdxtools`) is the real gate in
  CI.

### Integration Pattern

Only the Formats subsystem references the package, with the same architecture rules as for CycloneDX.Core. The package
ships with the core library and is listed in the third-party notices of the Tool and MSBuild packages
(decision D25). The package is pinned in the project file.
