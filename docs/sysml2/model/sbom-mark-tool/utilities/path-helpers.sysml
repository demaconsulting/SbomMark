package SbomMarkTool_PathHelpers {
    private import SoftwareItemMetadata::*;

    part def PathHelpers {
        doc /* Safe path-combination utility guarding against path-traversal. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Utilities/PathHelpers.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Utilities/PathHelpersTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/utilities/path-helpers.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/utilities/path-helpers.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/utilities/path-helpers.yaml");
        }
    }
}
