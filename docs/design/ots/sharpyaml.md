## SharpYaml

This document describes the integration and usage design for the `SharpYaml` OTS software item (the NuGet package of
the same name).

### Purpose

SharpYaml parses the YAML of the decoration file and of the license policy file. Both files may come from authors that
the caller does not control, so the library is chosen for what it lets SbomMark bound: an event parser and a
deserializer that both take a fixed nesting limit, a deserializer with a limit on alias expansion, a node tree and
parsing events whose marks carry the source position, and the YAML 1.2 Core schema. It is managed code with no package
dependency on the runtimes that SbomMark targets, and it is the YAML library chosen by the organization. It replaced
YamlDotNet, which has crash classes found by fuzzing (a stack overflow on deep nesting ends the process and cannot be
caught); see decision D71.

SharpYaml is produced by another project with its own release lifecycle and SbomMark does not change it. It ships as a
package dependency of the core library and as a bundled assembly of the tool and MSBuild extension packages, so it is
a runtime OTS item.

### Features Used

| Feature | Usage in SbomMark |
| :--- | :--- |
| `Parser.CreateParser(TextReader, int)` and the events | Strict decoration read and whole-text pass, depth limit |
| `Scalar`, `NodeEvent` (`Anchor`, `Tag`), `AnchorAlias` | The text, style, anchor and tag of each node |
| `DocumentStart`, `MappingStart`, `SequenceStart` and their ends | The structure and the documents of the stream |
| `YamlSerializer.Deserialize<YamlElement>(string, options)` | The license policy tree of the first document, bounded |
| `YamlValue`, `YamlMapping`, `YamlSequence` | The policy nodes: text, style, tag, start mark; key and value pairs |
| `YamlSerializerOptions` | `MaxDepth`, `MaxAliasExpansion` and `Schema = Core` on every load |
| `YamlException` (`Reason`, `Start`) and `Mark` | Every failure; the zero-based mark becomes a 1-based position |

### Integration Pattern

SharpYaml is an exact-pin package reference of the core library project. All YAML reading goes through the
`YamlLoader` unit of the Decoration subsystem (see *YamlLoader Design*), the only code of the library that references
the package; the architecture test `DecorationSubsystem_SharpYaml_ReferencedOnlyByYamlLoader` checks it. No SharpYaml
type leaves the unit: callers receive SbomMark's own tree, problems and failures.

- **Two read paths.** A decoration file is read from the parsing events (strict profile, decision D3): every anchor,
  alias, tag, merge key, complex key, repeated key and later document is reported with its position, and an alias is
  replaced by an empty placeholder, never expanded. A license policy, which may reuse values through anchors and
  aliases, is read with `YamlSerializer.Deserialize<YamlElement>` after an events pass over the whole text.
- **Never the model loader.** `YamlStream.Load` (the model API) has no limit on alias expansion and is never used. The
  rule that untrusted YAML is loaded only through the bounded deserializer exists to cap alias expansion; the strict
  decoration read meets its intent more strongly, because it rejects every alias at the event level and expands none,
  and the positions of aliases are visible only as events (an expanded node keeps the position of its anchor). The
  event parser enforces the same nesting limit as the deserializer (decision D71).
- **Fixed limits, stated explicitly.** The nesting limit is 64 levels on the event parser and on the deserializer, and
  the alias expansion limit of the deserializer is 100,000 nodes; the schema is `Core`. A fresh `YamlSerializerOptions`
  reports zero for both limits, which means the default of the library, so the constants are always stated. The depth
  is the only protection between a hostile text and a stack overflow; a text nested 100,000 levels deep is refused as a
  `YamlException` that names the limit, and the deserializer counts the depth of an expanded alias too.
- **Text only, no `Stream` overloads.** The stream overloads decode strictly and throw `DecoderFallbackException` for a
  byte that is not UTF-8. SbomMark reads the files with `File.ReadAllText`, whose decoder turns such a byte into
  U+FFFD, and hands the library a string. A character outside the YAML 1.2 character set (a NUL or another control
  character) is a `YamlException` at its position.
- **First document only.** `Deserialize` reads the first document and ignores the rest, even a malformed one, so the
  loader parses the whole text to events first; a defect in any document fails the load, an alias must name an anchor
  defined earlier in its document, and the documents are counted so that the policy reader refuses a second one.
- **Enumeration, never keyed lookup.** A mapping with a repeated key loads, and every keyed lookup of it throws
  `ArgumentException`. The loader refuses a repeated key with its position and reads mappings by enumeration only.
- **Tags.** An unknown tag is accepted silently and exposed on the node. The strict read rejects every tag; the policy
  load rejects every tag outside the seven of the YAML 1.2 Core schema and the non-specific tag `!`.
- **Merge keys.** `<<` is an ordinary key: the strict read reports it, and in a policy it is an unknown key.
- **Positions.** Marks count from zero; the loader converts them to the 1-based line and column of SbomMark's messages
  in one place.

The package version is an exact pin because the behavior that SbomMark relies on (the limits, the lenient places it
guards, the reasons and positions of errors) can change between releases. An upgrade is a deliberate change that, in
the same change, re-runs the pin tests in `test/OtsSoftwareTests/SharpYamlTests.cs` (whose
`SharpYaml_Assembly_IsTheReviewedVersion` fails on any other version), reviews the license in the package SBOM and the
third-party notices, and updates this design and the OTS requirements. The exact pin also becomes an exact-version
dependency of the `DemaConsulting.SbomMark` package, so a consumer that references another SharpYaml version gets a
NuGet version conflict to resolve.
