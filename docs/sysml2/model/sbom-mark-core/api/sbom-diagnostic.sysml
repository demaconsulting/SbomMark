package SbomMarkCore_SbomDiagnostic {
    private import SoftwareItemMetadata::*;

    part def SbomDiagnostic {
        doc /* The coded findings (SbomDiagnostic, SbomSeverity, SbomFormat), the exception that carries them, and the internal diagnostic catalog and aggregation, including the codes of the delivery classification and of the upstream conformance findings (SBM3050, SBM7308 to SBM7310) and the codes of a stale and of an expired conformance waiver (SBM7312, SBM7313) and of conflicting recorded waivers (SBM1108) and the code of an invalid subject license, package URL or home page (SBM3051) and the code of a named package that ships (SBM3052). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Api/SbomDiagnostic.cs", "src/DemaConsulting.SbomMark/Api/SbomException.cs", "src/DemaConsulting.SbomMark/Api/SbomFormat.cs", "src/DemaConsulting.SbomMark/Api/DiagnosticCatalog.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Api/SbomDiagnosticTests.cs");
            designFiles = ("docs/design/sbom-mark-core/api/sbom-diagnostic.md");
            verificationFiles = ("docs/verification/sbom-mark-core/api/sbom-diagnostic.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/api/sbom-diagnostic.yaml");
        }
    }
}
