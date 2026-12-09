---
name: sbommark
schema: 2
title: SbomMark
summary: Built-in help of SbomMark, the SBOM generator for .NET builds.
---
{{tool}} is the command-line tool of SbomMark, which generates CycloneDX and SPDX software bills of materials
during .NET builds. The SBOM commands are not implemented yet; the tool offers the standard options,
self-validation for regulated projects, and this built-in help.

Every operation is an option. The only command is `{{tool}} help`, which must be the first argument and takes
topic names, such as `{{tool}} help command-line`.
