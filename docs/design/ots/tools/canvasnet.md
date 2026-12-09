## CanvasNet

This document describes the integration and usage design for the `CanvasNet` OTS software item.

### Purpose

CanvasNet (`DemaConsulting.CanvasNet.Tool`) is chosen to draw the diagram blocks (such as Mermaid) and
SVG pictures of the Markdown documents during the Pandoc conversion, before WeasyPrint renders the HTML
to PDF.

### Features Used

- Pandoc filter mode (`canvasnet pandoc-filter`), started by `docs/filters/canvasnet.lua`
- Mermaid diagram rendering
- SVG picture rendering
- Built-in self-validation suite (`--validate`)

### Integration Pattern

CanvasNet is consumed as a dotnet tool restored from the tool manifest. Every document definition lists
`docs/filters/canvasnet.lua` as a Pandoc filter; the shim starts `dotnet canvasnet pandoc-filter` once
per document, so each Pandoc step of the build-docs job uses it. Tool qualification evidence is produced
at the start of the build-docs job, before the first document is compiled, by
`dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx`. Each invocation is a
single process call with no persistent state.
