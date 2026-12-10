## HelpCards Verification

This document provides the verification evidence for the HelpCards OTS software item.
Requirements for this OTS item are defined in the HelpCards OTS Software Requirements document.

### Required Functionality

HelpCards (`SbomMark-OTS-HelpCards-Cli` and `SbomMark-OTS-HelpCards-Testing`) shall answer the
help command of the tool from the cards embedded in the tool assembly, and report card defects and
example results to the tests of the tool.

### Verification Approach

HelpCards is a runtime library with no self-validation mode, so it is verified by integration tests in the fixed OTS
test project (`test/OtsSoftwareTests/HelpCardsTests.cs`), which use the real package with a small catalog of in-memory
cards, and by the tests of the tool, which use the real package and the cards embedded in the tool assembly. The tests
of the OTS project run on `net10.0` and `net11.0`.

### Test Scenarios

**Integration Tests of HelpCards**: These scenarios are tested in `HelpCardsTests.cs`.

- The command-line helper answers the help verb with the topic index and a topic with its card, with the tool name in
  place of the token, and leaves another command to the tool. This scenario is tested by
  `HelpCards_HelpCli_InMemoryCards_AnswersHelpVerbAndTopic`.
- The validator passes well-formed cards and reports a defect, a link to an example that the card does not have. This
  scenario is tested by `HelpCards_HelpCardValidator_WellFormedAndDefectiveCards_ReportsTheDefect`.
- The example runner runs the command examples of the cards and reports an example whose actual result differs from the
  stated one. This scenario is tested by `HelpCards_HelpExampleRunner_StatedAndActualResults_ReportsDifferences`.

**Help Command**: The help verb is answered from the embedded cards, in-process and by the built
tool, and its topic index prints the `Help topics (sbommark help <topic>):` header with an
`id  description` row for every root topic. This scenario is tested by
`HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero` and
`SbomMarkTool_HelpTopics_HelpVerb_ListsTopics`.

**Test Helpers**: The validator accepts the shipped cards, and the example runner runs every
command example against the built tool. This scenario is tested by
`HelpCommand_CreateOptions_ShippedCatalog_PassesValidation` and
`SbomMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults`.
