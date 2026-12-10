package SbomMarkCore_PackageUrl {
    private import SoftwareItemMetadata::*;

    part def PackageUrl {
        doc /* The package URL parser with per-type canonicalization and the case-insensitive NuGet identity key. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Model/PackageUrl.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Model/PackageUrlTests.cs");
            designFiles = ("docs/design/sbom-mark-core/model/package-url.md");
            verificationFiles = ("docs/verification/sbom-mark-core/model/package-url.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/model/package-url.yaml");
        }
    }
}
