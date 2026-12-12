package SbomMarkCore_PackagesConfigDetector {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_AssetsFile::*;
    private import SbomMarkCore_ConfinedFiles::*;
    private import SbomMarkCore_DependencyClassifier::*;
    private import SbomMarkCore_PackageFolderTrust::*;
    private import SbomMarkCore_PackageMetadataResolver::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def PackagesConfigDetector {
        doc /* The standard detector packages-config: reads the packages.config files that the caller names (PackagesConfigFile), finds the folder of the installed packages and decides whether it may be read (PackagesFolderLocator), and turns the listed packages and the dependencies that their nuspec files declare into the nodes of the dependency graph, with the direct and development flags, the files of each package and the completeness, for a package, a folder or an installer. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/PackagesConfigDetector.cs", "src/DemaConsulting.SbomMark/Generation/PackagesConfigFile.cs", "src/DemaConsulting.SbomMark/Generation/PackagesFolderLocator.cs", "src/DemaConsulting.SbomMark/Generation/PathIdentity.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/PackagesConfigDetectorTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/PackagesConfigFileTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/PackagesFolderLocatorTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/PathIdentityTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/ConfinedFilesSubfolderTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/FirmwareScenarios.cs", "test/DemaConsulting.SbomMark.Tests/Generation/LinkageTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/packages-config-detector.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/packages-config-detector.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/packages-config-detector.yaml");
        }
    }

    // Lists the folders and files of the installed packages through the confined reads
    dependency PackagesConfigDetector to ConfinedFiles;
    dependency PackagesConfigDetector to PackageFolderTrust;
    dependency PackagesConfigDetector to PackageMetadataResolver;

    // Normalizes the framework names, and parses and compares versions
    dependency PackagesConfigDetector to AssetsFile;

    // Creates the nodes of the dependency graph, which the classifier completes
    dependency PackagesConfigDetector to DependencyClassifier;

    // Reports coded diagnostics
    dependency PackagesConfigDetector to SbomDiagnostic;
}
