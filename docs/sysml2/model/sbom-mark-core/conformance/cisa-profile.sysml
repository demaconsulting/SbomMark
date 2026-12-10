package SbomMarkCore_CisaProfile {
    private import SoftwareItemMetadata::*;

    part def CisaProfile {
        doc /* The rules of the CISA 2025 draft profile, SBM7101 to SBM7104. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Conformance/CisaProfile.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Conformance/CisaProfileTests.cs");
            designFiles = ("docs/design/sbom-mark-core/conformance/cisa-profile.md");
            verificationFiles = ("docs/verification/sbom-mark-core/conformance/cisa-profile.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/conformance/cisa-profile.yaml");
        }
    }
}
