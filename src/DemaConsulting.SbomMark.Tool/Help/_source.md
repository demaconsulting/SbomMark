---
name: sbommark
schema: 2
title: SbomMark
summary: Built-in help of SbomMark, the SBOM generator for .NET builds.
---
{{tool}} is the command-line tool of SbomMark, which generates CycloneDX and SPDX software bills of materials
during .NET builds. Its commands are `generate`, which writes the SBOMs of a package or a folder, `report`, which writes
the dependency report or the third-party notices of an SBOM as Markdown, `check`, which checks an SBOM against
conformance profiles and a license policy, `validate`, which validates SBOM files against the official CycloneDX and
SPDX schemas, `verify`, which checks that the SBOMs of a package still describe its files, and `extract`, which writes
the SBOMs of a final package as files with the package hash. The tool also offers the standard options,
self-validation for regulated projects, and this built-in help.

Operations that are not commands are options (`--validate` is the self-test of the tool, and `validate` is the command
that validates SBOM files). The commands are `{{tool}} generate`, `{{tool}} report`, `{{tool}} check`,
`{{tool}} validate`, `{{tool}} verify`, `{{tool}} extract` and `{{tool}} help`, which must be the first argument and
takes topic names, such as `{{tool}} help command-line`.
