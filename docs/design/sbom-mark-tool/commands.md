## Commands

![Commands Structure](CommandsView.svg)

### Overview

The `Commands` subsystem holds the SBOM commands of the tool: `generate`, `check`, `report`, `validate`, `verify` and
`extract` (`decorate`, `merge` and `diff` are later). Each command parses its options from the `Context`, calls the
public API of SbomMarkCore, writes its results and reports the diagnostics that the API returns. A command contains no
SBOM logic of its own, so the MSBuild extension, the tool and other embedders get the same behavior from one engine. The
subsystem is implemented from PR 5 to PR 9 (see the roadmap); all five commands exist: `generate` (for a `.nupkg`, with
embedding, for a folder, or for an MSI), `report`, `check`, `validate`, `verify` and `extract`.

The subsystem contains eight units, `GenerateCommand` (`generate`; the `--nupkg` input with loose files, PR 5, the
embedding and the report files, PR 6, and the `--folder` input, PR 9), `ReportCommand` (`report`, PR 5), `CheckCommand`
(`check`, PR 8; see *CheckCommand Design*), `ValidateCommand` (`validate`, issue #95; see *ValidateCommand Design*),
`VerifyCommand` (`verify`, PR 9; see *VerifyCommand Design*), `ExtractCommand` (`extract`, PR 9; see *ExtractCommand
Design*) and the two units behind `validate`, `SbomValidator` and `SchemaValidator` (issue #95, decision D81; see
*SbomValidator Design* and *SchemaValidator Design*), which have their own design files. `SchemaValidator` and the
official JSON schemas that the tool embeds are the only code and data of the tool that belong to the schema engine
NJsonSchema: the core library and the MSBuild extension neither contain nor depend on them. Generation from a restored
project (`--project`) is later: the MSBuild extension covers projects at pack time.

### Interfaces

**Global options** (from the template): `-v|--version`, `-?|-h|--help`, `help [topic]`, `--silent`, `--log`,
`--validate`, `--results` (with the alias `--result`), `--depth`, and `@rsp` response files, plus
`--msbuild-diagnostics`. Exit codes follow decision D18: 0 pass, 1 error or failed gate, 2 unknown help topic; the
`validate` command also returns 2 for a usage error (decision D81). The command is the first argument after any global
option; a command option is valid only for its command. Response files are expanded by `Context.Create`: one argument
per line, `#` comments, nested files, `@@` for a literal `@`.

**Diagnostics**: a diagnostic is printed as `{severity} {code}: {message}` (the location in parentheses after the
message), and with `--msbuild-diagnostics` as the MSBuild canonical line `SbomMark : {severity} {code}: {message}`,
where the severity is `error`, `warning` or `info`. MSBuild logs the first two with their codes and `info` as a
message. `generate` prints them to standard output, and `report` to standard error, so that its standard output
holds only the Markdown. A command prints no banner.

**generate**: writes the SBOMs for a `.nupkg` or a folder.

- *Synopsis*: `sbommark generate (--nupkg <file> | --folder <dir> --subject-name <name> --subject-version <version>)`,
  with the options `--assets <file>[;tfm=<tfm>][;rid=<rid>]` (repeatable) or `--assets <file>` with `--framework <tfm>`
  (repeatable) and `--runtime <rid>` (decision D78), `--kind`, `--supplier`, `--author`, `--author-url`,
  `--author-email`, `--manufacturer-url`, `--published-project <id>` (repeatable), `--detector <name>` (repeatable),
  `--package-folder <dir>` (repeatable), `--packages-config <file>` (repeatable), `--packages-dir <dir>`,
  `--trust-assets-package-folders`, `--assembly-name <name>` (repeatable), `--subject-license <spdx>`,
  `--subject-purl <purl>` and `--subject-url <url>` (the subject of a folder or an MSI, decision D74),
  `--decoration <file>` (repeatable) with `--variable k=v` and `--variable-file <json>` (repeatable),
  `--input-sbom <file>[;role=<role>][;scope=<scope>]` (repeatable),
  `--conclude-license "id=<id>[&version=<v or range>][&declared=<spdx>]&license=<spdx>&reason=<text>"` (repeatable,
  percent-encoded values, decisions D54 and D55),
  `--waive "rule=<SBMnnnn>&component=<component>&reason=<text>[&reviewed-by=<name>][&until=<yyyy-MM-dd>]"` (repeatable,
  percent-encoded values, decision D82; `check` takes it too), `--format cyclonedx|spdx|all`, `--output <dir>`,
  `--output-name <pattern>` (decision D79), `--embed`, `--timestamp`, `--deterministic-timestamp`, `--namespace-base`,
  `--random-identity`, `--build-dependencies include|exclude` (default `include`, decision D6),
  `--conclude-from-declared`, `--conformance <profiles>|none`, `--verbose`, `--conformance-report <file>` and
  `--conformance-fail-on none|warning|error` (decision D80: a summary line for each profile, the findings with
  `--verbose`, the JSON report, and the opt-in gate SBM7311), `--embed-notices`, `--report-file <md>` and
  `--notices-file <md>` (these write the dependency report and the notices from the generated SBOM; the report options
  of `report` below also apply, as `--report-*` options) and `--msbuild-diagnostics`.
- *Project licenses* (decision D68): `--project-license` (repeatable) states the license of a project of the same build
  that is published in the same release, as `name=<name>`, an optional `alias=<name>` and either `license=<spdx>` or
  `file=<path>`, joined by `&`, with percent-encoded values; since 0.1.6 also the decorations of that project,
  `decoration=<path>`, `variable-file=<path>` and `variable=<name>%3D<value>` (each repeatable), whose own conclusion of
  the project the generator carries.
- *Stages*: `--nupkg` with loose files in PR 5 (implemented), `--embed`, `--embed-notices`, `--report-file`,
  `--notices-file` and the options `--report-group`, `--report-dependencies`, `--report-third-party-only`,
  `--report-build-dependencies` and `--notices-depth` in PR 6 (implemented; the global `--depth` is the report depth,
  and `--expected-name` and `--expected-version` carry the legacy identity that is cross-checked, SBM5003),
  `--decoration` and `--variable` in PR 7 (implemented), `--folder` with `--subject-name` and `--subject-version` in PR
  9 (implemented; the options of a package, `--assets`, `--expected-name`, `--expected-version`, `--published-project`,
  `--embed` and `--embed-notices`, are rejected with a folder, and the two subject options with a package;
  `--packages-config` and `--packages-dir` apply to every input in PR 14b; `--input-sbom` and `--variable-file`, and a
  repeatable `--decoration`, in PR 14c), `--project` later. Until a stage is implemented its options are rejected as
  unsupported arguments.
- *Output*: `{output}/{package file name without .nupkg}.cdx.json` and `.spdx.json` (for a folder,
  `{subject name}.{subject version}.cdx.json` and `.spdx.json`); the default `--output` is the current folder, and with
  `--embed` there are no sidecar files unless `--output` is given (they are byte copies of the embedded SBOMs, written
  after the embedding succeeded). `--output-name <pattern>` (decision D79) replaces the file names with literal text and
  the fields `{subject}`, `{version}`, `{rid}` and `{format}`; the name must be a file name (not empty, not rooted, no
  `/` or `\`, not exactly `.` or `..`, no invalid character), and a literal name for two formats is an error. The
  conformance findings are summarized by one line for each profile on the standard output unless `--verbose` is given,
  the JSON report is written to `--conformance-report`, and a finding at or above `--conformance-fail-on` exits with 1
  and the code SBM7311; the default exit code is unchanged (an error finding still exits with 1). A finding that a
  waiver accepts (decision D82) is counted as `waived` in the summary line, printed as a `waived` line with `--verbose`,
  listed in the report under `waivedFindings`, and never counts toward the gate. See *GenerateCommand*.

**extract**: writes the embedded SBOMs of a final, possibly signed, package as standalone files.

- *Synopsis*: `sbommark extract <nupkg> --output <dir> [--format cyclonedx|spdx|all] [--namespace-base <uri>]`.
- *Behavior*: adds the SHA-512 of the package as the hash of the subject, as a revision (decision D19); the files are
  named like the package. The SPDX file gets a new namespace under the namespace base of the embedded document, or
  under the base of `--namespace-base`, which has the name and the rule of `generate --namespace-base` (decision D72;
  an invalid base is SBM3011). A requested format that the package does not embed is an error (SBM6001) and nothing is
  written. See *ExtractCommand*.

**report**: writes Markdown for inclusion in documentation: the dependency report, or the third-party notices
(decision D25; PR 5).

- *Synopsis*: `sbommark report <sbom|nupkg> [--output <md>] [--depth n] [--title t]
  [--group none|license|supplier] [--third-party-only] [--dependencies direct|all] [--build-dependencies] [--purl]`,
  and `sbommark report <sbom|nupkg> --notices [--output <md>] [--depth n] [--title t]`.
- *Defaults*: the report lists direct dependencies only (`--dependencies direct`), no build-time or development-only
  components, and the columns Name, Version, License and Supplier (decision D64). `--dependencies all` adds the
  transitive components, `--build-dependencies` lists the build-time and development-only components in a separate
  section, and `--purl` adds a Purl column. `--group license` or `--group supplier` writes one table per group and
  leaves the License or Supplier column out of the tables (decision D66). The notices ignore these options and always
  cover every redistributed component, without versions.

**validate**: validates SBOM files against the official JSON schemas (issue #95, decision D81).

- *Synopsis*: `sbommark validate <file>... [--profile <name>]...`. `validate` is the command; `--validate` is the global
  self-test of the tool.
- *Input*: one or more CycloneDX 1.4 to 1.7 or SPDX 2.2 or 2.3 JSON files (not packages). The format and version come
  from the content, and the schemas are embedded, so no network is used. Another version is invalid with SBM1004, which
  names the versions that are validated.
- *Output*: one line per file on standard output, `{file}: valid ({format} {version})` or `{file}: invalid (...)` with
  one indented line per finding (SBM8001 for each schema violation with its location, kind and line, at most 100 for a
  file, then the number of the others; SBM1002 to SBM1004 and SBM8002 for content that cannot be validated).
- *Profiles*: `--profile` repeats, and one value may hold several names separated by `;` or `,`. A valid document is
  also checked with `SbomDocument.Check`, and a finding of warning severity or higher makes it invalid, except the
  upstream data-quality warning SBM7308 (decision D69); a document that does not conform to its schema is not checked.
  An unknown name is a usage error.
- *Exit codes*: 0 when every file is valid, 1 when a file is invalid, 2 for a usage error (no file, an unknown option or
  profile name, a file that does not exist or cannot be read). See *ValidateCommand*.

**verify**: compares the payload of a package with its embedded SBOM.

- *Synopsis*: `sbommark verify <nupkg> [--sbom <file>]`. Findings carry the codes SBM6001 to SBM6005, which are errors
  and so give exit code 1; they are diagnostics and go to standard error. With `--sbom` the payload is compared with
  that SBOM file instead of the embedded SBOMs. When nothing differs the command prints that the package matches. See
  *VerifyCommand*.

**check**: evaluates profiles and policy (PR 8).

- *Synopsis*: `sbommark check <sbom|nupkg> [--profile ntia-2021|cisa-2025|bsi-tr-03183-2]... [--policy <file>]
  [--report <md>] [--fail-on error|warning] [--include-excluded] [--upstream-conformance warn|error|ignore]
  [--waive <spec>]... [--decoration <file>]... [--variable <k=v>]... [--variable-file <json>]...`.
- *Input*: an SBOM file, or a `.nupkg` whose embedded CycloneDX SBOM is checked (the CycloneDX SBOM is the one that
  BSI TR-03183-2 applies to).
- *Profiles*: `--profile` repeats, and one value may hold several names separated by `;` or `,`. Without `--profile`
  and without `--policy`, the profile `bsi-tr-03183-2` is checked; with only `--policy`, no profile is.
- *Behavior*: prints one line per finding to standard output (`severity CODE: message [clause]`), a summary line, and
  with `--report` a Markdown table of the findings. Exits with 1 on findings at or above the `--fail-on` severity,
  which is `warning` by default, so that any finding fails the run; `--fail-on error` fails only on errors (a denied
  license, for example). It also exits with 1, with the diagnostic, when the input cannot be loaded, a profile name is
  unknown (SBM7306) or the policy file is invalid (SBM7305).
- *Scope of delivery*: the component rules skip the components that do not ship (CycloneDX `scope: excluded`, SPDX
  `BUILD_TOOL_OF` and the development relationship types) and one `info SBM7307` line says how many; the summary and the
  exit code count warnings and errors only. `--include-excluded` evaluates every listed component (decision D54).
- *Upstream findings* (decision D69): a rule that fails for components that only the SBOM of a dependency package
  describes is one `warning SBM7308` line by default, which the exit code does not count (the summary names these
  warnings apart), `error SBM7309` with `--upstream-conformance error`, which fails the run, or one `info SBM7310` line
  with `ignore`. A gap in any other component keeps its rule code and fails as before. `generate` takes the same option.
- *Waivers* (decision D82): `check` applies only the waivers that its caller gives it: `--waive` (repeatable, the syntax
  of `generate`) and the `waivers` of `--decoration` files (repeatable, with `--variable` and `--variable-file`; the
  rest of a decoration file is validated and ignored, so the file that generated the SBOM can be passed unchanged). A
  finding that such a waiver accepts is not a finding: `check` prints one `waived` line for it, counts it in the summary
  (`..., 1 waived`), lists it in the Markdown report, and does not fail the run because of it. A supplied waiver that
  matches no finding is one `warning SBM7312` line and an expired one is one `warning SBM7313` line (the finding is
  reported again); both count and fail like any warning. The expiry is compared with the creation time recorded in the
  SBOM, never with the wall clock. A waiver that the SBOM records is the statement of whoever produced it, so `check`
  only shows it: one `recorded waiver, not applied` line, counted apart in the summary
  (`..., 2 recorded waiver(s) not applied.`) and in a table of the Markdown report. It changes no finding, is never
  stale or expired and does not affect the exit code. To get the result of the `generate` run that wrote the SBOM, give
  `check` the same decoration and `--waive` options.

### Design

Each command follows the same sequence: read the options from the `Context`, build the options object of the public API
(data only: paths, streams, strings, bindings and timestamps), call the API, write the result files, then report each
returned diagnostic through the `Context`, in the MSBuild canonical format when `--msbuild-diagnostics` is given. A
diagnostic of severity error, or a failed gate, sets the exit code to 1.

Commands use no internal types of SbomMarkCore: the tool has no `InternalsVisibleTo` access, so every capability a
command needs is a public capability of the library. This is the guardrail that keeps the public API honest.
