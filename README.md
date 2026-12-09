# ![TemplateDotNetTool: Starter template for .NET command-line tools][hero]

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

DEMA Consulting template project for DotNet Tools, demonstrating best practices for building command-line
tools with .NET.

The diagram below is a placeholder workflow diagram: replace its TODO boxes (in `docs/images/workflow.svg`,
then re-render `docs/images/workflow.png`) to show how users prepare inputs, run your tool, get its outputs,
and use them.

![Placeholder workflow diagram: replace the TODO boxes to show how users prepare inputs, run your tool, get
its outputs, and use them][workflow]

## Features

Template DotNet Tool provides:

- 🧭 **Standard Options**: Handles `--version`, `--help`, `--silent`, `--log`, and `--depth` out of the box
- 💡 **Built-in Help**: `templatetool help` serves help cards with runnable examples
- 🔍 **Help Search**: Finds topics with `help --search` and prints one example with `--example`
- 🤖 **AI Agent Friendly**: `help --json` returns any help answer as JSON
- ✅ **Self-Validation**: Built-in tests show that the installed tool works
- 📊 **TRX and JUnit Results**: Saves validation results for CI test reports with `--results`
- 📝 **Log Files**: Writes output to a log file, creating its folder when needed
- 🔇 **Silent Mode**: Suppresses console output for scripted runs
- 🚦 **CI-Ready Exit Codes**: Exits non-zero on unknown arguments or failed validation
- 🖥️ **Multi-Platform Support**: Runs on Windows, Linux, and macOS
- 🛡️ **Continuous Compliance**: CI generates evidence using [Continuous Compliance][link-continuous-compliance]

## Installation

Requires the .NET 10 SDK or later. Install the tool globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.TemplateDotNetTool
```

## Getting Started

```bash
# Display the banner, the version, or the usage
templatetool
templatetool --version
templatetool --help

# List the built-in help topics, then read one
templatetool help
templatetool help getting-started

# Run the self-validation tests and save the results for a CI test report
templatetool --validate --results results.trx

# Run quietly and keep the output in a log file
templatetool --silent --log output.log
```

The exit code is `0` on success and non-zero for an unknown argument or a failed validation, so the tool works as a CI
step.

## Learn More

The [User Guide][link-guide] covers everything else:

- [Command-line options][link-guide-options]
- [Built-in help][link-guide-help]
- [Self-validation and the validation report][link-guide-validation]
- [Silent mode][link-guide-silent] and [logging][link-guide-logging]
- [Error handling and exit codes][link-guide-errors]
- [Examples][link-guide-examples]

## Self-Validation

Run the built-in validation tests, and optionally save the results as TRX (`.trx`) or JUnit (`.xml`). The tests check
the `--version` and `--help` output, so a passing run is evidence that the installed tool works:

```bash
templatetool --validate
templatetool --validate --results results.trx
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
[hero]: https://raw.githubusercontent.com/demaconsulting/TemplateDotNetTool/main/docs/images/hero.png
[workflow]: https://raw.githubusercontent.com/demaconsulting/TemplateDotNetTool/main/docs/images/workflow.png

<!-- Badge References -->
[badge-forks]: https://img.shields.io/github/forks/demaconsulting/TemplateDotNetTool?style=plastic
[badge-stars]: https://img.shields.io/github/stars/demaconsulting/TemplateDotNetTool?style=plastic
[badge-contributors]: https://img.shields.io/github/contributors/demaconsulting/TemplateDotNetTool?style=plastic
[badge-license]: https://img.shields.io/github/license/demaconsulting/TemplateDotNetTool?style=plastic
[badge-build]: https://img.shields.io/github/actions/workflow/status/demaconsulting/TemplateDotNetTool/build_on_push.yaml?style=plastic
[badge-quality]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_TemplateDotNetTool&metric=alert_status
[badge-security]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_TemplateDotNetTool&metric=security_rating
[badge-nuget]: https://img.shields.io/nuget/v/DemaConsulting.TemplateDotNetTool?style=plastic

<!-- Link References -->
[link-forks]: https://github.com/demaconsulting/TemplateDotNetTool/network/members
[link-stars]: https://github.com/demaconsulting/TemplateDotNetTool/stargazers
[link-contributors]: https://github.com/demaconsulting/TemplateDotNetTool/graphs/contributors
[link-license]: https://github.com/demaconsulting/TemplateDotNetTool/blob/main/LICENSE
[link-build]: https://github.com/demaconsulting/TemplateDotNetTool/actions/workflows/build_on_push.yaml
[link-quality]: https://sonarcloud.io/dashboard?id=demaconsulting_TemplateDotNetTool
[link-security]: https://sonarcloud.io/dashboard?id=demaconsulting_TemplateDotNetTool
[link-nuget]: https://www.nuget.org/packages/DemaConsulting.TemplateDotNetTool
[link-contributing]: https://github.com/demaconsulting/TemplateDotNetTool/blob/main/CONTRIBUTING.md
[link-continuous-compliance]: https://github.com/demaconsulting/ContinuousCompliance
[link-guide]: https://github.com/demaconsulting/TemplateDotNetTool/blob/main/docs/user_guide/introduction.md
[link-guide-options]: https://github.com/demaconsulting/TemplateDotNetTool/blob/main/docs/user_guide/introduction.md#command-line-options
[link-guide-help]: https://github.com/demaconsulting/TemplateDotNetTool/blob/main/docs/user_guide/introduction.md#built-in-help
[link-guide-validation]: https://github.com/demaconsulting/TemplateDotNetTool/blob/main/docs/user_guide/introduction.md#self-validation
[link-guide-silent]: https://github.com/demaconsulting/TemplateDotNetTool/blob/main/docs/user_guide/introduction.md#silent-mode
[link-guide-logging]: https://github.com/demaconsulting/TemplateDotNetTool/blob/main/docs/user_guide/introduction.md#logging
[link-guide-errors]: https://github.com/demaconsulting/TemplateDotNetTool/blob/main/docs/user_guide/introduction.md#error-handling
[link-guide-examples]: https://github.com/demaconsulting/TemplateDotNetTool/blob/main/docs/user_guide/introduction.md#examples
