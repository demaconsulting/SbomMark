package SbomMarkCore_PackageMetadataResolver {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    part def PackageMetadataResolver {
        doc /* Reads the metadata of restored packages from the local package folders, derives the distribution URL and the file name, parses nuspec files, and reads the files of a package folder only from inside it. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/PackageMetadataResolver.cs", "src/DemaConsulting.SbomMark/Generation/NuspecInfo.cs", "src/DemaConsulting.SbomMark/Generation/ConfinedFiles.cs", "src/DemaConsulting.SbomMark/Generation/FileAccessReport.cs", "src/DemaConsulting.SbomMark/Generation/PackageFolderTrust.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/GenerationUnitTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/ConfinedFilesTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/PackageFolderTrustTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/package-metadata-resolver.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/package-metadata-resolver.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/package-metadata-resolver.yaml");
        }
    }

    // Confined reads of untrusted package paths on net10.0 and net11.0
    dependency PackageMetadataResolver to FileScope;
}
