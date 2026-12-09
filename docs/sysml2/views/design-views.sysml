// Views rendered into docs/design/generated/ for the Design document.
// Per SysML2Tools syntax, 'expose' is only valid inside a named 'view' usage
// (not a 'view def' definition), and it - not 'render' - is what scopes the
// rendered diagram content. SbomMark has three system packages (Core, MSBuild,
// and Tool), so SoftwareStructureView exposes each system part def, which
// renders as a frame with its direct subsystem and unit usages.
package SbomMarkDesignViews {
    private import StandardViewDefinitions::*;
    private import SbomMarkCore::*;
    private import SbomMarkMsbuild::*;
    private import SbomMarkTool::*;

    view SoftwareStructureView : InterconnectionView {
        expose SbomMarkCore::SbomMarkCoreSystem;
        expose SbomMarkMsbuild::SbomMarkMsbuildSystem;
        expose SbomMarkTool::SbomMarkToolSystem;
    }

    view SbomMarkCoreView {
        expose SbomMarkCoreSystem;
    }

    view SbomMarkMsbuildView {
        expose SbomMarkMsbuildSystem;
    }

    view SbomMarkToolView {
        expose SbomMarkToolSystem;
    }

    view CliView {
        expose CliSubsystem;
    }

    view CommandsView {
        expose CommandsSubsystem;
    }

    view ApiView {
        expose ApiSubsystem;
    }

    view ModelView {
        expose ModelSubsystem;
    }

    view FormatsView {
        expose FormatsSubsystem;
    }

    view GenerationView {
        expose GenerationSubsystem;
    }

    view DecorationView {
        expose DecorationSubsystem;
    }

    view PackagingView {
        expose PackagingSubsystem;
    }

    view ConformanceView {
        expose ConformanceSubsystem;
    }

    view ReportingView {
        expose ReportingSubsystem;
    }

    view SelfTestView {
        expose SelfTestSubsystem;
    }

    view UtilitiesView {
        expose UtilitiesSubsystem;
    }

    view ToolchainView : InterconnectionView {
        expose OtsTools::Toolchain;
        filter not (@SysML::Documentation);
    }
}
