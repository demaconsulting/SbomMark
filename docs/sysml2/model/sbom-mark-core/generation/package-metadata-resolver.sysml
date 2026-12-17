package SbomMarkCore_PackageMetadataResolver {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_AssetsFile::*;
    private import SbomMarkCore_ConfinedFiles::*;
    private import SbomMarkCore_PackageFolderTrust::*;
    private import SbomMarkCore_PayloadReader::*;

    part def PackageMetadataResolver {
        doc /* Reads the metadata of restored packages from the local package folders, derives the distribution URL and the file name, parses nuspec files (including the include and exclude of each dependency, which tell whether its run-time assets flow to a consumer), and reads the license and notice files of a package folder through ConfinedFiles. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/PackageMetadataResolver.cs", "src/DemaConsulting.SbomMark/Generation/NuspecInfo.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/PackageMetadataResolverTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/package-metadata-resolver.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/package-metadata-resolver.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/package-metadata-resolver.yaml");
        }
    }

    // Every read of a file of a package folder goes through the confined reads; the path comparison rule comes from the trust unit
    dependency PackageMetadataResolver to ConfinedFiles;
    dependency PackageMetadataResolver to PackageFolderTrust;

    // Reads the restore library that names the package, and normalizes the text of a file
    dependency PackageMetadataResolver to AssetsFile;
    dependency PackageMetadataResolver to PayloadReader;
}
