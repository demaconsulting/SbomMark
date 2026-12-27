package SbomMarkMsbuild {
    public import SbomMarkMsbuild_SbomMarkTask::*;
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    doc
    /*
     * SbomMarkMsbuild is the MSBuild extension (package DemaConsulting.SbomMark.MSBuild): a single-unit system whose
     * SbomMarkTask (with SbomMarkWriteSettings) runs after dotnet pack (and, for a WiX project or a project that is not
     * SDK-style with a packages.config, after Build) and runs the bundled sbommark tool out of process, which calls
     * SbomMarkCore through its public API. The three packages of this repository embed their own SBOMs with this
     * extension, built from the working tree (src/Directory.Build.props and src/Directory.Build.targets, decision D47).
     * Its runtime OTS item is Polyfill, the source-only language support compiled into its netstandard2.0 task assembly.
     */

    part def SbomMarkMsbuildSystem {
        doc /* The SbomMarkMsbuild system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.MSBuild.PackageTests/PackageIntegrationTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/EmbeddingTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/MigrationTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/DocumentTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/ConsumptionTests.cs",             "test/DemaConsulting.SbomMark.MSBuild.PackageTests/MultiProjectTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/SiblingLicenseTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/EmbeddedMergeTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/OwnPackageNoticesTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/PackageTestHarness.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/SbomJson.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/DecorationAndConformanceTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/MsiTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/DetectorTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/PackagesConfigTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/BundledToolTests.cs", "test/DemaConsulting.SbomMark.MSBuild.PackageTests/NativeToolTests.cs");            designFiles = ("docs/design/sbom-mark-msbuild.md");
            verificationFiles = ("docs/verification/sbom-mark-msbuild.md");
            requirementFiles = ("docs/reqstream/sbom-mark-msbuild.yaml");
        }

        part sbomMarkTask : SbomMarkTask;
        part polyfill : Polyfill;
    }
}
