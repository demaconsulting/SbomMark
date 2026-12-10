package SbomMarkTool_VerifyCommand {
    private import SoftwareItemMetadata::*;

    part def VerifyCommand {
        doc /* The verify command: checks that the SBOMs of a package still describe its payload, prints the findings and exits with 1 on an error finding. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/VerifyCommand.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/VerifyCommandTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/PackageTools.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/verify-command.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/verify-command.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/verify-command.yaml");
        }
    }
}