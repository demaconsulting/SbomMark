## SbomMarkTask

### Purpose

`SbomMarkTask` is the MSBuild task that generates the SBOMs of a project during `dotnet pack`. In the
scaffold it reports that SBOM generation is not implemented yet, which proves that the package loads the
task and the core library.

### Data Model

`SbomMarkTask` derives from `Microsoft.Build.Utilities.Task` and has one input:

- `ProjectName` (`string`, required): the name of the project whose SBOMs are generated.

### Key Methods

**Execute**: writes the message `SbomMark {version}: SBOM generation for '{project}' is not implemented
yet.` to the build log at high importance, where `{version}` is `SbomMarkLibrary.Version`, and returns
`true`.

### Error Handling

N/A - the placeholder task cannot fail. MSBuild reports a missing `ProjectName` before the task runs.

### Dependencies

- `SbomMarkLibrary` (SbomMarkCore), for the core library version.
- `Microsoft.Build.Utilities.Task`, for the task base class and its logging helper.

### Callers

- The `SbomMarkGenerateSbom` target in `DemaConsulting.SbomMark.MSBuild.targets`.
