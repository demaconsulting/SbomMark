package SbomMarkTool_CheckCommand {
    private import SoftwareItemMetadata::*;

    part def CheckCommand {
        doc /* The check command: checks an SBOM against conformance profiles and a license policy, prints the findings and exits with 1 on findings at or above --fail-on. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/CheckCommand.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/CheckCommandTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/CheckFixtures.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/check-command.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/check-command.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/check-command.yaml");
        }
    }
}
