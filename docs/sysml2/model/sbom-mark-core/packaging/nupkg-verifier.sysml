package SbomMarkCore_NupkgVerifier {
    private import SoftwareItemMetadata::*;

    part def NupkgVerifier {
        doc /* Reads the SBOMs that a package embeds and checks the payload of the package against them: changed, extra and missing files, and disagreement between the CycloneDX and the SPDX SBOM. The public entry points NupkgSbom.ReadEmbedded and NupkgSbom.Verify belong to the unit. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Packaging/NupkgVerifier.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Packaging/NupkgVerifierTests.cs", "test/DemaConsulting.SbomMark.Tests/Packaging/VerifyFixture.cs");
            designFiles = ("docs/design/sbom-mark-core/packaging/nupkg-verifier.md");
            verificationFiles = ("docs/verification/sbom-mark-core/packaging/nupkg-verifier.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/packaging/nupkg-verifier.yaml");
        }
    }
}