## Commands

![Commands Structure](CommandsView.svg)

### Overview

The `Commands` subsystem holds the SBOM commands of the tool: `generate`, `check`, `report`, `verify` and `extract`
(`decorate`, `merge` and `diff` are later). Each command parses its options from the `Context`, calls the public API
of SbomMarkCore, writes its results and reports the diagnostics that the API returns. A command contains no SBOM logic
of its own, so the MSBuild extension, the tool and other embedders get the same behavior from one engine. The
subsystem is designed here and implemented from PR 5 to PR 9 (see the roadmap).

The planned units are `GenerateCommand` (PR 5; `--embed`, `--embed-notices` and the report files in PR 6; folder and
project in PR 9), `ReportCommand` (PR 5), `CheckCommand` (PR 8), `VerifyCommand` (PR 9) and `ExtractCommand` (PR 9).
Until the commands are implemented, their
design is documented here and the units get their own design files in the implementing PRs.

### Interfaces

**Global options** (from the template): `-v|--version`, `-?|-h|--help`, `help [topic]`, `--silent`, `--log`,
`--validate`, `--results` (with the alias `--result`), `--depth`, and `@rsp` response files. Exit codes follow
decision D18: 0 pass, 1 error or failed gate, 2 unknown help topic.

**generate**: writes the SBOMs for a `.nupkg`, a folder or a restored project.

- *Synopsis*: `sbommark generate (--nupkg <file> | --folder <dir> | --project <csproj>)`, with the options
  `--assets <file>[;tfm=<tfm>][;rid=<rid>]` (repeatable), `--kind`, `--supplier`,
  `--author`, `--author-url`, `--author-email`, `--manufacturer-url`, `--decoration <file>` with `--var k=v`
  (repeatable), `--format cyclonedx|spdx|all`, `--output <dir>`, `--embed`, `--timestamp`, `--namespace-base`,
  `--random-identity`, `--build-dependencies include|exclude` (default `include`, decision D6),
  `--conclude-from-declared`, `--conformance <profiles>|none`, `--embed-notices`, `--report-file <md>` and
  `--notices-file <md>` (these write the dependency report and the notices from the generated SBOM; the report options
  of `report` below also apply, as `--report-*` options) and `--msbuild-diagnostics`.
- *Stages*: `--nupkg` with loose files in PR 5, `--embed`, `--embed-notices`, `--report-file` and `--notices-file` in
  PR 6, `--decoration` in PR 7, `--folder` and `--project` in PR 9.

**extract**: writes the embedded SBOMs of a final, possibly signed, package as standalone files.

- *Synopsis*: `sbommark extract <nupkg> --output <dir> [--format ...] [--checksums]`.
- *Behavior*: adds the SHA-512 of the package as the distribution hash, as a revision (decision D19).

**report**: writes Markdown for inclusion in documentation: the dependency report, or the third-party notices
(decision D25; PR 5).

- *Synopsis*: `sbommark report <sbom|nupkg> [--output <md>] [--depth n] [--title t]
  [--group none|license|supplier] [--third-party-only] [--dependencies direct|all] [--build-dependencies]`, and
  `sbommark report <sbom|nupkg> --notices [--output <md>] [--depth n] [--title t]`.
- *Defaults*: the report lists direct dependencies only (`--dependencies direct`) and no build-time or
  development-only components. `--dependencies all` adds the transitive components, and `--build-dependencies` lists
  the build-time and development-only components in a separate section. The notices ignore these options and always
  cover every redistributed component, without versions.

**verify**: compares the payload of a package with its embedded SBOM.

- *Synopsis*: `sbommark verify <nupkg> [--sbom <file>]`. Findings carry the codes SBM6001 to SBM6005.

**check**: evaluates profiles and policy.

- *Synopsis*: `sbommark check <sbom|nupkg> [--profile ntia-2021|cisa-2025|bsi-tr-03183-2]... [--policy <file>]
  [--report <md>] [--fail-on error|warning]`.
- *Behavior*: exits with 1 on findings at or above the `--fail-on` severity.

### Design

Each command follows the same sequence: read the options from the `Context`, build the options object of the public API
(data only: paths, streams, strings, bindings and timestamps), call the API, write the result files, then report each
returned diagnostic through the `Context`, in the MSBuild canonical format when `--msbuild-diagnostics` is given. A
diagnostic of severity error, or a failed gate, sets the exit code to 1.

Commands use no internal types of SbomMarkCore: the tool has no `InternalsVisibleTo` access, so every capability a
command needs is a public capability of the library. This is the guardrail that keeps the public API honest.
