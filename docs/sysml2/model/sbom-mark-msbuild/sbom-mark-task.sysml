package SbomMarkMsbuild_SbomMarkTask {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    part def SbomMarkTask {
        doc /* The MSBuild tasks of the extension: SbomMarkWriteSettings writes the settings file of the tool (including one percent-encoded --conclude-license argument per SbomMarkConclude item,         with its version or version range and declared license passed on as text, and one percent-encoded --project-license argument per project license item that the probe of the restore graph returns, with the decorations of that project, one percent-encoded --waive argument per SbomMarkWaive item, and the --upstream-conformance option), and SbomMarkTask runs the bundled sbommark tool out of process for one package, one installer or the output folder of one project (after Build, with the packages.config files that list its packages). Neither references the core library. */
        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.MSBuild/SbomMarkTask.cs", "src/DemaConsulting.SbomMark.MSBuild/SbomMarkWriteSettings.cs");
            testFiles = ("test/DemaConsulting.SbomMark.MSBuild.Tests/SbomMarkTaskTests.cs", "test/DemaConsulting.SbomMark.MSBuild.Tests/SbomMarkWriteSettingsTests.cs", "test/DemaConsulting.SbomMark.MSBuild.Tests/RecordingBuildEngine.cs");
            designFiles = ("docs/design/sbom-mark-msbuild/sbom-mark-task.md");
            verificationFiles = ("docs/verification/sbom-mark-msbuild/sbom-mark-task.md");
            requirementFiles = ("docs/reqstream/sbom-mark-msbuild/sbom-mark-task.yaml");
        }
    }

    // Language support and argument guards on netstandard2.0
    dependency SbomMarkTask to Polyfill;
}
