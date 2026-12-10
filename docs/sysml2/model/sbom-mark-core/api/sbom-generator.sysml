package SbomMarkCore_SbomGenerator {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    part def SbomGenerator {
        doc /* The public entry point of generation, with the data types of its inputs and result (SbomGenerationOptions, SbomAssetsBinding, SbomGenerationResult) and the options of the report methods (SbomReportOptions, SbomNoticesOptions). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Api/SbomGenerator.cs", "src/DemaConsulting.SbomMark/Api/SbomGenerationOptions.cs", "src/DemaConsulting.SbomMark/Api/SbomGenerationResult.cs", "src/DemaConsulting.SbomMark/Api/SbomAssetsBinding.cs", "src/DemaConsulting.SbomMark/Api/SbomReportOptions.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Api/ApiSubsystemGeneratorTests.cs");
            designFiles = ("docs/design/sbom-mark-core/api/sbom-generator.md");
            verificationFiles = ("docs/verification/sbom-mark-core/api/sbom-generator.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/api/sbom-generator.yaml");
        }
    }

    // Argument guards on netstandard2.0
    dependency SbomGenerator to Polyfill;
}
