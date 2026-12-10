## Commands

![Commands Structure](CommandsView.svg)

### Overview

The `Commands` subsystem holds the SBOM commands of the tool: `generate`, `check`, `report`, `verify` and `extract`
(`decorate`, `merge` and `diff` are later). Each command parses its options from the `Context`, calls the public API
of SbomMarkCore, writes its results and reports the diagnostics that the API returns. A command contains no SBOM logic
of its own, so the MSBuild extension, the tool and other embedders get the same behavior from one engine. The
subsystem is implemented from PR 5 to PR 9 (see the roadmap); `generate` (for a `.nupkg`, with embedding), `report`
and `check` exist.

The subsystem contains three units, `GenerateCommand` (`generate`; the `--nupkg` input with loose files, PR 5, and the
embedding and the report files, PR 6), `ReportCommand` (`report`, PR 5) and `CheckCommand` (`check`, PR 8; see
*CheckCommand Design*), which have their own design files. Planned are `VerifyCommand` (PR 9) and `ExtractCommand`
(PR 9), and the later stages of `generate` (folder and project in PR 9). Until they are implemented, their design is
documented here and the units get their own design files in the implementing PRs.

### Interfaces

**Global options** (from the template): `-v|--version`, `-?|-h|--help`, `help [topic]`, `--silent`, `--log`,
`--validate`, `--results` (with the alias `--result`), `--depth`, and `@rsp` response files, plus
`--msbuild-diagnostics`. Exit codes follow decision D18: 0 pass, 1 error or failed gate, 2 unknown help topic.
The command is the first argument after any global option; a command option is valid only for its command.
Response files are expanded by `Context.Create`: one argument per line, `#` comments, nested files, `@@` for a
literal `@`.

**Diagnostics**: a diagnostic is printed as `{severity} {code}: {message}` (the location in parentheses after the
message), and with `--msbuild-diagnostics` as the MSBuild canonical line `SbomMark : {severity} {code}: {message}`,
where the severity is `error`, `warning` or `info`. MSBuild logs the first two with their codes and `info` as a
message. `generate` prints them to standard output, and `report` to standard error, so that its standard output
holds only the Markdown. A command prints no banner.

**generate**: writes the SBOMs for a `.nupkg`, a folder or a restored project.

- *Synopsis*: `sbommark generate (--nupkg <file> | --folder <dir> | --project <csproj>)`, with the options
  `--assets <file>[;tfm=<tfm>][;rid=<rid>]` (repeatable), `--kind`, `--supplier`,
  `--author`, `--author-url`, `--author-email`, `--manufacturer-url`, `--published-project <id>` (repeatable),
  `--decoration <file>` with `--variable k=v`
  (repeatable), `--format cyclonedx|spdx|all`, `--output <dir>`, `--embed`, `--timestamp`,
  `--deterministic-timestamp`, `--namespace-base`,
  `--random-identity`, `--build-dependencies include|exclude` (default `include`, decision D6),
  `--conclude-from-declared`, `--conformance <profiles>|none`, `--embed-notices`, `--report-file <md>` and
  `--notices-file <md>` (these write the dependency report and the notices from the generated SBOM; the report options
  of `report` below also apply, as `--report-*` options) and `--msbuild-diagnostics`.
- *Stages*: `--nupkg` with loose files in PR 5 (implemented), `--embed`, `--embed-notices`, `--report-file`,
  `--notices-file` and the options `--report-group`, `--report-dependencies`, `--report-third-party-only`,
  `--report-build-dependencies` and `--notices-depth` in PR 6 (implemented; the global `--depth` is the report depth,
  and `--expected-name` and `--expected-version` carry the legacy identity that is cross-checked, SBM5003),
  `--decoration` and `--variable` in PR 7 (implemented), `--folder` and `--project` in PR 9. Until a stage is
  implemented its options are rejected as unsupported arguments.
- *Output*: `{output}/{package file name without .nupkg}.cdx.json` and `.spdx.json`; the default `--output` is the
  current folder, and with `--embed` there are no sidecar files unless `--output` is given (they are byte copies of the
  embedded SBOMs, written after the embedding succeeded). See *GenerateCommand*.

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

**check**: evaluates profiles and policy (PR 8).

- *Synopsis*: `sbommark check <sbom|nupkg> [--profile ntia-2021|cisa-2025|bsi-tr-03183-2]... [--policy <file>]
  [--report <md>] [--fail-on error|warning]`.
- *Input*: an SBOM file, or a `.nupkg` whose embedded CycloneDX SBOM is checked (the CycloneDX SBOM is the one that
  BSI TR-03183-2 applies to).
- *Profiles*: `--profile` repeats, and one value may hold several names separated by `;` or `,`. Without `--profile`
  and without `--policy`, the profile `bsi-tr-03183-2` is checked; with only `--policy`, no profile is.
- *Behavior*: prints one line per finding to standard output (`severity CODE: message [clause]`), a summary line, and
  with `--report` a Markdown table of the findings. Exits with 1 on findings at or above the `--fail-on` severity,
  which is `warning` by default, so that any finding fails the run; `--fail-on error` fails only on errors (a denied
  license, for example). It also exits with 1, with the diagnostic, when the input cannot be loaded, a profile name is
  unknown (SBM7306) or the policy file is invalid (SBM7305).

### Design

Each command follows the same sequence: read the options from the `Context`, build the options object of the public API
(data only: paths, streams, strings, bindings and timestamps), call the API, write the result files, then report each
returned diagnostic through the `Context`, in the MSBuild canonical format when `--msbuild-diagnostics` is given. A
diagnostic of severity error, or a failed gate, sets the exit code to 1.

Commands use no internal types of SbomMarkCore: the tool has no `InternalsVisibleTo` access, so every capability a
command needs is a public capability of the library. This is the guardrail that keeps the public API honest.
