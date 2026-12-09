# SbomMarkMsbuild

![SbomMarkMsbuild Structure](SbomMarkMsbuildView.svg)

## Architecture

SbomMarkMsbuild is the MSBuild extension of SbomMark, delivered as the `DemaConsulting.SbomMark.MSBuild`
NuGet package. It is a single-unit system: `SbomMarkTask`, an MSBuild task that runs while a project is
packed and calls SbomMarkCore through its public API, in process.

The package is a development dependency with this layout:

| Path | Content |
| --------------------------------------------------------- | -------------------------------------------------- |
| `build/DemaConsulting.SbomMark.MSBuild.props` | Default values of the SbomMark properties |
| `build/DemaConsulting.SbomMark.MSBuild.targets` | The `UsingTask` and the pack hook |
| `buildTransitive/DemaConsulting.SbomMark.MSBuild.props` | Imports the props of `build/` |
| `buildTransitive/DemaConsulting.SbomMark.MSBuild.targets` | Imports the targets of `build/` |
| `tools/netstandard2.0/DemaConsulting.SbomMark.MSBuild.dll` | The task assembly |
| `tools/netstandard2.0/DemaConsulting.SbomMark.dll` | The core library the task loads |

The package has no `lib/` folder and no NuGet dependencies, so nothing from it is compiled against or
flows to the packages its consumers publish.

In the scaffold the task reports that SBOM generation is not implemented yet. The MSBuild implementation
replaces it with SBOM generation from the project assets file and the package payload.

## External Interfaces

**Package Reference**: A project turns SbomMark on by referencing the package.

- *Type*: NuGet package (MSBuild props and targets).
- *Role*: Provider.
- *Contract*: NuGet imports the props before and the targets after the project body. The target
  `SbomMarkGenerateSbom` runs before `GenerateNuspec`, so it runs during `dotnet pack`, and calls
  `SbomMarkTask` with the project name.
- *Constraints*: Needs MSBuild 17.8 or later (Visual Studio 2022 17.8, .NET 8 SDK).

**MSBuild Properties**: Settings a project can override.

- *Type*: MSBuild properties.
- *Role*: Consumer.
- *Contract*: `SbomMarkEnabled` (default `true`); `false` keeps the target from running.
- *Constraints*: Set before the targets are imported, in the project file or a `Directory.Build.props`.

**Build Log**: Messages the task writes.

- *Type*: MSBuild log.
- *Role*: Provider.
- *Contract*: A high-importance message naming the core library version and the project.
- *Constraints*: Human-readable text.

## Dependencies

- **SbomMarkCore**: used through its public API only, with no `InternalsVisibleTo`.
- **Microsoft.Build.Framework** and **Microsoft.Build.Utilities.Core**: compile-only references; the
  MSBuild host provides them at run time.

## Risk Control Measures

N/A - not a safety-classified software item.

## Data Flow

1. `dotnet pack` builds the project and reaches `GenerateNuspec`.
2. `SbomMarkGenerateSbom` runs first when `SbomMarkEnabled` is `true`, and calls `SbomMarkTask` with
   `$(MSBuildProjectName)`.
3. `SbomMarkTask` reads `SbomMarkLibrary.Version` and writes its message to the build log.
4. The pack continues and writes the package.

## Design Constraints

- Platform: the task targets `netstandard2.0`, which loads in both the .NET Framework MSBuild of Visual
  Studio and the .NET SDK MSBuild on Windows, Linux, and macOS.
- Packaging: the task assembly and its dependencies are packed into `tools/netstandard2.0/` from the
  output folder after the build; symbols are embedded in the assembly because a symbol package holds only
  `lib/` symbols.
