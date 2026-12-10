## TestResults Verification

This document provides the verification evidence for the TestResults OTS software item.
Requirements for this OTS item are defined in the TestResults OTS Software Requirements document.

### Required Functionality

TestResults (`SbomMark-OTS-TestResults-Trx` and `SbomMark-OTS-TestResults-JUnit`) shall serialize
the self-validation results of the tool to TRX and JUnit XML files.

### Verification Approach

TestResults is a runtime library with no self-validation mode, so it is verified by integration tests in the fixed OTS
test project (`test/OtsSoftwareTests/TestResultsTests.cs`), which serialize a collection of results with the real
package, and by the tests of the tool, which run the real self-validation with the real package and check the files it
writes, in-process and through the built tool. The package is not mocked. The tests of the OTS project run on `net10.0`
and `net11.0`.

### Test Scenarios

**TRX Results**: A collection of results serializes to a TRX test run that holds each test with its outcome, and a
self-validation run with a `.trx` results path writes a TRX test run. This scenario is tested by
`TestResults_TrxSerializer_PassedAndFailedResults_WritesTrxWithOutcomes`,
`Validation_Run_WithTrxResultsFile_WritesTrxFile` and `SbomMarkTool_ValidateWithTrxResults_Requested_GeneratesTrxFile`.

**JUnit Results**: A collection of results serializes to a JUnit document that marks the failed test, and a
self-validation run with a `.xml` results path writes a JUnit document. This scenario is tested by
`TestResults_JUnitSerializer_PassedAndFailedResults_WritesJUnitWithFailure`,
`Validation_Run_WithXmlResultsFile_WritesXmlFile` and
`SbomMarkTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile`.
