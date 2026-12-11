## ApiMark Verification

This document provides the verification evidence for the ApiMark OTS software item. Requirements for this OTS item are
defined in the ApiMark OTS Software Requirements document.

### Required Functionality

ApiMark shall generate Markdown API documentation from the core library assembly and its XML documentation file, and
the documentation shall be packed into the `api/` folder of the NuGet package.

### Verification Approach

ApiMark is verified through artifact content validation using FileAssert. After the NuGet packages are built, FileAssert
asserts that the `DemaConsulting.SbomMark` `.nupkg` zip archive contains `api/api.md` (which names the
`DemaConsulting.SbomMark` namespace and the entry types to start at), `api/DemaConsulting.SbomMark.md` (which links the
`SbomDocument` type page), `api/DemaConsulting.SbomMark/SbomGenerator.md` (which declares the `SbomGenerator` class),
and at least fifty documentation files under `api/**/*.md`. Passing this assertion proves ApiMark executed correctly and
produced meaningful output that was bundled into the package. The test is named in the OTS requirements and tracked by
ReqStream.

### Test Environment

The standard CI pipeline environment after the Release build produces the library assembly, XML documentation file, and
NuGet packages. No network access or external services are required.

### Acceptance Criteria

- The FileAssert NuGet package assertion passes without error.
- The `.nupkg` archive contains `api/api.md` (exactly one match) that mentions `DemaConsulting.SbomMark` and a
  "Where to start" paragraph.
- The `.nupkg` archive contains `api/DemaConsulting.SbomMark.md` (exactly one match) that links the `SbomDocument`
  type page `DemaConsulting.SbomMark/SbomDocument.md`.
- The `.nupkg` archive contains `api/DemaConsulting.SbomMark/SbomGenerator.md` (exactly one match) that declares
  `public static class SbomGenerator`.
- The `.nupkg` archive contains at least fifty files matching `api/**/*.md`.
- The requirement `SbomMark-OTS-ApiMark` is linked to the named test identifier in the ReqStream trace matrix.

### Test Scenarios

#### ApiMark_NuGetPackageContainsDocs

**Scenario**: The NuGet packages are built in Release configuration and FileAssert inspects the resulting
`DemaConsulting.SbomMark` `.nupkg` archive for the generated API documentation.

**Expected**: The archive contains exactly one `api/api.md` naming the `DemaConsulting.SbomMark` namespace, exactly one
`api/DemaConsulting.SbomMark.md` linking the `SbomDocument` type page, exactly one
`api/DemaConsulting.SbomMark/SbomGenerator.md` declaring the `SbomGenerator` class, and at least fifty `api/**/*.md`
files.

**Requirement coverage**: `SbomMark-OTS-ApiMark`.

### Requirements Coverage

- **`SbomMark-OTS-ApiMark`**: ApiMark_NuGetPackageContainsDocs
