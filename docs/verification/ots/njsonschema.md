## NJsonSchema Verification

This document provides the verification evidence for the NJsonSchema OTS software item.
Requirements for this OTS item are defined in the NJsonSchema OTS Software Requirements document.

### Required Functionality

- **Validation** (`SbomMark-OTS-NJsonSchema-Validate`): NJsonSchema shall validate JSON text in process against a
  draft-07 JSON schema that is loaded from memory, including the official CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3
  schemas with their referenced schemas, offline; report every violation with its location, kind and line, a violation
  inside an array item as a child error that holds the violation at the member that is wrong, and a string that does not
  match its declared format; and do so from several threads at once.
- **References** (`SbomMark-OTS-NJsonSchema-References`): NJsonSchema shall hand a relative file reference to the
  overridable `ResolveFileReferenceAsync` method of its reference resolver and a URL reference to
  `ResolveUrlReferenceAsync`, and pass the failure of the resolver to the caller.
- **Limits** (`SbomMark-OTS-NJsonSchema-Limits`): NJsonSchema shall refuse text that is not JSON, and a document nested
  beyond 64 levels, with a `JsonReaderException`.

### Verification Approach

NJsonSchema is consumed by the tool (SbomMarkTool) and ships in the tool package only, so it is verified by integration
tests that call the library the way the `SchemaValidator` unit of the tool does: a schema loaded from
memory with a resolver that overrides `ResolveFileReferenceAsync` and `ResolveUrlReferenceAsync`, and the text of a
document validated with `JsonSchema.Validate`. The tests in `test/OtsSoftwareTests/NJsonSchemaTests.cs` run on `net10.0`
and `net11.0` only, the frameworks of the tool and the core library (the class compiles to nothing on the `net481` leg
of the project), with the same version as the tool. They pin the behaviors that SbomMark relies on, so that an upgrade
that changes one of them fails here first.

The core library system tests, where NJsonSchema is a test-only reference and not a dependency of any package, add
independent evidence on every target framework of the core library tests (`net10.0`
and `net11.0` on Windows, Linux and macOS): the output of every corpus document is validated against the embedded
official schemas and expected to have no violation, and each test also validates a negative control that the schema must
reject, so a validator that accepts everything fails the test. The tests of the `SchemaValidator` unit of the tool add
usage evidence: they run the real library on the six embedded schemas through the tool's code, including the refusal
of a URL reference, and the architecture tests prove that only that unit references the library in the tool and that
the core library does not reference it. The TRX results of the test runs are the evidence.

### Test Scenarios

**Expected Package**: The assembly is named `NJsonSchema` and reports a version, whichever version the project resolves;
the behavior is proved by the scenarios below. This scenario is tested by `NJsonSchema_Assembly_IsTheExpectedPackage`.

**Draft-07 Validation from Memory**: A schema is loaded from text; a conforming document has no violation, and a
document with a missing required member, a value outside an enumeration and an item below a minimum has violations with
their path, kind and line. This scenario is tested by
`NJsonSchema_Validate_Draft07FromMemory_ReportsLocationKindAndLine`.

**Array Item Violation**: The violation of a member inside an array item is a child error whose one schema holds the
error at the path of the member. This scenario is tested by
`NJsonSchema_Validate_ArrayItemViolation_IsChildErrorWithLeafPath`.

**Date-Time Format**: A valid time passes and a string that is not a time is a date-time violation at its place. This
scenario is tested by `NJsonSchema_Validate_DateTimeFormat_IsChecked`.

**Several Threads**: One loaded schema gives the same violations to documents that are validated on many threads at
once. This scenario is tested by `NJsonSchema_Validate_SeveralThreads_SameResults`.

**Relative File Reference**: A schema that refers to another by a relative file name reaches `ResolveFileReferenceAsync`
with that file name and no URL is asked for, and the referenced schema applies. This scenario is tested by
`NJsonSchema_Load_RelativeFileReference_ReachesResolveFileReferenceAsyncOnly`.

**URL Reference**: A schema that refers to another by URL reaches `ResolveUrlReferenceAsync`, and the refusal of the
resolver reaches the caller. This scenario is tested by `NJsonSchema_Load_UrlReference_ReachesResolveUrlReferenceAsync`.

**Nesting Beyond the Limit**: A document nested 60 levels deep is parsed and 200 levels deep is refused with a
`JsonReaderException`. This scenario is tested by
`NJsonSchema_Validate_NestingBeyondSixtyFour_ThrowsJsonReaderException`.

**Text That Is Not JSON**: Text that is not JSON is refused with a `JsonReaderException`. This scenario is tested by
`NJsonSchema_Validate_NotJson_ThrowsJsonReaderException`.

**Written Documents Pass the Official CycloneDX Schema**: The CycloneDX output of every corpus model and every re-saved
foreign fixture is validated against `bom-1.6.schema.json`, with `spdx.schema.json` and `jsf-0.82.schema.json` resolved
from the embedded files; then a copy of the full-package output with an unknown component type is validated. Expected:
no violation for the corpus documents and at least one for the negative control, on `net10.0` and `net11.0`. This
scenario is tested by `SbomMarkCore_Save_CycloneDx_PassesOfficialSchema`.

**Written Documents Pass the Official SPDX Schema**: The SPDX output of every corpus model and every re-saved foreign
fixture is validated against the SPDX 2.3 `spdx-schema.json`; then a copy of the full-package output without
`spdxVersion` is validated. Expected: no violation for the corpus documents and at least one for the negative control,
on `net10.0` and `net11.0`. This scenario is tested by `SbomMarkCore_Save_Spdx_PassesSchemaAndSemanticRules`.
