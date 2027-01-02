## Decoration

![Decoration Structure](DecorationView.svg)

### Overview

The `Decoration` subsystem applies a decoration file to an SBOM model. A decoration states what cannot be derived from
the build inputs: bundled third-party tools such as a Pandoc binary, corrected suppliers and manufacturers, conclusions
about licenses, extra relationships, and waivers of conformance findings that cannot be avoided. It works on a generated
model (see *Generation Design*) and on a loaded foreign model alike, so the same file can correct either.

The subsystem holds three units, `DecorationFileReader`, `DecorationEngine` and `YamlLoader`, which have their own
design documents (*DecorationFileReader Design*, *DecorationEngine Design* and *YamlLoader Design*). The file format is
decision D3: YAML 1.2 (JSON accepted) with a strict v1 profile, identified by `schema: sbommark-decoration/1`. YAML is
parsed in one place: `YamlLoader` is the only code of the library that references SharpYaml, within fixed bounds (at
most 64 levels of nesting, no alias expanded in a decoration, at most 100,000 alias-expanded nodes in a license policy;
decision D71), and the *Conformance* subsystem reads the license policy file through it.

**Implementation state (PR 14c)**: several decorations in one run, the variable file and the decoration key `linkage`
(`static`, `dynamic`, `embedded-source` and `none` on components and overrides, with the basis `declared`; `none`
removes an inferred linkage) are implemented (decisions D36, D37 and D43).

**Implementation state (PR 7)**: the reader, the engine, `SbomDecoration`, `SbomDocument.Apply`,
`SbomGenerationOptions.Decoration` and `sbommark generate --decoration` are implemented. The MSBuild decoration
properties are added with the MSBuild integration (PR 6). Overrides and relationships reach the components that the
document contains, including build-only ones; when generation leaves build-only packages out, a purl override (or a
name override with a `scope`, or a `purl:` relationship end) keeps the package it names in the SBOM, so that the
decoration can reclassify it.

### Interfaces

**SbomDecoration.Load and SbomDecoration.Parse**: Read and validate a decoration.

- *Type*: In-process .NET static methods of the public API (PR 7).
- *Role*: Provider.
- *Contract*: `Load(path)` and `Load(path, variables)` read a file; `Parse(content, sourceName, variables)` reads
  text. The `variables` dictionary supplies values for `${name}` references, and takes precedence over the defaults in
  the file's own `variables` section. The result is an `SbomDecoration` with a `SchemaVersion` property. A relative
  `hashes.sha512-file` path is relative to the folder of the file for `Load` and to the current folder for `Parse`;
  neither opens the file [D76].
- *Constraints*: Reports SBM4001 to SBM4006 and SBM4009 with the file, line and column, all findings of one file in one
  `SbomException`. The schema version must be 1 (SBM4002).

**SbomDecoration.LoadVariables**: Reads the values of the variables from a JSON file (decisions D37 and D43).

- *Type*: In-process .NET static method of the public API (PR 14c).
- *Role*: Provider.
- *Contract*: Reads a flat JSON object of names to strings, or a VersionMark capture (`{"JobId": "...", "Versions":
  {...}}`, whose `Versions` members are the variables), and returns the variables by name for
  `Load(path, variables)`. Names have letters, digits, `.`, `_` and `-`; every value is a string.
- *Constraints*: A file that is missing, larger than 1 MiB, not valid JSON or not of one of the two shapes, a name that
  is not valid, a value that is not a string and a repeated name are SBM4010. The unit is `VariableFileReader`, a helper
  of `DecorationFileReader` (see *DecorationFileReader Design*).

**SbomDocument.Apply**: Applies a decoration to a document.

- *Type*: In-process .NET instance method of the public API (PR 7).
- *Role*: Provider.
- *Contract*: Accepts an `SbomDecoration`, changes the document's model as described in *Semantics*, refreshes the
  read-only view, and returns the warnings (SBM4007, SBM4008). Applying a decoration is a revision of a loaded
  document (see *Model Design*). A document has no package, so a component that uses `license-text-file` or
  `copyright-file` is SBM4012 here; generation reads those files from the package [D77].
- *Constraints*: Idempotent: applying the same decoration twice gives the same result as applying it once. Atomic: a
  decoration that fails with SBM4005, SBM4006, SBM4009, SBM4011 or SBM4012 changes nothing.

**SbomGenerationOptions.Decoration**: Applies a decoration during generation.

- *Type*: Public .NET options property (PR 7).
- *Role*: Provider.
- *Contract*: When set, `SbomGenerator` applies the decoration (step 11 of the generation pipeline) to the generated
  model before the document canonicalizes it, and adds the warnings of the decoration to the diagnostics of the
  result. Before classification, the decoration tells the generator which build-only packages to keep even when
  `IncludeBuildDependencies` is off (see *Semantics*).
- *Constraints*: None beyond those of `Apply`; an error of the decoration fails the generation.

**SbomGenerationOptions.Decorations**: Applies several decorations during generation (decisions D37 and D43).

- *Type*: Public .NET options property (PR 14c).
- *Role*: Provider.
- *Contract*: `Decoration` is applied first, then each entry of `Decorations` in order, by `DecorationEngine.ApplyAll`.
  The tool repeats `--decoration`, the MSBuild extension takes a list in `SbomMarkDecorationFile`, so that a shared file
  of a toolchain and the file of a product combine. A component `id` is one namespace across the files: a duplicate is
  SBM4006 and names both files. A relationship refers to a component of another file by its `purl:`; an override of a
  later file sees the components that an earlier file added.

**Decoration diagnostics**: The codes that the subsystem reports. The Api subsystem's Diagnostic Catalog holds the
complete catalog.

- SBM4001: file not found, or invalid YAML (error).
- SBM4002: unsupported schema version (error).
- SBM4003: unknown key, or a forbidden YAML construct (error).
- SBM4004: undefined variable (error).
- SBM4005: unknown reference (error): a relationship end that names an id the file does not define, or a `purl:` or
  `subject` reference that matches nothing in the document.
- SBM4006: duplicate, including a component id collision, a component whose full package URL (with qualifiers and
  subpath) is that of an existing component, and two different texts for one `LicenseRef-` license (error; a listed
  license identifier may have a different text for each component, D84).
- SBM4007: override that matches nothing (information: a file that several projects share matches in some only, D51).
- SBM4008: glob that matches nothing (warning).
- SBM4009: invalid value, including an invalid purl, and a `purl:` reference of a relationship end, an override
  `match.purl` or a waiver that several components match, which names the candidates (error, D83).
- SBM4010: a variable file is missing, too large, not valid JSON or not of one of its two shapes (error).
- SBM4011: a file that a component reads its hashes from (`hashes.sha512-file`) is missing, is a folder or cannot be
  read when the decoration is applied (error, D76).
- SBM4012: a file that a component takes its license text or copyright from (`license-text-file`, `copyright-file`) is
  not a file of the package, differs from its recorded hash, is too large, is not text, is RTF that cannot be read, has
  no text, has no line that matches the pattern or no such numbered line; or the decoration is applied without a package
  (error, D77).

### Design

#### Parsing profile

The reader accepts a strict subset of YAML [D3]:

- The input is read as a YAML 1.2 node model; JSON is accepted.
- Every scalar is a string, except the keys that the v1 schema types as boolean (only `true` and `false`) or integer
  (`[0-9]+`). The YAML core schema is not applied, so `version: 1.10` stays `"1.10"` and `NO` is not `false`.
- These constructs are rejected: duplicate keys, anchors and aliases, tags, merge keys (`<<`), complex keys, and more
  than one document.
- `${name}` is substituted inside the parsed scalar values before schema validation, so a variable can never inject
  structure. `$${` escapes the substitution.
- Errors carry the file, line and column (SBM4001 to SBM4006 and SBM4009), and one `SbomException` carries all the
  findings of a file.
- A JSON Schema, `sbommark-decoration-1.schema.json`, is published and embedded in the library. It describes the JSON
  view of the file; the reader applies the same rules in code, plus the checks that a JSON Schema cannot express
  (license syntax, purl canonicalization, references between entries). A test validates documents against it.

#### Schema v1

```yaml
schema: sbommark-decoration/1
variables: { name: value }
components:
  - id: <local-id>                       # [a-z0-9-]+
    name: <string>
    version: <string>
    kind: <kind>                         # application | library | framework | container | operating-system
                                         # | device | device-driver | firmware | platform | archive | data | other
    supplier: { organization|person: <name>, email: <addr>, url: <url> } | unknown
    manufacturer: { organization|person: <name>, email: <addr>, url: <url> }
    originator: { … }
    license: <SPDX expression>           # declared
    concluded-license: <SPDX expression> # provenance "decoration"
    license-text: <string>               # required with a LicenseRef- license
    license-text-file: <path>            # instead of license-text: a file of the package; also for one listed license [D77]
    copyright, description, homepage, download, source: <url>
    copyright-file: <path>               # instead of copyright: a file of the package [D77]
    copyright-pattern: <regex>           # the first line of copyright-file that matches (default: the whole file)
    copyright-line: <n>                  # or the line n of copyright-file (not with copyright-pattern)
    purl: <purl>                         # canonicalized per type [D27]
    cpe: <CPE 2.3>
    hashes: { sha256: <hex>, sha512: <hex> }  # or { sha512-file: <path> }: SHA-256 and SHA-512 of the file [D76]
    filename: <string>                   # bsi:component:filename (default: derived)
    dependencies-complete: true|false    # default: unknown completeness [D20]
    files: [ <glob> ]                    # payload paths this component contains
overrides:
  - match: { purl: <purl> } | { name: <glob>, version: <exact> }
    supplier: { … } | unknown
    manufacturer: { … }
    license: <expr>
    concluded-license: <expr>
    dependencies-complete: true|false
    source: <http|https|git url>         # replaces the detected source repository [D65]
    description: <string>                # replaces the detected description [D65]
    scope: runtime|development|build     # reclassifies the dependency edges that point at the component
relationships:
  - from: subject|<id>|purl:<purl>
    type: contains|depends-on|derived-from   # derived-from: from was adapted or compiled from to [D60]
    scope: runtime|development|build     # depends-on only
    to: <subject|id|purl:purl>
    comment: <string>                    # SPDX relationship comment; a CycloneDX component property [D59]
waivers:                                 # accepted conformance findings, applied and recorded in the SBOM [D82]
  - rule: <SBMnnnn>                      # a component-level rule of a conformance profile
    component: <subject|id|purl:purl>    # one component; no wildcard, no list
    reason: <string>                     # required
    reviewed-by: <string>
    until: <yyyy-MM-dd>                  # the last day the waiver holds (UTC, inclusive)
```

The file is validated against the embedded JSON Schema. In the `relationships` entries, `from` and `to` take the same
reference forms, and so does the `component` of a `waivers` entry. An entry of `waivers` has the keys `rule`,
`component`, `reason`, `reviewed-by` and `until` only (any other key is SBM4003); every scalar is a string, so an
unquoted date is the text that the loader hands over. The `rule` must be a component-level rule of a conformance
profile (SBM4009 names whether a code is unknown, a document-level rule or a license policy finding), the `reason` and
the `reviewed-by` must not be blank after white space is put on one line, the `until` is a real calendar date of the
form `yyyy-MM-dd` (SBM4009), and the same rule for the same reference twice in a file is SBM4006.

#### Semantics

`DecorationEngine` applies a decoration in this order:

1. Expand the variables.
2. Add the components. A collision with an existing component gives SBM4006. A component that declares
   `hashes.sha512-file` gets the SHA-256 and SHA-512 of that file, which are read here (in the checks that run first,
   so a missing file is SBM4011 and changes nothing), never when the decoration is loaded [D76]. The file is only read:
   it is not a payload file and nothing of it is added to the document. A component that declares
   `license-text-file` or `copyright-file` gets the text of that payload file of the package (or payload folder), read
   in the same checks, verified against the SHA-256 that the document records for the file, with RTF stripped to text;
   the license text is stored under the one `LicenseRef-` identifier of the component, or given to that component alone
   when the identifier is a listed one (so the text of one MIT component is not stated for another, and two MIT
   components may have different texts, D84), and the
   copyright is the line that `copyright-pattern` or `copyright-line` selects, or the whole file. A file that cannot be
   used is SBM4012, and the model is unchanged [D77].
3. Apply the `files` globs. The globs are case-sensitive, and the matched payload files move from the subject to the
   component. A component with `files` also gets *contains* from the subject. A glob that matches no file gives
   SBM4008.
4. Apply the overrides. An override that matches nothing gives SBM4007; a `purl` match names one component by its full
   package URL (SBM4009 when it is ambiguous, see *DecorationEngine Design*). A `purl` match also matches build-only
   components, and an override can reclassify a component, so a decoration can promote a source generator or weaver that
   SbomMark cannot detect to shipped [D6]. When `IncludeBuildDependencies` is off, generation keeps the left-out
   packages that the decoration names: an override with a `purl` match, an override that matches by name and sets a
   `scope`, or a relationship end `purl:`. An override that matches by name pattern without a `scope` keeps nothing, so
   a broad pattern cannot undo the exclusion. The build-only decision compares a purl by its identity, so a purl written
   without qualifiers keeps the package whatever its `repository_url` qualifier; the reference itself is then resolved
   by its full package URL (D83). An override `source` and an override `description` replace the source repository and
   the description of the component, whether they were detected or came from an earlier decoration [D65].
5. Add the relationships. A `purl:` end names a component by its full package URL, like a waiver: the qualifiers and
   the subpath are part of the name, a reference without them names the one component with that identity, and one that
   several components match is SBM4009 (D83).
6. Record the waivers (decision D82). Each `component` reference resolves to a component (`subject`, a local
   id of the file, or `purl:` and the full purl of a component of the document: a reference that leaves out qualifiers
   that several components differ in is SBM4009, see *DecorationEngine Design*) and the waiver is recorded on that
   component as properties (see *SbomModel Design*), and is applied by the generation that calls the decoration. The
   waivers go last so that one can name a component that this decoration added. An
   unresolved reference is SBM4005, and a waiver that the component already records for the rule in another form (from
   another decoration, or from a loaded SBOM), or two references of the file that resolve to one component, is
   SBM4006, in the checks that run first. Recording the same waiver again changes nothing. A waiver does not keep a
   left-out build-only package in the SBOM, unlike a relationship end `purl:`: a waiver that names such a package is
   SBM4005. `check` uses the `waivers` of a decoration file only (see *Conformance Design*): it resolves them against
   the loaded SBOM, where a local id is found in the property `sbommark:decorationId` below, and ignores the rest of
   the file.
The operation is idempotent: a component that a decoration added carries the property `sbommark:decorationId` with its
local id, so a second application replaces it in place instead of colliding with it, and relationships are added only
when absent. Provenance of a concluded license that a decoration sets is `decoration`, and a
`concluded-license` is the basis that D23 allows for third-party components. Components that a decoration adds have
Unknown dependency completeness unless they say `dependencies-complete` [D20]. An override `scope` reclassifies every
*depends-on* edge that points at the component, and gives a component that nothing depends on an edge from the subject.
The checks that can fail run before anything changes, so a rejected decoration leaves the document untouched. Glob
matching uses a matcher with the documented semantics (case-sensitive, `/` separators, `*`, `?` and `**`); it is
replaced by FileScope when that ships.

#### PandocTool example

PandocTool packs a bundled Pandoc binary with `NuspecFile`. The example describes the Pandoc binary, the wrapper that
launches it, and the .NET SDK that packages it. In a CI build, the variables come from
`-p:SbomMarkVariables="pandoc-version=<version>;wrapper-version=<version>;dotnet-sdk-version=<version>"`.

```yaml
schema: sbommark-decoration/1
variables:
  pandoc-version: "0.0.0"
  wrapper-version: "0.0.0"
  dotnet-sdk-version: "0.0.0"
components:
  - id: pandoc
    name: Pandoc
    version: ${pandoc-version}
    kind: application
    supplier: { person: John MacFarlane, url: https://pandoc.org/ }
    manufacturer: { person: John MacFarlane, url: https://pandoc.org/ }
    license: GPL-2.0-or-later
    concluded-license: GPL-2.0-or-later
    copyright: "Copyright (C) 2006-2024 John MacFarlane <jgm at berkeley dot edu>"
    description: Universal markup converter
    homepage: https://pandoc.org/
    download: https://github.com/jgm/pandoc/releases/tag/${pandoc-version}
    source: https://github.com/jgm/pandoc
    purl: pkg:github/jgm/pandoc@${pandoc-version}
    dependencies-complete: false
    files: [ win-x64/**, linux-x64/** ]
  - id: dotnet-tool-wrapper
    name: DemaConsulting.DotnetToolWrapper
    version: ${wrapper-version}
    kind: application
    supplier: { organization: DEMA Consulting, url: https://github.com/demaconsulting }
    manufacturer:
      organization: DEMA Consulting
      url: https://github.com/demaconsulting/DotnetToolWrapper
    license: MIT
    concluded-license: MIT
    purl: pkg:github/demaconsulting/dotnettoolwrapper@${wrapper-version}
    dependencies-complete: true
    files: [ "tools/*/any/DemaConsulting.DotnetToolWrapper.*" ]
  - id: dotnet-sdk
    name: .NET SDK
    version: ${dotnet-sdk-version}
    kind: application
    supplier: { organization: Microsoft Corporation, url: https://dotnet.microsoft.com/ }
    license: MIT
    purl: pkg:generic/dotnet-sdk@${dotnet-sdk-version}
relationships:
  - from: subject
    type: depends-on
    scope: runtime
    to: pandoc
    comment: The wrapper launches the bundled Pandoc
  - from: subject
    type: depends-on
    scope: build
    to: dotnet-sdk
    comment: Used to package DemaConsulting.PandocTool
overrides:
  - match: { name: "Microsoft.*" }
    supplier: { organization: Microsoft Corporation }
```

The result in each format:

- *SPDX*: Pandoc and the wrapper are packages with `hasFiles` and `CONTAINS` from the subject. Pandoc also has
  `DEPENDS_ON` (it is not complete, so `Pandoc DEPENDS_ON NOASSERTION` is written to say that its dependencies are
  incomplete). The SDK has `BUILD_TOOL_OF`.
- *CycloneDX*: Pandoc and the wrapper are top-level components, with their `file` components nested inside them, listed
  in the subject's `dependsOn` and in an `assemblies` composition. Pandoc is in an `unknown` dependencies composition.
  The SDK has `scope: excluded`.
- Pandoc is GPL-2.0-or-later. An earlier SpdxTool workflow said GPL-2.0-only.

#### Units

- **DecorationFileReader** (see *DecorationFileReader Design*): gets the tree of strings, mappings and sequences of
  the YAML or JSON text from `YamlLoader` and the constructs that the strict profile rejects, substitutes the variables
  inside parsed scalars, validates the result against schema v1, canonicalizes purls per type [D27], and produces the
  data of an `SbomDecoration`. It reports SBM4001 to SBM4006 and SBM4009 with file, line and column.
- **YamlLoader** (see *YamlLoader Design*): the only code of the library that references SharpYaml. It reads a
  decoration file strictly from the parsing events (reporting every anchor, alias, tag, merge key, complex key,
  repeated key and later document with its position, and never expanding an alias) and a license policy file with the
  bounded deserializer, both within the nesting limit of 64 levels and with 1-based positions; a text it cannot read is
  returned as a failure with the reason and the position.
- **DecorationEngine** (see *DecorationEngine Design*): applies the data to a model in the order of *Semantics*:
  components, `files` globs, overrides (including reclassification), relationships, and waivers. It also tells
  generation which packages a decoration names (`Names`). It sets the provenance `decoration` and the completeness,
  keeps the operation idempotent and atomic, reads the files of `sha512-file` hashes and the text files of the package
  (`PackageTextFiles`, with the `RtfText` converter), and reports SBM4005 to SBM4009, SBM4011 and SBM4012 (as errors
  where the decoration cannot be applied), the information SBM4007 and the warning SBM4008.
