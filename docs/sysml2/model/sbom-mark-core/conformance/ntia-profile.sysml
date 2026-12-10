package SbomMarkCore_NtiaProfile {
    private import SoftwareItemMetadata::*;

    part def NtiaProfile {
        doc /* The rules of the NTIA 2021 minimum elements profile, SBM7001 to SBM7008. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Conformance/NtiaProfile.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Conformance/NtiaProfileTests.cs");
            designFiles = ("docs/design/sbom-mark-core/conformance/ntia-profile.md");
            verificationFiles = ("docs/verification/sbom-mark-core/conformance/ntia-profile.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/conformance/ntia-profile.yaml");
        }
    }
}
