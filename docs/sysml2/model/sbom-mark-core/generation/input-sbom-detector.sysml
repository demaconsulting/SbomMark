package SbomMarkCore_InputSbomDetector {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_EmbeddedSbomDetector::*;
    private import SbomMarkCore_EmbeddedSbomMerger::*;
    private import SbomMarkCore_FormatDetector::*;
    private import SbomMarkCore_FormatRegistry::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def InputSbomDetector {
        doc /* The standard detector input-sbom: reads the SBOMs that the caller names (SbomGenerationOptions.InputSboms), each with the role of its root (contained, subject, depends-on, static-link, dynamic-link, build-tool) and an optional scope, and merges each into the model of the run by the rules of the embedded SBOMs without the root check (decisions D38 and D43): a named file that cannot be used is an error, the link roles record the declared linkage, and the file name is the recorded source. Includes the public SbomInputSbom entry type. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/InputSbomDetector.cs", "src/DemaConsulting.SbomMark/Api/SbomInputSbom.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/InputSbomDetectorTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/InputSbomScenarios.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/input-sbom-detector.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/input-sbom-detector.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/input-sbom-detector.yaml");
        }
    }

    // Merges each named SBOM beneath the component of its root
    dependency InputSbomDetector to EmbeddedSbomMerger;

    // Reports what the reader found in an SBOM, with the messages of the embedded SBOMs, and shares their size limit
    dependency InputSbomDetector to EmbeddedSbomDetector;

    // Reads the named files with the registered readers of the supported formats
    dependency InputSbomDetector to FormatDetector;
    dependency InputSbomDetector to FormatRegistry;

    // Reports coded diagnostics
    dependency InputSbomDetector to SbomDiagnostic;
}
