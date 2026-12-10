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

<!-- Downstream customization: make the H1 caption match the AGENTS.md project-tagline, customize
     docs/images/hero.svg (see its TEMPLATE-DIRECTIVE comments), and run docs/images/render-hero.ps1.
     Keep the Features bullets to 8-15 one-line user-visible capabilities, keep this README short, and put
     reference material (options, formats, sample reports) in the user guide, linked from Learn More. -->

SbomMark generates CycloneDX and SPDX software bills of materials (SBOMs) during .NET builds and embeds them in NuGet
packages and installers. A core library, an MSBuild extension and a command-line tool share one engine.

> **Early development.** SBOM generation for packages, folders and Windows Installer (MSI) packages, embedding in a
> package, verification and extraction, conformance checks, decoration, the dependency report and the third-party
> notices work in the library, the tool and the MSBuild extension. The `decorate`, `merge` and `diff` commands, writing
> CycloneDX 1.7, SPDX 3.0.1 output, signing of SBOMs and generation from a project file with `sbommark` are planned, not
> current behavior; see the roadmap.

The diagram below is a placeholder workflow diagram: replace its TODO boxes (in `docs/images/workflow.svg`,
then re-render `docs/images/workflow.png`) to show how users prepare inputs, run your tool, get its outputs,
and use them.

![Placeholder workflow diagram: replace the TODO boxes to show how users prepare inputs, run your tool, get
its outputs, and use them][workflow]

## Features

SbomMark provides:

- 📦 **Three Packages, One Engine**: `DemaConsulting.SbomMark` (core library), `DemaConsulting.SbomMark.MSBuild`
  (MSBuild extension), and `DemaConsulting.SbomMark.Tool` (the `sbommark` command)
- 🧾 **CycloneDX and SPDX**: Writes CycloneDX 1.6 and SPDX 2.3 JSON natively from one model, never by conversion
- 📥 **Reads Other Tools' SBOMs**: Loads CycloneDX 1.4 to 1.6 and SPDX 2.2 and 2.3, detecting the format by content
- 🔁 **Deterministic Output**: The same content gives byte-identical SBOMs on every operating system
- 🏗️ **SBOMs at Pack Time**: Reference the MSBuild package and `dotnet pack` generates the SBOMs and embeds them in the
  package, with the dependency report and the third-party notices on request
- 🔎 **Verify and Extract**: `sbommark verify` checks that the embedded SBOMs still describe a package, and
  `sbommark extract` writes sidecar SBOMs that carry the hash of the final package
- 📁 **Folders**: `sbommark generate --folder` describes a publish folder from its `deps.json` files
- 🧭 **Standard Options**: Handles `--version`, `--help`, `--silent`, `--log`, and `--depth` out of the box
- 💡 **Built-in Help**: `sbommark help` serves help cards with runnable examples
- 🔍 **Help Search**: Finds topics with `help --search` and prints one example with `--example`
- 🤖 **AI Agent Friendly**: `help --json` returns any help answer as JSON
- 📖 **API Reference Included**: The core library package ships a Markdown API reference in its `api/` folder
- ✅ **Self-Validation**: Built-in tests show that the installed tool works
- 📊 **TRX and JUnit Results**: Saves validation results for CI test reports with `--results`
- 📝 **Log Files**: Writes output to a log file, creating its folder when needed
- 🔇 **Silent Mode**: Suppresses console output for scripted runs
- 🚦 **CI-Ready Exit Codes**: Exits non-zero on unknown arguments or failed validation
- 🖥️ **Multi-Platform Support**: Runs on Windows, Linux, and macOS
- 🛡️ **Continuous Compliance**: CI generates evidence using [Continuous Compliance][link-continuous-compliance]

## Installation

The command-line tool requires the .NET 10 SDK or later. Install it globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.SbomMark.Tool
```

The MSBuild extension is a development dependency: reference it from the project whose package needs SBOMs.

```bash
dotnet add package DemaConsulting.SbomMark.MSBuild
```

The core library targets `netstandard2.0`, `net10.0` and `net11.0`, so it also runs on .NET Framework:

```bash
dotnet add package DemaConsulting.SbomMark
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

With the core library, load an SBOM in either format and save it in the other:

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
- [The core library: formats, diagnostics and document identity][link-guide-core]
- [Built-in help][link-guide-help]
- [Self-validation and the validation report][link-guide-validation]
- [Silent mode][link-guide-silent] and [logging][link-guide-logging]
- [Error handling and exit codes][link-guide-errors]
- [Examples][link-guide-examples]

## Self-Validation

Run the built-in validation tests, and optionally save the results as TRX (`.trx`) or JUnit (`.xml`). The tests check
the `--version` and `--help` output, so a passing run is evidence that the installed tool works:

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
requests.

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
[link-continuous-compliance]: https://github.com/demaconsulting/ContinuousCompliance
[link-apimark]: https://github.com/demaconsulting/ApiMark
[link-guide]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md
[link-guide-options]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#command-line-options
[link-guide-help]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#built-in-help
[link-guide-validation]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#self-validation
[link-guide-silent]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#silent-mode
[link-guide-logging]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#logging
[link-guide-errors]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#error-handling
[link-guide-examples]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#examples
[link-guide-core]: https://github.com/demaconsulting/SbomMark/blob/main/docs/user_guide/introduction.md#core-library
