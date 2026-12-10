---
name: sbommark
schema: 2
title: SbomMark
summary: Built-in help of SbomMark, the SBOM generator for .NET builds.
---
{{tool}} is the command-line tool of SbomMark, which generates CycloneDX and SPDX software bills of materials
during .NET builds. Its commands are `generate`, which writes the SBOMs of a package, `report`, which writes
the dependency report or the third-party notices of an SBOM as Markdown, and `check`, which checks an SBOM against
conformance profiles and a license policy. The tool also offers the standard options,
self-validation for regulated projects, and this built-in help.

Operations that are not commands are options. The commands are `{{tool}} generate`, `{{tool}} report`, `{{tool}} check`, and
`{{tool}} help`, which must be the first argument and takes topic names, such as `{{tool}} help command-line`.
