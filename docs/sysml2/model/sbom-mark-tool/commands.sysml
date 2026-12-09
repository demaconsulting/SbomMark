package SbomMarkTool_CommandsSubsystem {
    private import SoftwareItemMetadata::*;

    part def CommandsSubsystem {
        doc /* The SBOM commands of the tool: generate, check, report, verify and extract, each a thin caller of the public API of SbomMarkCore. Planned units, documented in the subsystem design until implemented: GenerateCommand, CheckCommand, ReportCommand, VerifyCommand, ExtractCommand. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/sbom-mark-tool/commands.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands.yaml");
        }
    }
}
