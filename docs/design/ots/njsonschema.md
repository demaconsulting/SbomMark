## NJsonSchema

This document describes the integration and usage design for the `NJsonSchema` OTS software item (the NuGet package of
the same name, MIT license).

### Purpose

NJsonSchema is the JSON Schema engine of SbomMark. The `validate` command of the tool (`SbomValidator` and
`SchemaValidator`, units of the Commands subsystem of SbomMarkTool, issue #95) validates a CycloneDX or SPDX JSON
document against the official JSON schema of its format and version. The core library tests use the same engine as a
test-only reference to prove that every SBOM that SbomMark writes is valid against the official schemas. The engine is
chosen for what it lets SbomMark do offline and with bounded risk: it validates draft-07
schemas (all six official schemas are draft-07) from memory, it resolves the references between schema files through an
overridable resolver, it reports the location, kind and line of each violation, and it is MIT-licensed and not under a
fee agreement or EULA, which decision D29 requires of every dependency. An engine that is independent of the code that
writes the documents also keeps the schema tests from checking the writers with their own assumptions.

NJsonSchema is produced by another project (`RicoSuter/NJsonSchema`) with its own release lifecycle, and SbomMark does
not change it. It is consumed by the tool (SbomMarkTool) only and ships in the tool package, which bundles it with its
dependencies; neither the core library package (which depends on FileScope and SharpYaml only) nor the MSBuild package
carries it, as the owner required (decision D81). So it is a runtime OTS item of the tool. Before issue #95 it was a
test-only item; the promotion and the evaluation of the alternatives are recorded in decision D81.

### Selection

- **NJsonSchema 11.6.2** (MIT): **chosen.** It is already the repository's schema engine, with passing negative-control
  tests; it supports draft-07 in full; offline loading from memory is proved; it has no EULA or fee.
- **JsonSchema.Net (json-everything) 9.7.3**: rejected. It is under the Open Source Maintenance Fee EULA, a fee
  agreement that decision D29 forbids and that the license allow-list of `lint.ps1` rejects.
- **Corvus.Json.Validator 5.8.20** (Apache-2.0): rejected. It generates and compiles C# at run time, so Roslyn would
  reach every consumer, with a far larger dependency closure and start-up cost.
- **Python `jsonschema` 4.26.0** (MIT): already the build-time cross-check of `build.ps1 -Validators`, and it cannot
  ship in a .NET tool.

NJsonSchema is maintained actively (three 11.5.x and three 11.6.x releases in the months before the evaluation). Its
dependencies on `net10.0` and `net11.0` are `NJsonSchema.Annotations`, `Namotion.Reflection` and `Newtonsoft.Json`, all
MIT. The library is reflection-based and uses Newtonsoft.Json, so it is not compatible with ahead-of-time compilation
or trimming; SbomMark publishes neither (the tool is a framework-dependent .NET tool), so this is not a constraint.

### Features Used

- `JsonSchema.FromJsonAsync(text, path, resolverFactory)`: loads an embedded schema from memory with SbomMark's own
  resolver.
- `JsonReferenceResolver.ResolveFileReferenceAsync`: overridden to serve the relative references of the CycloneDX
  schemas from the embedded resources.
- `JsonReferenceResolver.ResolveUrlReferenceAsync`: overridden to refuse every URL reference.
- `JsonSchema.Validate(string)`: validates the text of a document and returns the violations.
- `ValidationError` (`Path`, `Kind`, `LineNumber`, `HasLineInfo`) and `ChildSchemaValidationError`: the location, kind
  and line of each violation; the wrapper of an array item is replaced by the violation it holds.
- Format checks: the string formats that the schemas declare (for example `date-time`) are checked.
- `JsonReaderException` (Newtonsoft.Json): text that is not JSON, or nested beyond 64 levels, becomes SBM8002.

### Integration Pattern

NJsonSchema is a plain-version package reference of the tool project (`11.6.2`: no range and no floating
version). All use goes through the `SchemaValidator` unit of the Commands subsystem (see *SchemaValidator Design*), the
only code of the tool that references the package and the libraries it brings; the architecture test
`CommandsSubsystem_NJsonSchema_ReferencedOnlyBySchemaValidator` checks it. No NJsonSchema type leaves the unit:
callers receive the tool's own violations, findings and results. The core library is free of the package and of
its dependencies, which the test `FormatsSubsystem_NJsonSchema_NotReferencedByTheCoreLibrary` proves for
NJsonSchema, NJsonSchema.Annotations, Newtonsoft.Json and Namotion.Reflection.

- **Packages.** The tool package is a .NET tool that bundles its dependencies: NJsonSchema.dll,
  NJsonSchema.Annotations.dll, Namotion.Reflection.dll and Newtonsoft.Json.dll are under `tools/net10.0/any` and
  `tools/net11.0/any`. The MSBuild package bundles the published tool under `tools/net10.0/` but leaves out these four
  assemblies and the `*.deps.json` of the tool, so its bundled tool cannot run `validate` (it fails with SBM9001 that
  names the missing assembly) and runs the other commands as before (see *SbomMarkMsbuild*).
- **Embedded schemas.** The official files are embedded, byte-identical, in the tool assembly under
  `src/DemaConsulting.SbomMark.Tool/Commands/Schemas/` (CycloneDX 1.4, 1.5, 1.6 and 1.7 with `jsf-0.82`, `spdx` and, for
  1.7, `cryptography-defs`; SPDX 2.2 and 2.3). The README of that folder records the source, commit or tag, SHA-256 and
  license of each file, and a test checks each SHA-256. The core test project links the same files as fixtures, so
  nothing is duplicated, and the SPDX and CycloneDX files are also the ones that the schema tests and
  `build.ps1 -Validators` use.
- **Offline loading.** A schema that is loaded from text has no folder, so NJsonSchema resolves its relative references
  against the current folder and calls `ResolveFileReferenceAsync`. The `SchemaValidator` resolver overrides that method
  to serve the file from the embedded resources by its file name, and the references come from the embedded schemas
  only, never from the document that is validated. A reference to a URL reaches `ResolveUrlReferenceAsync`, which
  throws, so nothing is ever fetched. A schema is parsed once per process on first use and shared, because a loaded
  schema is safe to validate with from several threads; the first load of a CycloneDX schema takes about half a second
  and the others about a tenth of a second.
- **Limits.** The document is read at most 16 MiB (decision D73) and first detected by the tool's own detection rules,
  which parse with System.Text.Json; NJsonSchema then parses the text with Newtonsoft.Json, whose nesting limit is 64
  levels, so a deeper document is refused with a `JsonReaderException`, which the unit reports as SBM8002, as it does an
  integer beyond 64 bits that the engine cannot convert (an `InvalidCastException`, found by the fuzz replay). The two
  parsers differ in corner cases (comments, repeated names, very large numbers), so a document that the schema accepts
  can still be refused by the readers; the validate command reports that for `--profile`.
- **Violations.** NJsonSchema wraps a violation inside an array item in an error of the item. The unit replaces such a
  wrapper by the violation it holds, so the location names the member that is wrong, and keeps a choice between schemas
  (`anyOf`, `oneOf`) as one violation at the place of the choice.

The package version is a plain version. The behavior that SbomMark relies on (the resolver hooks, the nesting limit, the
shape of the errors) can change between releases, so it is proved by the tests in
`test/OtsSoftwareTests/NJsonSchemaTests.cs`, not by a version check: an update that changes one of them fails there, and
Dependabot proposes updates in the `nuget-dependencies` group.

### Security Notes

- The document is untrusted input. The read is bounded (16 MiB), the parse is bounded (64 levels), and the fuzz target
  `schema` applies the validation to arbitrary bytes; an exception other than a coded finding is a defect.
- The validation reads no file and no URL: the resolver serves embedded text by name and refuses URLs. A test proves
  that a URL reference is refused and that the directory part of a file reference is ignored.
- Newtonsoft.Json is the version that NJsonSchema requires (13.0.3 or later); SbomMark does not reference it directly.
- A copy of the tool without the four assemblies (the bundled tool of the MSBuild package) does not load the engine:
  `validate` fails with SBM9001 naming the missing assembly, the other commands never touch it, and the self-test of
  that copy skips the test of the `validate` command (`SchemaValidator.IsEngineAvailable` is false, the result is
  recorded as not executed and the self-test still exits with 0).
