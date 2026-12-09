package SbomMarkCore_SbomDiagnostic {
    private import SoftwareItemMetadata::*;

    part def SbomDiagnostic {
        doc /* The coded findings (SbomDiagnostic, SbomSeverity, SbomFormat), the exception that carries them, and the internal diagnostic catalog and aggregation. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Api/SbomDiagnostic.cs", "src/DemaConsulting.SbomMark/Api/SbomException.cs", "src/DemaConsulting.SbomMark/Api/SbomFormat.cs", "src/DemaConsulting.SbomMark/Api/DiagnosticCatalog.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Api/SbomDiagnosticTests.cs");
            designFiles = ("docs/design/sbom-mark-core/api/sbom-diagnostic.md");
            verificationFiles = ("docs/verification/sbom-mark-core/api/sbom-diagnostic.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/api/sbom-diagnostic.yaml");
        }
    }
}
