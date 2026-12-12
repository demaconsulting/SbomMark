package SbomMarkCore_PackageFolderTrust {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def PackageFolderTrust {
        doc /* Decides which package folders may be read: only the folders of the NuGet configuration of the build (the folders that the caller passes, the NUGET_PACKAGES folder and the default global packages folder), not the folders that the assets file names, unless the caller trusts them explicitly. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/PackageFolderTrust.cs", "src/DemaConsulting.SbomMark/Generation/PathIdentity.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/PackageFolderTrustTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/PathIdentityTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/package-folder-trust.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/package-folder-trust.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/package-folder-trust.yaml");
        }
    }

    // Reports a package folder that is not trusted (SBM3021) and a value that is not a path (SBM3019)
    dependency PackageFolderTrust to SbomDiagnostic;
}
