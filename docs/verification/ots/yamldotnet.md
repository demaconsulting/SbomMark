## YamlDotNet Verification

This document provides the verification evidence for the YamlDotNet OTS software item.
Requirements for this OTS item are defined in the YamlDotNet OTS Software Requirements document.

### Required Functionality

YamlDotNet (`SbomMark-OTS-YamlDotNet-NodeModel`) shall parse YAML into events with source marks, and expose anchors,
tags and duplicate keys, so that the decoration reader can reject them.

### Verification Approach

YamlDotNet ships as a package dependency of the core library, so it is verified by integration tests that use the
parser the way the decoration reader does: through the parsing events. The tests in
`test/OtsSoftwareTests/YamlDotNetTests.cs` run on `net10.0` and `net11.0` (and on `net481` on Windows, the framework
of the OTS test project that Polyfill needs) with the same
package version as the core library. The decoration tests of the core library add usage evidence: they run the reader
on every construct that the profile rejects.

### Test Scenarios

**Scalars, Marks and Styles**: A plain, a double-quoted and a literal scalar are parsed; the values are text (`1.10`
stays `1.10`), the styles differ, and the marks are the 1-based line and column. This scenario is tested by
`YamlDotNet_Parser_Scalars_ExposeMarksAndStyle`.

**Anchors, Tags and Duplicate Keys**: A document with an anchor, an alias, a tag, a merge key and a duplicate key is
parsed; the anchor, the alias, the tag, the merge key and both duplicate keys are visible in the events. This scenario
is tested by `YamlDotNet_Parser_AnchorsTagsAndDuplicateKeys_Exposed`.

**Documents, JSON and Errors**: Two documents give two document events, JSON parses as flow style, and a syntax error
throws a `YamlException` with its position. This scenario is tested by
`YamlDotNet_Parser_DocumentsJsonAndErrors_Reported`.
