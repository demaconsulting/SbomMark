package SbomMarkCore_ConfinedFiles {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def ConfinedFiles {
        doc /* Reads the files of a package folder whose names come from untrusted data (the package path, the nuspec, the license file and the notice file), only from inside the folder: a lexical check on every target and, on net10.0 and net11.0, a read-only FileScope scope rooted at the package cache folder that refuses a link or a hard link that leads outside it, and on netstandard2.0 a refusal of every link on the way. FileAccessReport records the folders that were read with reduced guarantees; PathIdentity gives the physical identity of a folder path and the link test of every target; BoundedReader reads a stream for at most a limit plus one byte; NativeMethods is the one Windows-only unmanaged call (GetLongPathNameW, 8.3 short name expansion). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/ConfinedFiles.cs", "src/DemaConsulting.SbomMark/Generation/FileAccessReport.cs", "src/DemaConsulting.SbomMark/Generation/PathIdentity.cs", "src/DemaConsulting.SbomMark/Generation/BoundedReader.cs", "src/DemaConsulting.SbomMark/Generation/NativeMethods.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/ConfinedFilesTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/ConfinedFilesWalkTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/ConfinedFilesSubfolderTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/PathIdentityTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/UntrustedPackageDataTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/LinkSupport.cs", "test/DemaConsulting.SbomMark.Tests/Generation/TestNativeMethods.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/confined-files.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/confined-files.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/confined-files.yaml");
        }
    }

    // Confined reads of untrusted package paths on net10.0 and net11.0
    dependency ConfinedFiles to FileScope;

    // Applies the lexical check of the package metadata resolver (qualified name, because that unit imports this one)
    dependency ConfinedFiles to SbomMarkCore_PackageMetadataResolver::PackageMetadataResolver;

    // Turns the folders that were read with reduced guarantees into one information diagnostic
    dependency ConfinedFiles to SbomDiagnostic;
}
