package SbomMarkTool_UtilitiesSubsystem {
    public import SbomMarkTool_PathHelpers::*;
    private import SoftwareItemMetadata::*;

    part def UtilitiesSubsystem {
        doc /* Shared, independently testable helper functions used by other subsystems. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Utilities/UtilitiesSubsystemTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/utilities.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/utilities.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/utilities.yaml");
        }

        part pathHelpers : PathHelpers;
    }
}
