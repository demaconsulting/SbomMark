## CanvasNet Verification

This document provides the verification evidence for the `CanvasNet` OTS software item.

### Required Functionality

DemaConsulting.CanvasNet.Tool renders the diagram blocks (such as Mermaid) and SVG pictures of the
Markdown documents through its Pandoc filter, which every document definition runs.

### Verification Approach

The CI build-docs job runs `dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx`
before the first document is compiled, exercising the tool's built-in self-validation suite and recording
the results for ReqStream. Every Pandoc step of the job then runs the CanvasNet filter, and FileAssert
checks each generated document.

### Test Scenarios

#### CanvasNetTool_PandocFilter

**Scenario**: Self-validation runs the tool as a Pandoc filter.

**Expected**: The diagram blocks of the document are rendered.

**Requirement coverage**: `Template-OTS-CanvasNet-PandocFilter`.

#### CanvasNetTool_RenderMermaid

**Scenario**: Self-validation renders a Mermaid diagram.

**Expected**: The diagram is rendered.

**Requirement coverage**: `Template-OTS-CanvasNet-PandocFilter`.

#### CanvasNetTool_RenderSvg

**Scenario**: Self-validation renders a drawing to SVG.

**Expected**: A valid SVG is written.

**Requirement coverage**: `Template-OTS-CanvasNet-PandocFilter`.
