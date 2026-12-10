# Official SBOM Format Schemas

These files are unmodified, byte-identical copies of the official JSON schemas of the formats that SbomMark writes.
The core library tests apply them in process with NJsonSchema (`Corpus/OfficialSchemas.cs`). They are test fixtures
only: they are never packed or shipped.

- `cyclonedx/bom-1.6.schema.json`: [CycloneDX/specification][cdx-spec] `schema/bom-1.6.schema.json` at commit
  `55343ba19dee1785acf1ce9191540d5fd7b590db` (tag 1.6); SHA-256
  `3e92dddbc30cf7f6a02b80f0942b1a4cfd4fb1c26f1dfc4310afa9d613cafb93`; Apache-2.0.
- `cyclonedx/jsf-0.82.schema.json`: [CycloneDX/specification][cdx-spec] `schema/jsf-0.82.schema.json` at commit
  `55343ba19dee1785acf1ce9191540d5fd7b590db` (tag 1.6); SHA-256
  `8bae002c25e723db7ee1f26afde680ae1a2b1a8f6b4b4b0fd65dc3becb090aae`; Apache-2.0.
- `cyclonedx/spdx.schema.json`: [CycloneDX/specification][cdx-spec] `schema/spdx.schema.json` at commit
  `fa52ed661ce4f768e131597dc4c3466114bc955b`; SHA-256
  `4b345e2329f209f34e960ae2a8e7cb46a166907e6a45e94978565925dc47b359`; Apache-2.0 (identifiers of the SPDX License List,
  CC-BY-3.0).
- `spdx-2.3/spdx-schema.json`: [spdx/spdx-spec][spdx-spec] `schemas/spdx-schema.json` at tag `v2.3`; SHA-256
  `239208b7ac287b3cf5d9a9af23f9d69863971102a5e1587a27a398b43490b89b`; CC-BY-3.0.

The three CycloneDX files are the same files, at the same commits and with the same SHA-256 values, that
`build.ps1 -Validators` downloads for the Python `jsonschema` check, so both schema checks apply one schema version.

## Attribution

- The CycloneDX schemas are part of the CycloneDX specification, Copyright the OWASP Foundation and the CycloneDX
  contributors, licensed under the [Apache License 2.0][apache-2]. `spdx.schema.json` lists the license and exception
  identifiers of the [SPDX License List][spdx-license-list], licensed under [CC-BY-3.0][cc-by-3].
- The SPDX 2.3 JSON schema is part of the SPDX specification, Copyright the Linux Foundation and its contributors,
  licensed under the [Creative Commons Attribution 3.0 Unported License][cc-by-3].

## Updating

Replace a file only with the official file of a released specification version, update its entry (commit or tag and
SHA-256), keep the `build.ps1` pins of the CycloneDX files in step, and record the change in the pull request.

[cdx-spec]: https://github.com/CycloneDX/specification
[spdx-spec]: https://github.com/spdx/spdx-spec
[spdx-license-list]: https://spdx.org/licenses/
[apache-2]: https://www.apache.org/licenses/LICENSE-2.0
[cc-by-3]: https://creativecommons.org/licenses/by/3.0/
