# Official SBOM Format Schemas

These files are unmodified, byte-identical copies of the official JSON schemas of the formats that SbomMark reads. The
tool embeds them as resources (`DemaConsulting.SbomMark.Tool.Commands.Schemas.{folder}.{file}`) and applies them
offline with NJsonSchema: the `validate` command (its `SbomValidator` unit) validates a CycloneDX 1.4 to 1.7 or SPDX
2.2 or 2.3 JSON document against the schema of its version (decision D81). The core library is not involved: it neither
embeds the schemas nor depends on NJsonSchema. The core library tests link the same files as fixtures
(`Fixtures/Schemas/`) and apply the schemas of CycloneDX 1.6 and SPDX 2.3 to everything that the writers write
(`Corpus/OfficialSchemas.cs`, a test-only use of NJsonSchema). A test compares the SHA-256 of each embedded file with
the value below, so a change of one of these files must change this README too.

- `cyclonedx/bom-1.4.schema.json`: [CycloneDX/specification][cdx-spec] `schema/bom-1.4.schema.json` at commit
  `ccbf7b5781ef534cd62616e3c4221004c7c82a66` (tag 1.4); SHA-256
  `51b79463558376e6397802cce4fd792037a941cda89f9a7cc0abd1b5cbeb67b7`; Apache-2.0.
- `cyclonedx/bom-1.5.schema.json`: [CycloneDX/specification][cdx-spec] `schema/bom-1.5.schema.json` at commit
  `c320fc0f0b46873864927d9d5684eea7ba439728` (tag 1.5); SHA-256
  `067f7824b08653839ea050ae9e09ca48375eadc2652b0e2a299476e7db90335b`; Apache-2.0.
- `cyclonedx/bom-1.6.schema.json`: [CycloneDX/specification][cdx-spec] `schema/bom-1.6.schema.json` at commit
  `55343ba19dee1785acf1ce9191540d5fd7b590db` (tag 1.6); SHA-256
  `3e92dddbc30cf7f6a02b80f0942b1a4cfd4fb1c26f1dfc4310afa9d613cafb93`; Apache-2.0.
- `cyclonedx/bom-1.7.schema.json`: [CycloneDX/specification][cdx-spec] `schema/bom-1.7.schema.json` at commit
  `4b3f59453366e27c8073fd24e98bf21ef8892c8e` (tag 1.7); SHA-256
  `df472ef4aaf593904c479293723a1a5c191d6672715c93b3c0b5c318f3914221`; Apache-2.0.
- `cyclonedx/cryptography-defs.schema.json` (referenced by `bom-1.7.schema.json` only):
  [CycloneDX/specification][cdx-spec] `schema/cryptography-defs.schema.json` at commit
  `4b3f59453366e27c8073fd24e98bf21ef8892c8e` (tag 1.7); SHA-256
  `018ea7f78b5208ec647cfd10f669cc9c26aba6aceb79c4da7f9c0ef4c99b60de`; Apache-2.0.
- `cyclonedx/jsf-0.82.schema.json` (referenced by every CycloneDX schema): [CycloneDX/specification][cdx-spec]
  `schema/jsf-0.82.schema.json` at commit `55343ba19dee1785acf1ce9191540d5fd7b590db` (tag 1.6); SHA-256
  `8bae002c25e723db7ee1f26afde680ae1a2b1a8f6b4b4b0fd65dc3becb090aae`; Apache-2.0.
- `cyclonedx/spdx.schema.json` (referenced by every CycloneDX schema): [CycloneDX/specification][cdx-spec]
  `schema/spdx.schema.json` at commit `fa52ed661ce4f768e131597dc4c3466114bc955b`; SHA-256
  `4b345e2329f209f34e960ae2a8e7cb46a166907e6a45e94978565925dc47b359`; Apache-2.0 (identifiers of the SPDX License List,
  CC-BY-3.0).
- `spdx-2.2/spdx-schema.json`: [spdx/spdx-spec][spdx-spec] `schemas/spdx-schema.json` at tag `v2.2.2` (commit
  `a05c12a2dd4652b1396fd2659f2cd3ea1f37faba`); SHA-256
  `c8328d14c33621a6be917569ad4c323d370220412edbaddc37ccf1e93e3ca88a`; CC-BY-3.0.
- `spdx-2.3/spdx-schema.json`: [spdx/spdx-spec][spdx-spec] `schemas/spdx-schema.json` at tag `v2.3` (commit
  `aadf3b0b8dbbabdb4d880b0fc714255fea436ff7`); SHA-256
  `239208b7ac287b3cf5d9a9af23f9d69863971102a5e1587a27a398b43490b89b`; CC-BY-3.0.

The CycloneDX 1.6 files, `jsf-0.82.schema.json` and `spdx.schema.json` are the same files, at the same commits and with
the same SHA-256 values, that `build.ps1 -Validators` downloads for the Python `jsonschema` check, so both schema checks
apply one schema version. CycloneDX 1.3 and older and SPDX 3 are not embedded, because SbomMark neither reads nor writes
them.

## Attribution

- The CycloneDX schemas are part of the CycloneDX specification, Copyright the OWASP Foundation and the CycloneDX
  contributors, licensed under the [Apache License 2.0][apache-2]. `spdx.schema.json` lists the license and exception
  identifiers of the [SPDX License List][spdx-license-list], licensed under [CC-BY-3.0][cc-by-3].
- The SPDX 2.2 and 2.3 JSON schemas are part of the SPDX specification, Copyright the Linux Foundation and its
  contributors, licensed under the [Creative Commons Attribution 3.0 license][cc-by-3] (CC-BY-3.0).

## Updating

Replace a file only with the official file of a released specification version, update its entry (commit or tag and
SHA-256) and the SHA-256 in `SchemaValidatorTests`, keep the `build.ps1` pins of the CycloneDX files in step, and record
the change in the pull request. Embedding a new version also needs its row in `SchemaValidator`, its reader in
the core library (`FormatRegistry`) and the embedded resource items of the tool project.

[cdx-spec]: https://github.com/CycloneDX/specification
[spdx-spec]: https://github.com/spdx/spdx-spec
[spdx-license-list]: https://spdx.org/licenses/
[apache-2]: https://www.apache.org/licenses/LICENSE-2.0
[cc-by-3]: https://creativecommons.org/licenses/by/3.0/
