package SbomMarkCore_DetectorSelection {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_AssetsDetector::*;
    private import SbomMarkCore_EmbeddedSbomDetector::*;
    private import SbomMarkCore_InputSbomDetector::*;
    private import SbomMarkCore_NuspecDetector::*;
    private import SbomMarkCore_PackagesConfigDetector::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def DetectorSelection {
        doc /* Chooses the detectors of a run from the detector names and the plugins of the options (the standard detectors first, then the plugins), and holds the internal detector contract: the IDetector interface and the IPostClassificationDetector interface of the detectors that merge after the classification, the DetectionState that the detectors share and the PluginDetector adapter that runs a public ISbomDetector plugin. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/DetectorSelection.cs", "src/DemaConsulting.SbomMark/Generation/IDetector.cs", "src/DemaConsulting.SbomMark/Generation/DetectionState.cs", "src/DemaConsulting.SbomMark/Generation/PluginDetector.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/DetectorSelectionTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/ScriptedDetector.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/detector-selection.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/detector-selection.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/detector-selection.yaml");
        }
    }

    // Creates the standard detectors
    dependency DetectorSelection to AssetsDetector;
    dependency DetectorSelection to NuspecDetector;
    dependency DetectorSelection to PackagesConfigDetector;
    dependency DetectorSelection to EmbeddedSbomDetector;
    dependency DetectorSelection to InputSbomDetector;

    // Reports an unknown or invalid detector (SBM3024), a warning of a plugin (SBM3025), a failing plugin (SBM3026), a named detector that cannot apply (SBM3028) and a skipped detector (SBM3034)
    dependency DetectorSelection to SbomDiagnostic;
}
