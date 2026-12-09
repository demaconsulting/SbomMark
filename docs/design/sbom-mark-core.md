# SbomMarkCore

![SbomMarkCore Structure](SbomMarkCoreView.svg)

## Architecture

SbomMarkCore is the core library of SbomMark, delivered as the `DemaConsulting.SbomMark` NuGet package.
It is the one engine that SbomMarkMsbuild and SbomMarkTool share, and that other tools can embed. The
library exposes capabilities, not structure: callers see a minimal public API, and the SBOM model and the
CycloneDX and SPDX format adapters stay internal.

In the scaffold the system holds one unit, `SbomMarkLibrary`, a placeholder public type that reports the
version of the library. The SBOM API (`SbomDocument`, `ComponentInfo`, `SbomGenerator`, and
`SbomGenerationOptions`) replaces it in the core library implementation.

## External Interfaces

**Public API**: The types and members the library exposes to its callers.

- *Type*: .NET library API.
- *Role*: Provider.
- *Contract*: `SbomMarkLibrary.Version` returns the informational version of the library. Every public
  member is declared in `PublicAPI.Shipped.txt` (released) or `PublicAPI.Unshipped.txt` (not yet released).
- *Constraints*: The API is a preview until version 1.0. SbomMarkMsbuild and SbomMarkTool use only the
  public API; the library grants `InternalsVisibleTo` to its own unit tests only.

## Dependencies

N/A - the scaffold uses only the .NET base class library. The CycloneDX libraries are added with the
SBOM model.

## Risk Control Measures

N/A - not a safety-classified software item.

## Data Flow

1. A caller reads `SbomMarkLibrary.Version`.
2. The library returns the version that it read once from its assembly attributes.

## Design Constraints

- Platform: multi-targets `netstandard2.0`, `net8.0`, `net9.0`, `net10.0`, and `net11.0`, so that the
  MSBuild task can load it in both the .NET Framework MSBuild of Visual Studio and the .NET SDK MSBuild.
- Public API tracking: `Microsoft.CodeAnalysis.PublicApiAnalyzers` fails the build when a public member
  is missing from the `PublicAPI` files, so every addition to the public API is explicit and reviewed.
- Threading: the library holds no mutable shared state.
