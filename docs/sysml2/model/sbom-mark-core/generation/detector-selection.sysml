package SbomMarkCore_DetectorSelection {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_AssetsDetector::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def DetectorSelection {
        doc /* Chooses the detectors of a run from the detector names and the plugins of the options (the standard detector first, then the plugins), and holds the internal detector contract: the IDetector interface, the DetectionState that the detectors share and the PluginDetector adapter that runs a public ISbomDetector plugin. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/DetectorSelection.cs", "src/DemaConsulting.SbomMark/Generation/IDetector.cs", "src/DemaConsulting.SbomMark/Generation/DetectionState.cs", "src/DemaConsulting.SbomMark/Generation/PluginDetector.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/DetectorSelectionTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/ScriptedDetector.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/detector-selection.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/detector-selection.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/detector-selection.yaml");
        }
    }

    // Creates the standard detector
    dependency DetectorSelection to AssetsDetector;

    // Reports an unknown or invalid detector (SBM3024), a warning of a plugin (SBM3025) and a failing plugin (SBM3026)
    dependency DetectorSelection to SbomDiagnostic;
}
