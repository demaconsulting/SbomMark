# ![SbomMark: SBOM generation for .NET builds][hero]

[![GitHub forks][badge-forks]][link-forks]
[![GitHub stars][badge-stars]][link-stars]
[![GitHub contributors][badge-contributors]][link-contributors]
[![License][badge-license]][link-license]
[![Build][badge-build]][link-build]
[![Quality Gate][badge-quality]][link-quality]
[![Security][badge-security]][link-security]
[![NuGet][badge-nuget]][link-nuget]

<!-- IMPORTANT: All links in this file must be absolute URLs.
     This file is distributed in packages and relative links will not resolve. -->

<!-- Keep the H1 caption equal to the AGENTS.md project-tagline and re-render the hero banner with
     docs/images/render-hero.ps1 when docs/images/hero.svg changes. Keep the Features bullets to 8-15 one-line
     user-visible capabilities (short enough not to wrap on GitHub), keep this README short, and put
     reference material (options, formats, sample reports) in the user guide, linked from Learn More. -->

SbomMark generates CycloneDX and SPDX software bills of materials (SBOMs) during .NET builds and embeds them in NuGet
packages and installers. A core library, an MSBuild extension and a command-line tool share one engine.

SbomMark 0.1.0 is the first stable release. SBOM generation for packages, folders and Windows Installer (MSI) packages,
embedding in a package, verification and extraction, conformance checks, decoration, the dependency report and the
third-party notices work in the library, the tool and the MSBuild extension. The `decorate`, `merge` and `diff`
commands, writing CycloneDX 1.7, SPDX 3.0.1 output, signing of SBOMs and generation from a project file with
`sbommark` are planned for later releases, not current behavior; the [roadmap][link-roadmap] separates what 0.1.0
delivers from what is planned.

The diagram below follows a package from `dotnet pack` to verification: SbomMark reads the package identity, the
dependencies and the payload, generates the SBOMs, embeds them in the package, and later verifies the package against
them and extracts sidecar SBOMs.

![Workflow of SbomMark in four steps: build the package, generate the CycloneDX and SPDX SBOMs, embed them with the
dependency report and notices, and verify the package and extract sidecar SBOMs][workflow]

## Features

SbomMark provides:

- 📦 **Three Packages, One Engine**: Core library, MSBuild extension and the `sbommark` tool
- 🧾 **CycloneDX and SPDX**: Writes CycloneDX 1.6 and SPDX 2.3 natively, reads older versions too
- 🔁 **Deterministic Output**: The same content gives byte-identical SBOMs on every OS
- 🏗️ **SBOMs at Pack Time**: `dotnet pack` generates the SBOMs and embeds them in the package
- 🔎 **Verify and Extract**: Check a package against its SBOMs and write sidecar SBOMs
- 📁 **Folders and Installers**: Describes publish folders and Windows Installer (MSI) packages, with the license,
  package URL and home page of the product as options
- ✍️ **Decoration**: Adds suppliers, licenses, license text and copyright from shipped files, and bundled binaries from
  a YAML file
- 📋 **Conformance and Reviewed Licenses**: Checks shipped components against NTIA, CISA and BSI; records reviewed
  licenses; reports the gaps that only the SBOM of a dependency package causes as their own warnings
  (`SbomMarkUpstreamConformance`) and labels the components that only that SBOM lists
- 🧮 **Conformance Summary and JSON Report**: `generate` prints one summary line per profile, writes a JSON report and
  fails the run only on request
- 🧾 **Conformance Waivers**: Accepts a finding that cannot be avoided for one component, with a reason, a reviewer and
  an expiry date (`waivers:`, `--waive`, `SbomMarkWaive`); the waiver is recorded in the SBOM, counted apart and
  reported when it is stale or expired; `check` applies only the waivers that you give it, and shows the ones that an
  SBOM records as not applied
- 🔬 **Schema Validation**: `sbommark validate` checks CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3 files against the
  official schemas, offline, with its own exit code for usage errors; the schema engine ships in the tool package only,
  and the core library depends on FileScope and SharpYaml alone
- 📊 **Report and Notices**: Writes the dependency report and third-party notices
- 💡 **Built-in Help**: Help cards with examples, search and JSON output for AI agents
- 📖 **API Reference Included**: The core library package ships a Markdown API reference
- ✅ **Self-Validation**: Built-in tests with TRX and JUnit results and CI-ready exit codes
- 📝 **Logs and Silent Mode**: Writes a log file and runs quietly for scripts
- 🧪 **Fuzz Tested**: Damaged or hostile SBOMs, packages and restore files give coded diagnostics, never crashes
- 🖥️ **Multi-Platform Support**: Runs on Windows, Linux, and macOS
- 🛡️ **Continuous Compliance**: CI generates evidence using [Continuous Compliance][link-continuous-compliance]

## Installation

.NET 10 is needed on the build system to run the tool, but SbomMark builds SBOMs for essentially anything: .NET
Framework applications, native programs, firmware, installers and more. The command-line tool requires the .NET 10 SDK
or later. Install it globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.SbomMark.Tool
```

The MSBuild extension is a development dependency: reference it from the project whose package needs SBOMs. It runs the
bundled tool, so the build system needs .NET 10 or later, while the project can target anything, including .NET
Framework.

```bash
dotnet add package DemaConsulting.SbomMark.MSBuild
```

The core library targets `net10.0` and `net11.0`:

```bash
dotnet add package DemaConsulting.SbomMark
```

## Prerequisites

| Where | What you need |
| ----- | ------------- |
| Build machine | The **.NET 10 SDK** or later; Windows, Linux or macOS |
| MSBuild extension | MSBuild 17.8 or later, and the .NET 10 runtime for the bundled tool |
| Core library | A process on .NET 10 or .NET 11 |
| The software you describe | Anything: .NET Framework, native programs, firmware, installers |
| Windows Installer (MSI) payload hashes | Windows (other systems use the payload folder as fallback evidence) |

## Quick Start

Add SBOMs to a package and release them in five steps; the [user guide][link-guide-quickstart] explains each one:

```bash
# 1. Reference the MSBuild extension from the project that you pack
dotnet add package DemaConsulting.SbomMark.MSBuild

# 2. Pack: the CycloneDX and SPDX SBOMs are generated and embedded under _manifest/
dotnet pack -c Release -o artifacts

# 3. Verify the embedded SBOMs against the package files, and check them for conformance
sbommark verify artifacts/My.Lib.1.0.0.nupkg
sbommark check artifacts/My.Lib.1.0.0.nupkg --fail-on error

# 4. Sign the package last: SbomMark refuses to change a signed package
dotnet nuget sign artifacts/My.Lib.1.0.0.nupkg --certificate-path cert.pfx

# 5. Extract the sidecar SBOMs, which carry the SHA-512 of the signed package, for the release
sbommark extract artifacts/My.Lib.1.0.0.nupkg --output release
```

## Getting Started

```bash
# Display the banner, the version, or the usage
sbommark
sbommark --version
sbommark --help

# List the built-in help topics, then read one
sbommark help
sbommark help getting-started

# Run the self-validation tests and save the results for a CI test report
sbommark --validate --results results.trx

# Run quietly and keep the output in a log file
sbommark --silent --log output.log
```

The exit code is `0` on success and non-zero for an unknown argument or a failed validation, so the tool works as a CI
step.

The core library writes CycloneDX 1.6 and SPDX 2.3 natively from one model, never by conversion, and loads CycloneDX
1.4 to 1.7 and SPDX 2.2 and 2.3 SBOMs from other tools, detecting the format by content (1.7 data that 1.6 cannot hold
is reported when the document is saved). Load an SBOM in either format and save it in the other:

```csharp
using DemaConsulting.SbomMark;

var document = SbomDocument.Load("manifest.spdx.json");
foreach (var diagnostic in document.Save("manifest.cdx.json", SbomFormat.CycloneDx))
{
    Console.WriteLine(diagnostic);
}
```

## API Reference

The `DemaConsulting.SbomMark` NuGet package includes a Markdown API reference, generated by [ApiMark][link-apimark]
from the XML documentation comments. It is in the `api/` folder at the root of the package: start at `api/api.md` (the
index, with the install line, a short example and the entry types), open the namespace page for an overview of how the
types fit together, then follow the links to the type and member pages you need. After a restore, the files are in the
NuGet global-packages folder, for example `~/.nuget/packages/demaconsulting.sbommark/<version>/api/api.md` (run
`dotnet nuget locals global-packages --list` to find the folder), so an IDE or a coding agent can read them without
network access. For example, the `SbomDocument` page lists how to load, check, decorate, save and report on an SBOM.

## Learn More

The [User Guide][link-guide] covers everything else:

- [Command-line options][link-guide-options]
- [Diagnostics reference][link-guide-diagnostics]: every `SBM` code with its meaning and remedy
- [The core library: formats, diagnostics and document identity][link-guide-core]
- [Built-in help][link-guide-help]
- [Self-validation and the validation report][link-guide-validation]
- [Silent mode][link-guide-silent] and [logging][link-guide-logging]
- [Error handling and exit codes][link-guide-errors]
- [Examples][link-guide-examples]

## Self-Validation

Run the built-in validation tests, and optionally save the results as TRX (`.trx`) or JUnit (`.xml`). Eighteen tests
check `--version` and `--help` and the package workflow, including the failure paths (generate, verify, extract, check,
validate and report on a fixture package), so a passing run is evidence that the installed tool works for that workflow:

```bash
sbommark --validate
sbommark --validate --results results.trx
```

## Documentation

Generated documentation includes:

- **Build Notes**: Release information and changes
- **User Guide**: Comprehensive usage documentation
- **Code Quality Report**: CodeQL and SonarCloud analysis results
- **Requirements**: Functional and non-functional requirements
- **Requirements Justifications**: Detailed requirement rationale
- **Trace Matrix**: Requirements to test traceability

## Contributing

See [CONTRIBUTING.md][link-contributing] for guidelines on reporting bugs, suggesting features, and submitting pull
requests. The fuzz testing of the readers of untrusted input, and how to run it and triage a finding, is described in
[fuzz/README.md][link-fuzzing].

## License

Copyright (c) DEMA Consulting. Licensed under the MIT License. See [LICENSE][link-license] for details.

By contributing to this project, you agree that your contributions will be licensed under the MIT License.

<!-- Image References -->
[hero]: https://raw.githubusercontent.com/demaconsulting/SbomMark/main/docs/images/hero.png
[workflow]: https://raw.githubusercontent.com/demaconsulting/SbomMark/main/docs/images/workflow.png

<!-- Badge References -->
[badge-forks]: https://img.shields.io/github/forks/demaconsulting/SbomMark?style=plastic
[badge-stars]: https://img.shields.io/github/stars/demaconsulting/SbomMark?style=plastic
[badge-contributors]: https://img.shields.io/github/contributors/demaconsulting/SbomMark?style=plastic
[badge-license]: https://img.shields.io/github/license/demaconsulting/SbomMark?style=plastic
[badge-build]: https://img.shields.io/github/actions/workflow/status/demaconsulting/SbomMark/build_on_push.yaml?style=plastic
[badge-quality]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_SbomMark&metric=alert_status
[badge-security]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_SbomMark&metric=security_rating
[badge-nuget]: https://img.shields.io/nuget/v/DemaConsulting.SbomMark.Tool?style=plastic

<!-- Link References -->
[link-forks]: https://github.com/demaconsulting/SbomMark/network/members
[link-stars]: https://github.com/demaconsulting/SbomMark/stargazers
[link-contributors]: https://github.com/demaconsulting/SbomMark/graphs/contributors
[link-license]: https://github.com/demaconsulting/SbomMark/blob/main/LICENSE
[link-build]: https://github.com/demaconsulting/SbomMark/actions/workflows/build_on_push.yaml
[link-quality]: https://sonarcloud.io/dashboard?id=demaconsulting_SbomMark
[link-security]: https://sonarcloud.io/dashboard?id=demaconsulting_SbomMark
[link-nuget]: https://www.nuget.org/packages/DemaConsulting.SbomMark.Tool
[link-contributing]: https://github.com/demaconsulting/SbomMark/blob/main/CONTRIBUTING.md
[link-fuzzing]: https://github.com/demaconsulting/SbomMark/blob/main/fuzz/README.md
[link-continuous-compliance]: https://github.com/demaconsulting/ContinuousCompliance
[link-apimark]: https://github.com/demaconsulting/ApiMark
[link-guide]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md
[link-guide-options]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#command-line-options
[link-guide-quickstart]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#quick-start
[link-guide-diagnostics]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#diagnostics-reference
[link-roadmap]: https://github.com/demaconsulting/SbomMark/blob/main/ROADMAP.md
[link-guide-help]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#built-in-help
[link-guide-validation]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#self-validation
[link-guide-silent]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#silent-mode
[link-guide-logging]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#logging
[link-guide-errors]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#error-handling
[link-guide-examples]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#examples
[link-guide-core]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#core-library
