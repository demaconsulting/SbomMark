## Pandoc Verification

This document provides the verification evidence for the `Pandoc` OTS software item.

### Required Functionality

DemaConsulting.PandocTool converts Markdown source documents to HTML as part of the documentation
build pipeline. FileAssert validates that each generated HTML file exists, has a non-trivial size,
contains a valid HTML title element, and includes expected document content. Passing FileAssert
assertions for each document type proves Pandoc executed correctly and produced meaningful output.

### Verification Approach

Pandoc is verified by self-validation evidence from the CI pipeline. Each scenario is a FileAssert
assertion that runs after Pandoc converts a specific Markdown document to HTML. A passing pipeline
run for all scenarios constitutes evidence that the requirement is satisfied.

### Test Scenarios

#### Pandoc_BuildNotesHtml

**Scenario**: FileAssert asserts the build-notes HTML file exists, is non-trivially sized, contains
a valid HTML title element, and includes expected document content.

**Expected**: FileAssert exits 0 for the build-notes HTML document.

**Requirement coverage**: `SbomMark-OTS-Pandoc`.

#### Pandoc_CodeQualityHtml

**Scenario**: FileAssert asserts the code-quality HTML file exists, is non-trivially sized, contains
a valid HTML title element, and includes expected document content.

**Expected**: FileAssert exits 0 for the code-quality HTML document.

**Requirement coverage**: `SbomMark-OTS-Pandoc`.

#### Pandoc_ReviewPlanHtml

**Scenario**: FileAssert asserts the review plan HTML file exists, is non-trivially sized, contains
a valid HTML title element, and includes expected document content.

**Expected**: FileAssert exits 0 for the review plan HTML document.

**Requirement coverage**: `SbomMark-OTS-Pandoc`.

#### Pandoc_ReviewReportHtml

**Scenario**: FileAssert asserts the review report HTML file exists, is non-trivially sized,
contains a valid HTML title element, and includes expected document content.

**Expected**: FileAssert exits 0 for the review report HTML document.

**Requirement coverage**: `SbomMark-OTS-Pandoc`.

#### Pandoc_DesignHtml

**Scenario**: FileAssert asserts the design document HTML file exists, is non-trivially sized,
contains a valid HTML title element, and includes expected document content.

**Expected**: FileAssert exits 0 for the design document HTML.

**Requirement coverage**: `SbomMark-OTS-Pandoc`.

#### Pandoc_VerificationHtml

**Scenario**: FileAssert asserts the verification HTML file exists, is non-trivially sized, contains
a valid HTML title element, and includes expected verification document content.

**Expected**: FileAssert exits 0 for the verification document.

**Requirement coverage**: `SbomMark-OTS-Pandoc`.

#### Pandoc_UserGuideHtml

**Scenario**: FileAssert asserts the user guide HTML file exists, is non-trivially sized, contains
a valid HTML title element, and includes expected document content.

**Expected**: FileAssert exits 0 for the user guide HTML document.

**Requirement coverage**: `SbomMark-OTS-Pandoc`.

#### Pandoc_RequirementsHtml

**Scenario**: FileAssert asserts the requirements HTML file exists, is non-trivially sized, contains a valid HTML
title element, and includes expected document content.

**Expected**: FileAssert exits 0 for the requirements document.

**Requirement coverage**: `SbomMark-OTS-Pandoc`. The requirements document is generated from the ReqStream output, so
this assertion runs after ReqStream; it is recorded as pipeline evidence and is not linked in the requirement's test
list, which ReqStream must already be able to resolve.

#### Pandoc_TraceMatrixHtml

**Scenario**: FileAssert asserts the trace matrix HTML file exists, is non-trivially sized, contains a valid HTML title
element, and includes expected document content.

**Expected**: FileAssert exits 0 for the trace matrix document.

**Requirement coverage**: `SbomMark-OTS-Pandoc`. Like the requirements document, the trace matrix is generated from the
ReqStream output, so this assertion runs after ReqStream and is not linked in the requirement's test list.
