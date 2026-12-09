## SbomMarkTask

### Purpose

`SbomMarkTask` is the MSBuild task that generates and embeds the SBOMs of the packages that `dotnet pack` produces.
The designed task is a `ToolTask` that runs the bundled `sbommark` tool out of process. In the scaffold it reports that
SBOM generation is not implemented yet, which proves that the package loads the task and the core library; PR 6 (see
the roadmap) replaces that behavior with the design below, and revises the unit requirements with it.

### Data Model

The scaffold task derives from `Microsoft.Build.Utilities.Task` and has one input:

- `ProjectName` (`string`, required): the name of the project whose SBOMs are generated.

The designed task derives from `Microsoft.Build.Utilities.ToolTask` (`netstandard2.0`). Its inputs are the path of the
`.nupkg`, the path of the settings file, the path of the response file, and the path of the bundled tool assembly. All
other settings reach the tool through the response file, so the task has no property per SbomMark setting.

### Key Methods

**Execute** (scaffold): writes the message `SbomMark {version}: SBOM generation for '{project}' is not implemented
yet.` to the build log at high importance, where `{version}` is `SbomMarkLibrary.Version`, and returns
`true`.

**Execute** (designed): runs the tool for each non-symbol package. The tool path is `DOTNET_HOST_PATH`, otherwise
`dotnet` on `PATH`; a missing `dotnet` is SBM5004. The arguments go in a response file, and the tool prints
MSBuild canonical diagnostics (`--msbuild-diagnostics`), which `ToolTask` logs with their codes. A tool failure is
SBM5005.

**Cancel** (designed): kills the process tree of the tool. The tool's temporary-file cleanup guarantees that the
original package is intact (decision D19).

### Error Handling

The scaffold task cannot fail; MSBuild reports a missing `ProjectName` before the task runs. The designed task
reports a missing `dotnet` (SBM5004) and a failed tool run (SBM5005) as errors, and logs every diagnostic that the tool
prints with its own code and severity. Library exceptions never reach MSBuild because the tool process isolates them.

### Dependencies

- `SbomMarkLibrary` (SbomMarkCore), for the core library version in the scaffold.
- `Microsoft.Build.Utilities.Task`, for the task base class and its logging helper (the designed task uses
  `Microsoft.Build.Utilities.ToolTask`).
- The bundled `sbommark` tool (SbomMarkTool), in the designed task.

### Callers

- The `SbomMarkGenerate` target in `DemaConsulting.SbomMark.MSBuild.targets`.
