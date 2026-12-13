# build.ps1
#
# PURPOSE:
#   Builds the solution in Release configuration and runs the unit tests, either all of them
#   (-All, the full local build and test run) or only the test projects a change affects
#   (-Changed / -Project).
#
# USAGE:
#   pwsh ./build.ps1 -Help                     Print the usage text and exit 0
#   pwsh ./build.ps1 -All                      Full local build and all tests
#   pwsh ./build.ps1 -Changed [-Base <ref>]    Only the test projects affected by the changes since <ref>
#                                              (default origin/main, else main) plus uncommitted changes
#   pwsh ./build.ps1 -Project DemaConsulting.SbomMark.Tool.Tests
#                                              Only the test projects affected by the named projects (full or short
#                                              names: Tests finds DemaConsulting.SbomMark.Tool.Tests, Core is the
#                                              core library; -Help lists this repository's names)
#   pwsh ./build.ps1 -Changed -Property Version=0.0.0-run.123
#                                              Forward MSBuild properties (-p:Name=Value) to every dotnet build and
#                                              dotnet test, with any scope; several as -Property A=1,B=2
#   pwsh ./build.ps1 -Project DemaConsulting.SbomMark.Tests -Validators
#                                              Also export the SBOM test corpus and check it with pyspdxtools, the
#                                              official CycloneDX 1.6 schema and sbomqs (needs Python and network
#                                              access on the first run; tools are cached in .validators/)
#   Add -DryRun to any scope to print the selection (and the properties) without building anything.
#   With no arguments the usage text is printed and the script exits 1 (a scope must be chosen).
#
#   A changed project selects every project that references it, directly or transitively, from the
#   ProjectReference graph, and files linked into another project (any item or file property that
#   points outside the project folder) select that project too. Changes that affect the whole
#   build (solution, project, props/targets, global.json, .editorconfig, nuget.config, tool manifest,
#   this script, scripts/ProjectScripts.psm1) fall back to the full build; repository files tests read
#   at run time select their test projects through $RuntimeReads; other changes the build does not
#   read select nothing. This works unchanged for a solution with one project pair or many.
#
#   The test platform is detected from global.json: "test": { "runner": "Microsoft.Testing.Platform" } runs
#   'dotnet test --project <path> --report-trx', anything else runs VSTest 'dotnet test <path> --logger trx';
#   results go to artifacts/tests either way. Do not customize the arguments per repository.
#
# EXTENSION POINTS:
#   Search for "[PROJECT-SPECIFIC]" comments to find the designated locations
#   for adding project-specific build or test operations.
#
# CUSTOMIZATION:
#   This script belongs to the project: extend it as the project grows. Add steps at the
#   [PROJECT-SPECIFIC] points and add optional parameters that focus a run. The reusable scoping
#   logic lives in scripts/ProjectScripts.psm1, which is delivered by the Agents release zip, is
#   shared across repositories, and must never be edited here. Slow or environment-dependent test
#   tiers (GUI automation, integration) may be opt-in switches.
#   With no arguments the script prints the usage text and exits 1; -All must still build and run
#   the standard test suite (agents rely on that), and never remove or weaken a test step to make
#   it pass.
#
#   SbomMark specifics: DemaConsulting.SbomMark.MSBuild.PackageTests consume the packed DemaConsulting.SbomMark.MSBuild
#   package, which bundles the MSBuild task and the core library, so a change to any project under src/
#   also selects them and packs DemaConsulting.SbomMark.MSBuild into test/packages first. The sample projects under
#   test/DemaConsulting.SbomMark.MSBuild.PackageTests/Fixtures are inputs of the package tests, not part of the project
#   graph. The opt-in -Validators tier runs the external SBOM validators over the corpus that the core library tests
#   export (SBOMMARK_CORPUS_DIR); it needs Python 3, so it is a switch and not part of the standard -All run.

param(
    # Full local build and all tests.
    [switch]$All,

    # Build and test only the projects affected by the changed files.
    [switch]$Changed,

    # Git reference to compare against for -Changed (default: origin/main, else main).
    [string]$Base,

    # Build and test only the projects affected by these projects (full or short names, e.g. Core, Tests).
    [string[]]$Project,

    # MSBuild properties (Name=Value) forwarded to every dotnet build and dotnet test, e.g. Version=1.2.3.
    [string[]]$Property,

    # Also export the SBOM test corpus and validate it with pyspdxtools, the CycloneDX 1.6 schema and sbomqs.
    [switch]$Validators,

    # Print the selection and exit without building.
    [switch]$DryRun,

    # Print the usage text and exit 0.
    [switch]$Help
)

Import-Module (Join-Path $PSScriptRoot 'scripts/ProjectScripts.psm1') -Force

# [PROJECT-SPECIFIC] Repository files that tests read at run time (through the repository root, not through a
# project item), mapped to the test project that reads them. Keep in step with the tests. Example:
#   '^docs/user_guide/tool\.md$' = 'DemaConsulting.SbomMark.Tool.Tests'
$RuntimeReads = [ordered]@{}

# [PROJECT-SPECIFIC] Short -Project names that no resolution rule can derive (exact name, unique dot-segment suffix,
# Core), as data: alias = project name. Empty by default. Example:
#   $ProjectAliases = @{ Ots = 'OtsSoftwareTests'; App = 'DemaConsulting.Foo' }
$ProjectAliases = @{ Ots = 'OtsSoftwareTests' }

# [PROJECT-SPECIFIC] Folders scanned for projects. The sample projects under test/DemaConsulting.SbomMark.MSBuild.PackageTests/Fixtures
# are inputs of the package tests, so that folder is left out of the scan and its project is added to the graph by
# hand (see Get-SbomMarkProjectGraph).
$packageTestsDir = 'test/DemaConsulting.SbomMark.MSBuild.PackageTests'
$packageTests = 'DemaConsulting.SbomMark.MSBuild.PackageTests'
$ProjectRoots = @('src', 'tools') + @(Get-ChildItem test -Directory -ErrorAction SilentlyContinue |
        Where-Object { "test/$($_.Name)" -ne $packageTestsDir } | ForEach-Object { "test/$($_.Name)" })

# Test platform: global.json selects Microsoft.Testing.Platform with "test": { "runner": "Microsoft.Testing.Platform" };
# otherwise VSTest is used. The platform decides the 'dotnet test' arguments (see Invoke-DotnetTest).
$UseTestingPlatform = $false
if (Test-Path global.json) {
    try { $UseTestingPlatform = (Get-Content -Raw global.json | ConvertFrom-Json).test.runner -eq 'Microsoft.Testing.Platform' }
    catch { Write-Host "Warning: global.json could not be read; assuming VSTest." }
}

function Invoke-DotnetTest {
    # Runs the tests of one project, or of the whole solution when no path is given, against the existing build
    param([string]$Path)

    # @(...) keeps a one-element list an array, so the splat passes the path whole and not character by character
    if ($UseTestingPlatform) {
        $target = @(if ($Path) { '--project'; $Path })
        dotnet test @target --no-build --configuration Release @PropertyArgs --report-trx --results-directory artifacts/tests
    } else {
        $target = @(if ($Path) { $Path })
        dotnet test @target --no-build --configuration Release @PropertyArgs --logger trx --results-directory artifacts/tests
    }
}

# [PROJECT-SPECIFIC] The project graph of $ProjectRoots plus the package tests project, which is added with its known
# shape (no project references and no linked files) because its folder is not scanned.
function Get-SbomMarkProjectGraph {
    $graph = Get-ProjectGraph -Root $ProjectRoots
    $graph[$packageTests] = [pscustomobject]@{
        Name       = $packageTests
        Path       = "$packageTestsDir/$packageTests.csproj"
        Directory  = $packageTestsDir
        References = @()
        Links      = @()
    }
    return $graph
}

# [PROJECT-SPECIFIC] The package tests consume the packed DemaConsulting.SbomMark.MSBuild package; pack it into test/packages and
# expose that folder to the tests. Returns exactly one [bool]: the output of every native command goes to the host, so
# it cannot become part of the return value (an array is always true, which hid a failed pack).
function Invoke-PackageBuild {
    param([switch]$NoBuild)

    Write-Host "Packing DemaConsulting.SbomMark.MSBuild..."
    $packagesDir = Join-Path $PSScriptRoot 'test/packages'
    Remove-Item (Join-Path $packagesDir 'DemaConsulting.SbomMark.MSBuild.*') -ErrorAction SilentlyContinue

    # The self-hosted pack runs the task assembly that the build just produced. A reused MSBuild node or build server
    # (started by an earlier build of another checkout or version) can still hold an older copy of that assembly and
    # fail the pack with MSB4064, so the servers are stopped first (decision D50). SbomMarkTaskHost already keeps the
    # tasks out of the reused nodes (decision D47); this covers the node that reads the assembly to inspect the task.
    dotnet build-server shutdown | Out-Host

    $packArgs = @('--configuration', 'Release', '--output', $packagesDir)
    if ($NoBuild) { $packArgs += '--no-build' }
    dotnet pack src/DemaConsulting.SbomMark.MSBuild/DemaConsulting.SbomMark.MSBuild.csproj @packArgs @PropertyArgs | Out-Host
    $packed = $LASTEXITCODE -eq 0
    if (-not $packed) { Write-Host "Error: dotnet pack failed with exit code $LASTEXITCODE." }

    # Expose the packages directory to the package tests
    $env:SBOMMARK_TEST_PACKAGES_DIR = $packagesDir

    # The SBOMs that SbomMark embedded in the package are checked with the tool that this build produced (the CI build
    # does the same for all three packages): they must still describe the package, meet the NTIA minimum elements and
    # have no BSI TR-03183-2 error
    if ($packed) {
        $tool = Join-Path $PSScriptRoot 'src/DemaConsulting.SbomMark.Tool/bin/Release/net10.0/DemaConsulting.SbomMark.Tool.dll'
        foreach ($package in Get-ChildItem (Join-Path $packagesDir 'DemaConsulting.SbomMark.MSBuild.*.nupkg')) {
            Write-Host "Checking the SBOMs of $($package.Name)..."
            dotnet $tool verify $package.FullName | Out-Host
            if ($LASTEXITCODE -ne 0) { return $false }
            dotnet $tool check $package.FullName --profile ntia-2021 | Out-Host
            if ($LASTEXITCODE -ne 0) { return $false }
            dotnet $tool check $package.FullName --profile bsi-tr-03183-2 --fail-on error | Out-Host
            if ($LASTEXITCODE -ne 0) { return $false }
        }
    }

    return [bool]$packed
}

# [PROJECT-SPECIFIC] The SBOM validators (-Validators). Pinned versions and SHA-256 values; the tools are cached in
# .validators/ (gitignored) and the logs written to artifacts/validators/, where the FileAssert 'validators' tests read
# them. Each log ends with a summary line; any failure, an empty corpus, or an accepted negative control fails the run.
$ValidatorPackages = @('spdx-tools==0.8.5', 'jsonschema[format-nongpl]==4.26.0', 'referencing==0.37.0',
    'rfc3339-validator==0.1.4', 'rfc3986-validator==0.1.1', 'rfc3987-syntax==1.1.0', 'license-expression==30.4.4')
$SbomqsVersion = '2.1.4'
$SbomqsArchives = @{
    'Windows_x86_64' = 'ea61e1088b21bd7414d1f47e3d97192a22a303d3da519cb5a723e0ff6b5c9570'
    'Windows_arm64'  = 'ef49e32a8fe14371bc159500b83a802f5dce18708169c5d57d462ade35b626b0'
    'Linux_x86_64'   = '74ad56c6cef4e2ddf301fde9e4700c14d4163e4cbb64a8263b3694ff8686698c'
    'Linux_arm64'    = '03040e3790f00049aafe3f0926a38e16b6b853720ef8c238b67a574415bbb549'
    'Darwin_x86_64'  = '85f9562333881920fbfb91be945ad488a5cf5653497de71d13d3d27b86f4ba0f'
    'Darwin_arm64'   = '49351339da5fa4c02637ed32be4f20c1f269879a3d9ecb5fa48cea43ffc1303e'
}
# The official CycloneDX 1.6 schema (specification tag 1.6) and the SPDX license id schema of the specification master
$CycloneDxSchemas = @(
    @{ Name = 'bom-1.6.schema.json'; Commit = '55343ba19dee1785acf1ce9191540d5fd7b590db'; Sha256 = '3e92dddbc30cf7f6a02b80f0942b1a4cfd4fb1c26f1dfc4310afa9d613cafb93' }
    @{ Name = 'jsf-0.82.schema.json'; Commit = '55343ba19dee1785acf1ce9191540d5fd7b590db'; Sha256 = '8bae002c25e723db7ee1f26afde680ae1a2b1a8f6b4b4b0fd65dc3becb090aae' }
    @{ Name = 'spdx.schema.json'; Commit = 'fa52ed661ce4f768e131597dc4c3466114bc955b'; Sha256 = '4b345e2329f209f34e960ae2a8e7cb46a166907e6a45e94978565925dc47b359' }
)
$CorpusDir = Join-Path $PSScriptRoot 'artifacts/corpus'

# Validates documents against the official CycloneDX 1.6 schema offline (draft-07 with format checks). Arguments: the
# schema folder, then the documents. The text is piped to the Python of the validator environment.
$CycloneDxSchemaCheck = @'
import json, pathlib, sys
from jsonschema import Draft7Validator, FormatChecker
from referencing import Registry, Resource
from referencing.jsonschema import DRAFT7
schemas = pathlib.Path(sys.argv[1])
def load(name):
    return json.loads((schemas / name).read_text(encoding="utf-8"))
names = ["bom-1.6.schema.json", "spdx.schema.json", "jsf-0.82.schema.json"]
registry = Registry().with_resources(
    [("http://cyclonedx.org/schema/" + n, Resource.from_contents(load(n), default_specification=DRAFT7)) for n in names])
validator = Draft7Validator(load(names[0]), registry=registry, format_checker=FormatChecker())
failed = 0
for path in sys.argv[2:]:
    errors = list(validator.iter_errors(json.loads(pathlib.Path(path).read_text(encoding="utf-8"))))
    for error in sorted(errors, key=lambda e: [str(p) for p in e.absolute_path]):
        print(path + ": " + "/".join(str(p) for p in error.absolute_path) + ": " + error.message[:300])
    print(("FAIL " if errors else "OK ") + path)
    failed += 1 if errors else 0
sys.exit(1 if failed else 0)
'@

function Get-SbomValidatorTools {
    # Installs the validator tools into .validators/ (once; later runs reuse them) and returns their paths
    $root = Join-Path $PSScriptRoot '.validators'
    $venv = Join-Path $root 'venv'
    $bin = Join-Path $venv ($IsWindows ? 'Scripts' : 'bin')
    $python = Join-Path $bin ($IsWindows ? 'python.exe' : 'python')
    if (-not (Test-Path $python)) {
        $system = (Get-Command python3, python -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
        if (-not $system) { throw 'Python 3 is required for -Validators.' }
        & $system -m venv $venv
        if ($LASTEXITCODE -ne 0) { throw 'The Python virtual environment could not be created.' }
    }
    & $python -m pip install --disable-pip-version-check --quiet @ValidatorPackages
    if ($LASTEXITCODE -ne 0) { throw 'The pinned validator packages could not be installed.' }

    # sbomqs: the release archive for this platform, verified against its pinned SHA-256
    $os = $IsWindows ? 'Windows' : ($IsMacOS ? 'Darwin' : 'Linux')
    $arch = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64' ? 'arm64' : 'x86_64'
    $sbomqsDir = Join-Path $root 'sbomqs'
    $sbomqs = Join-Path $sbomqsDir ($IsWindows ? 'sbomqs.exe' : 'sbomqs')
    if (-not (Test-Path $sbomqs)) {
        New-Item -ItemType Directory -Force $sbomqsDir | Out-Null
        $archive = Join-Path $sbomqsDir 'sbomqs.tar.gz'
        $asset = "sbomqs_${SbomqsVersion}_${os}_${arch}.tar.gz"
        Invoke-WebRequest "https://github.com/interlynk-io/sbomqs/releases/download/v$SbomqsVersion/$asset" -OutFile $archive
        if ((Get-FileHash $archive -Algorithm SHA256).Hash -ne $SbomqsArchives["${os}_${arch}"]) {
            Remove-Item $archive
            throw "The SHA-256 of $asset does not match the pinned value."
        }
        tar -xzf $archive -C $sbomqsDir
        if ($LASTEXITCODE -ne 0) { throw "$asset could not be extracted." }
    }

    # The official CycloneDX schemas, verified against their pinned SHA-256 values
    $schemas = Join-Path $root 'schemas'
    New-Item -ItemType Directory -Force $schemas | Out-Null
    foreach ($schema in $CycloneDxSchemas) {
        $path = Join-Path $schemas $schema.Name
        if (-not (Test-Path $path) -or (Get-FileHash $path -Algorithm SHA256).Hash -ne $schema.Sha256) {
            $url = "https://raw.githubusercontent.com/CycloneDX/specification/$($schema.Commit)/schema/$($schema.Name)"
            Invoke-WebRequest $url -OutFile $path
            if ((Get-FileHash $path -Algorithm SHA256).Hash -ne $schema.Sha256) {
                Remove-Item $path
                throw "The SHA-256 of $($schema.Name) does not match the pinned value."
            }
        }
    }

    return [pscustomobject]@{
        Python      = $python
        Pyspdxtools = Join-Path $bin ($IsWindows ? 'pyspdxtools.exe' : 'pyspdxtools')
        Sbomqs      = $sbomqs
        Schemas     = $schemas
    }
}

function Write-ValidatorLog {
    # Writes the lines of one validator, ending with the summary line that the FileAssert tests check
    param([string]$Name, [System.Collections.Generic.List[string]]$Lines, [int]$Checked, [int]$Failed)

    $Lines.Add("Summary: $Checked documents checked, $Failed failed")
    $Lines | Set-Content (Join-Path $PSScriptRoot "artifacts/validators/$Name.log")
    Write-Host "  ${Name}: $Checked documents checked, $Failed failed"
}

function Invoke-SbomValidators {
    # Checks the exported corpus; returns $true when every document passes and every negative control is rejected
    Write-Host "Validating the SBOM corpus..."
    try { $tools = Get-SbomValidatorTools }
    catch { Write-Host "Error: $($_.Exception.Message)"; return $false }

    New-Item -ItemType Directory -Force (Join-Path $PSScriptRoot 'artifacts/validators') | Out-Null
    $controls = Join-Path $PSScriptRoot '.validators/controls'
    New-Item -ItemType Directory -Force $controls | Out-Null
    $spdx = @(Get-ChildItem $CorpusDir -Recurse -Filter '*.spdx.json' -ErrorAction SilentlyContinue | Sort-Object FullName)
    $cdx = @(Get-ChildItem $CorpusDir -Recurse -Filter '*.cdx.json' -ErrorAction SilentlyContinue | Sort-Object FullName)
    if ($spdx.Count -eq 0 -or $cdx.Count -eq 0) {
        Write-Host "Error: the corpus in $CorpusDir is empty; DemaConsulting.SbomMark.Tests did not export it."
        return $false
    }
    $allPassed = $true

    # pyspdxtools: every SPDX document is valid; a document with a file without SHA-1 is rejected
    $lines = [System.Collections.Generic.List[string]]::new()
    $failed = 0
    foreach ($file in $spdx) {
        $output = & $tools.Pyspdxtools -i $file.FullName 2>&1
        if ($LASTEXITCODE -eq 0) { $lines.Add("OK $($file.FullName)") }
        else { $failed++; $lines.Add("FAIL $($file.FullName)"); $output | ForEach-Object { $lines.Add("  $_") } }
    }
    $source = $spdx | Where-Object Name -eq 'full-package.spdx.json' | Select-Object -First 1
    $control = Get-Content -Raw $source.FullName | ConvertFrom-Json -Depth 100
    $control.files[0].checksums = @($control.files[0].checksums | Where-Object algorithm -ne 'SHA1')
    $controlPath = Join-Path $controls 'no-sha1.spdx.json'
    $control | ConvertTo-Json -Depth 100 | Set-Content $controlPath
    & $tools.Pyspdxtools -i $controlPath *> $null
    if ($LASTEXITCODE -ne 0) { $lines.Add('Negative control rejected (a file without SHA-1)') }
    else { $failed++; $lines.Add('FAIL negative control accepted (a file without SHA-1)') }
    Write-ValidatorLog 'pyspdxtools' $lines $spdx.Count $failed
    if ($failed -gt 0) { $allPassed = $false }

    # The official CycloneDX 1.6 schema: every document is valid; an unknown component type is rejected
    $lines = [System.Collections.Generic.List[string]]::new()
    $output = @($CycloneDxSchemaCheck | & $tools.Python - $tools.Schemas @($cdx.FullName) 2>&1)
    $exitCode = $LASTEXITCODE
    $output | ForEach-Object { $lines.Add("$_") }
    $failed = @($cdx | Where-Object { $output -notcontains "OK $($_.FullName)" }).Count
    if ($exitCode -ne 0 -and $failed -eq 0) { $failed = $cdx.Count }
    $controlPath = Join-Path $controls 'unknown-type.cdx.json'
    $source = $cdx | Where-Object Name -eq 'full-package.cdx.json' | Select-Object -First 1
    (Get-Content -Raw $source.FullName).Replace('"type": "library"', '"type": "spaceship"') | Set-Content $controlPath
    $CycloneDxSchemaCheck | & $tools.Python - $tools.Schemas $controlPath *> $null
    if ($LASTEXITCODE -ne 0) { $lines.Add('Negative control rejected (an unknown component type)') }
    else { $failed++; $lines.Add('FAIL negative control accepted (an unknown component type)') }
    Write-ValidatorLog 'cyclonedx-schema' $lines $cdx.Count $failed
    if ($failed -gt 0) { $allPassed = $false }

    # sbomqs (it always exits 0): it reads CycloneDX 1.6 and sees at least the top-level components
    $lines = [System.Collections.Generic.List[string]]::new()
    $failed = 0
    foreach ($file in $cdx) {
        $expected = @((Get-Content -Raw $file.FullName | ConvertFrom-Json -Depth 100).components).Count
        $report = & $tools.Sbomqs score --json $file.FullName 2>$null | Out-String
        $score = ($report | ConvertFrom-Json -Depth 100 -ErrorAction SilentlyContinue).files | Select-Object -First 1
        if ($score -and $score.spec -eq 'cyclonedx' -and $score.spec_version -eq '1.6' -and $score.num_components -ge $expected) {
            $lines.Add("OK $($file.FullName): $($score.num_components) components, score $($score.sbom_quality_score)")
        } else {
            $failed++
            $lines.Add("FAIL $($file.FullName): '$($score.spec) $($score.spec_version)', $($score.num_components) of at least $expected components")
        }
    }
    Write-ValidatorLog 'sbomqs' $lines $cdx.Count $failed
    if ($failed -gt 0) { $allPassed = $false }

    # Every target framework wrote the same bytes
    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.Add("Frameworks: $(@(Get-ChildItem $CorpusDir -Directory | ForEach-Object Name) -join ', ')")
    $groups = @($spdx + $cdx | Group-Object Name)
    $failed = 0
    foreach ($group in $groups) {
        if (@($group.Group | ForEach-Object { (Get-FileHash $_.FullName -Algorithm SHA256).Hash } | Select-Object -Unique).Count -gt 1) {
            $failed++
            $lines.Add("FAIL differs between frameworks: $($group.Name)")
        }
    }
    Write-ValidatorLog 'corpus-comparison' $lines $groups.Count $failed
    if ($failed -gt 0) { $allPassed = $false }
    return $allPassed
}

# ==============================================================================
# USAGE AND SCOPE VALIDATION
# ==============================================================================

function Show-Usage {
    Write-ScriptUsage -Script 'build.ps1' -IterateWith '-Changed (or -Project)' `
        -Purpose 'build the solution (Release) and run the unit tests.' `
        -Options ([ordered]@{
            '-All'                   = 'Full local build and all tests; cannot be combined with another scope.'
            '-Changed'               = 'Only the test projects affected by files changed since the base, plus uncommitted files.'
            '-Base <ref>'            = 'Base reference for -Changed (default origin/main, else main).'
            '-Project <names>'       = 'Only the test projects affected by these projects (full or short names, e.g. Tests).'
            '-Property <Name=Value>' = 'MSBuild property for every dotnet build and test; several as A=1,B=2.'
            '-Validators'            = 'With a scope: also check the SBOM test corpus (pyspdxtools, CycloneDX schema, sbomqs).'
            '-DryRun'                = 'Print what would be built, tested, and skipped, then exit 0 without running anything.'
            '-Help'                  = 'Print this text and exit 0.'
        }) `
        -ChecksLabel 'Projects and aliases (-Project names; short names such as Core or Tests also work)' `
        -Checks @(try { Get-ProjectNameList (Get-SbomMarkProjectGraph) $ProjectAliases } catch { }) `
        -Examples @('-Changed', '-Project DemaConsulting.SbomMark.Tool', '-Changed -DryRun', '-Changed -Property Version=0.0.0-run.123', '-All', '-All -Validators')
}

if ($Help) { Show-Usage; exit 0 }

$scopeProblems = Test-ScopeArguments -Base $Base -Scopes ([ordered]@{
        All     = $All.IsPresent
        Changed = $Changed.IsPresent
        Project = [bool]$Project
    })
if ($scopeProblems.Count -gt 0) {
    $scopeProblems | ForEach-Object { Write-Host "Error: $_" }
    Write-Host ""
    Show-Usage
    exit 1
}

# MSBuild properties forwarded to every dotnet restore, build, and test as -p:Name=Value
try { $PropertyArgs = ConvertTo-MSBuildPropertyArgs $Property }
catch { Write-Host "Error: $($_.Exception.Message)"; exit 1 }
if ($PropertyArgs.Count -gt 0) { Write-Host "MSBuild properties: $($PropertyArgs -join ' ')" }

$buildError = $false

# [PROJECT-SPECIFIC] -Validators: the core library tests export the SBOM corpus to artifacts/corpus during the test run
if ($Validators -and -not $DryRun) {
    Remove-Item $CorpusDir -Recurse -Force -ErrorAction SilentlyContinue
    $env:SBOMMARK_CORPUS_DIR = $CorpusDir
}

# ==============================================================================
# SCOPED BUILD (-Changed / -Project)
# Selects the affected test projects; falls back to the full build when needed.
# ==============================================================================

$scoped = $false
if (-not $All) {
    $graph = Get-SbomMarkProjectGraph
    $selected = [System.Collections.Generic.HashSet[string]]::new()
    $fullReason = $null

    $names = @($Project | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    $known = (Get-ProjectNameList $graph $ProjectAliases) -join ', '
    if ($Project -and $names.Count -eq 0) {
        Write-Host "Error: no project named in '$($Project -join ' ')'. Known projects: $known"
        exit 1
    }
    foreach ($single in $names) {
        try { $resolved = Resolve-ProjectName $graph $single $ProjectAliases }
        catch { Write-Host "Error: $($_.Exception.Message)"; exit 1 }
        if (-not $resolved) {
            Write-Host "Unknown project '$single'. Known projects: $known"
            exit 1
        }
        [void]$selected.Add($resolved)
    }

    if ($Changed) {
        $changedFiles = Get-ChangedFiles -Base $Base
        if ($null -eq $changedFiles) {
            $fullReason = 'the changed files could not be determined'
        } else {
            Write-Host "Changed files: $($changedFiles.Count)"
            $fullReason = Add-ChangedProjects -Graph $graph -Files $changedFiles -Selected $selected -RuntimeReads $RuntimeReads
        }
    }

    if ($fullReason) {
        Write-Host "Full build required: $fullReason."
    } else {
        Expand-ReferencingProjects -Graph $graph -Selected $selected

        # [PROJECT-SPECIFIC] The package tests consume the packed package, which bundles the MSBuild task and the
        # core library, so a change to any selected src/ project selects them too
        if (@($graph.Values | Where-Object { $selected.Contains($_.Name) -and $_.Directory -like 'src/*' }).Count -gt 0) {
            [void]$selected.Add($packageTests)
        }

        # Test projects are built and tested; other leaf projects (tools/) are built only
        $tests = @($graph.Values | Where-Object { $selected.Contains($_.Name) -and $_.Directory -like 'test/*' })
        $tools = @($graph.Values | Where-Object { $selected.Contains($_.Name) -and $_.Directory -like 'tools/*' })
        $skipped = @($graph.Values | Where-Object { $_.Directory -like 'test/*' -and -not $selected.Contains($_.Name) })
        if ($tests.Count -eq 0 -and $tools.Count -eq 0) {
            Write-Host "Nothing to build: no changed file is read by the build."
            exit 0
        }

        Write-Host "Affected test projects (built and tested):"
        $tests | ForEach-Object { Write-Host "  $($_.Name)" }
        if ($tools.Count -gt 0) {
            Write-Host "Affected tool projects (build only):"
            $tools | ForEach-Object { Write-Host "  $($_.Name)" }
        }
        $coreTests = [bool]($tests | Where-Object { $_.Name -eq 'DemaConsulting.SbomMark.Tests' })
        if ($DryRun) {
            Write-Host "Skipped test projects ($($skipped.Count)): $(($skipped | ForEach-Object { $_.Name }) -join ', ')"
            if ($Validators) { Write-Host ($coreTests ? 'Validators: would check the exported SBOM corpus.' : 'Validators: skipped (DemaConsulting.SbomMark.Tests is not selected).') }
            Write-Host "Dry run: nothing was built or tested."
            exit 0
        }

        $scoped = $true
        foreach ($entry in $tests + $tools) {
            Write-Host "Building $($entry.Name)..."
            dotnet build $entry.Path --configuration Release @PropertyArgs
            if ($LASTEXITCODE -ne 0) { $buildError = $true }
        }

        if (-not $buildError) {
            # [PROJECT-SPECIFIC] Pack DemaConsulting.SbomMark.MSBuild before the package tests run
            if ($tests | Where-Object { $_.Name -eq $packageTests }) {
                if (-not (Invoke-PackageBuild)) { $buildError = $true }
            }
        }

        if (-not $buildError) {
            foreach ($entry in $tests) {
                Write-Host "Running tests: $($entry.Name)..."
                Invoke-DotnetTest $entry.Path
                if ($LASTEXITCODE -ne 0) { $buildError = $true }
            }

            # [PROJECT-SPECIFIC] Check the exported corpus once the core library tests passed
            if ($Validators -and -not $buildError) {
                if ($coreTests) { if (-not (Invoke-SbomValidators)) { $buildError = $true } }
                else { Write-Host 'Validators skipped: DemaConsulting.SbomMark.Tests is not selected.' }
            }
        } else {
            Write-Host "Skipping tests: the build failed."
        }
    }
}

if ($DryRun -and -not $scoped) {
    Write-Host "Dry run: would run the full build and all tests."
    if ($Validators) { Write-Host 'Validators: would check the exported SBOM corpus.' }
    exit 0
}

# ==============================================================================
# FULL BUILD (-All, or a scoped run that needs everything)
# ==============================================================================

if (-not $scoped) {
    # Each step runs only if the steps before it succeeded, so tests never run against stale binaries
    $failedStep = $null   # the step that failed first, so the skip message names the real cause
    Write-Host "Restoring dependencies..."
    dotnet restore @PropertyArgs
    if ($LASTEXITCODE -ne 0) { $buildError = $true; $failedStep = 'restore' }

    if (-not $buildError) {
        Write-Host "Building..."
        dotnet build --no-restore --configuration Release @PropertyArgs
        if ($LASTEXITCODE -ne 0) { $buildError = $true; $failedStep = 'build' }
    }

    # [PROJECT-SPECIFIC] Pack DemaConsulting.SbomMark.MSBuild for the package tests (the tests read test/packages)
    if (-not $buildError) {
        if (-not (Invoke-PackageBuild -NoBuild)) { $buildError = $true; $failedStep = 'pack' }
    }

    if (-not $buildError) {
        Write-Host "Running tests..."
        Invoke-DotnetTest
        if ($LASTEXITCODE -ne 0) { $buildError = $true }

        # [PROJECT-SPECIFIC] Check the exported corpus once all tests passed
        if ($Validators -and -not $buildError -and -not (Invoke-SbomValidators)) { $buildError = $true }
    } elseif ($failedStep -eq 'restore') {
        Write-Host "Skipping build and tests: restore failed."
    } else {
        Write-Host "Skipping tests: the $failedStep failed."
    }
}

if (-not $buildError) {
    Write-Host "Build and tests completed successfully!"
}

exit ($buildError ? 1 : 0)
