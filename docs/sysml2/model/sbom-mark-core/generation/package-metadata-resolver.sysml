package SbomMarkCore_PackageMetadataResolver {
    private import SoftwareItemMetadata::*;

    part def PackageMetadataResolver {
        doc /* Reads the metadata of restored packages from the local package folders, derives the distribution URL and the file name, and parses nuspec files. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/PackageMetadataResolver.cs", "src/DemaConsulting.SbomMark/Generation/NuspecInfo.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/GenerationUnitTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/package-metadata-resolver.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/package-metadata-resolver.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/package-metadata-resolver.yaml");
        }
    }
}
