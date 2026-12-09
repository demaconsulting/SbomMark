package SbomMarkTool_SelfTestSubsystem {
    public import SbomMarkTool_Validation::*;
    private import SoftwareItemMetadata::*;

    part def SelfTestSubsystem {
        doc /* Self-validation framework exercising the tool's own capabilities on demand. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/SelfTest/SelfTestSubsystemTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/self-test.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/self-test.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/self-test.yaml");
        }

        part validation : Validation;
    }
}
