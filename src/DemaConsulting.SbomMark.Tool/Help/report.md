---
title: Report on an SBOM
summary: Write the dependency report or the third-party notices as Markdown.
aliases:
  - notices
  - dependencies
tags:
  - tutorial
order: 3
see-also:
  - generate
  - command-line
examples:
  - name: report
    kind: snippet
    language: shell
    save-as: report.sh
    description: Write the direct dependencies of a package under a level-2 heading.
    content: '{{tool}} report My.Lib.1.0.0.cdx.json --depth 2 --output dependencies.md'
  - name: all
    kind: snippet
    language: shell
    save-as: report-all.sh
    description: List the transitive and build-time components too, grouped by license.
    content: |
      {{tool}} report My.Lib.1.0.0.nupkg --dependencies all --build-dependencies \
        --group license
  - name: notices
    kind: snippet
    language: shell
    save-as: report-notices.sh
    description: Write the third-party notices of the package.
    content: '{{tool}} report My.Lib.1.0.0.spdx.json --notices --output notices.md'
  - name: missing
    kind: command
    language: shell
    description: A file that does not exist is an error with its code. Exits 1.
    content: '{{tool}} report missing.cdx.json'
    exit: 1
    expect: 'SBM1001'
---
`{{tool}} report <input>` turns an SBOM into Markdown for a document.
The input is a CycloneDX or SPDX JSON file, or a `.nupkg` package, whose
embedded SBOM is used. The text goes to standard output, or to the file
that `--output <file>` names, as [[#report]] shows. Findings are printed
to standard error, so that standard output holds only the Markdown.

**Dependency report.** By default it lists the direct, shipped
dependencies in one table. `--dependencies all` adds the transitive ones,
and `--build-dependencies` lists build-time and development-only
components in a separate section, as [[#all]] shows. `--group license` or
`--group supplier` makes one table per license or supplier, which leaves
out the License or Supplier column because the heading shows it, and
`--third-party-only` leaves out the package itself and its first-party
components. `--title <text>` replaces the title. The tables have the
columns Name, Version, License and Supplier; `--purl` adds a Purl column,
for a reader who has no SBOM at hand.

**Heading depth.** `--depth <n>` (1 to 6, default 1) sets the level of
the title; every other heading is relative to it, so the text fits under
the heading of the document that includes it.

**Notices.** `--notices` writes the third-party notices instead: the
license texts of every component the package redistributes, without
versions, so that the text stays valid across updates. The report options
other than `--depth`, `--title`, and `--output` do not apply to it;
[[#notices]] shows the call.

**Errors.** A missing or unreadable input gives an error line with its
code and exit code 1, as [[#missing]] shows. A package that embeds no SBOM is
`SBM6001`, as for `check`, `verify` and `extract`.
