## NJsonSchema Verification

This document provides the verification evidence for the NJsonSchema OTS software item.
Requirements for this OTS item are defined in the NJsonSchema OTS Software Requirements document.

### Required Functionality

NJsonSchema (`SbomMark-OTS-NJsonSchema-Validate`) shall validate JSON documents in process against the official
CycloneDX 1.6 JSON schema with its referenced schemas and against the official SPDX 2.3 JSON schema, offline, and
report every violation.

### Verification Approach

NJsonSchema is verified by the core library system tests that use it, which run in the CI build job on every target
framework of the core library tests (`net481` on Windows, `net10.0` and `net11.0` on Windows, Linux and macOS). The
tests validate the output of every corpus document against the vendored official schemas and expect no violation, and
each test also validates a negative control that the schema must reject, so a validator that accepts everything fails
the test. The schemas are loaded with a reference resolver that refuses URL references, so a passing run shows that
the references are resolved offline from the vendored files. The TRX results of the test runs are the evidence.

### Test Scenarios

#### SbomMarkCore_Save_CycloneDx_PassesOfficialSchema

**Scenario**: The CycloneDX output of every corpus model and every re-saved foreign fixture is validated against
`bom-1.6.schema.json`, with `spdx.schema.json` and `jsf-0.82.schema.json` resolved from the vendored files; then a copy
of the full-package output with an unknown component type is validated.

**Expected**: No violation for the corpus documents, and at least one violation for the negative control, on `net481`,
`net10.0` and `net11.0`.

**Requirement coverage**: `SbomMark-OTS-NJsonSchema-Validate`.

#### SbomMarkCore_Save_Spdx_PassesSchemaAndSemanticRules

**Scenario**: The SPDX output of every corpus model and every re-saved foreign fixture is validated against the SPDX 2.3
`spdx-schema.json`; then a copy of the full-package output without `spdxVersion` is validated.

**Expected**: No violation for the corpus documents, and at least one violation for the negative control, on `net481`,
`net10.0` and `net11.0`.

**Requirement coverage**: `SbomMark-OTS-NJsonSchema-Validate`.
