package SbomMarkCore_BsiProfile {
    private import SoftwareItemMetadata::*;

    part def BsiProfile {
        doc /* The rules of the BSI TR-03183-2 v2.1.0 profile, SBM7201 to SBM7216, with their clause references. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Conformance/BsiProfile.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Conformance/BsiProfileTests.cs");
            designFiles = ("docs/design/sbom-mark-core/conformance/bsi-profile.md");
            verificationFiles = ("docs/verification/sbom-mark-core/conformance/bsi-profile.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/conformance/bsi-profile.yaml");
        }
    }
}
