package SbomMarkTool_GenerateCommand {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_SbomMarkLibrary::*;

    part def GenerateCommand {
        doc /* The generate command: writes the CycloneDX and SPDX SBOMs of a .nupkg package through the public API of SbomMarkCore. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/GenerateCommand.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/generate-command.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/generate-command.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/generate-command.yaml");
        }
    }

    dependency GenerateCommand to SbomMarkLibrary;
}
