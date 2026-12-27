# lint.ps1
#
# PURPOSE:
#   Runs the lint checks and reports failures. Exits 1 on error.
#   Used by CI/CD as the merge gate (-All) and by the lint-fix agent during pre-PR cleanup.
#
#   To auto-fix formatting issues, run fix.ps1 instead.
#
# USAGE:
#   pwsh ./lint.ps1 -Help                     Print the usage text and exit 0
#   pwsh ./lint.ps1 -All                      All checks (CI merge gate)
#   pwsh ./lint.ps1 -Changed [-Base <ref>]    Only the checks whose inputs changed since <ref>
#                                             (default origin/main, else main) plus uncommitted changes;
#                                             a selected check runs over the whole repository (read-only),
#                                             except dotnet format, which is limited to the changed .cs files
#                                             unless project or build configuration files changed
#   pwsh ./lint.ps1 -Check lintmark,textlint  Only the named checks, in full; with -Changed, only the named
#                                             checks whose inputs changed
#   Add -DryRun to any scope to print which checks would run without running them.
#   With no arguments the usage text is printed and the script exits 1 (a scope must be chosen).
#
# EXTENSION POINTS:
#   Search for "[PROJECT-SPECIFIC]" comments to find the designated locations
#   for adding project-specific lint checks.
#
# CUSTOMIZATION:
#   This script belongs to the project: extend it as the project grows. Add steps at the
#   [PROJECT-SPECIFIC] points, update tool versions, and add optional parameters that focus a run.
#   To add a check, add it to the $checks table (its name becomes a valid -Check value and
#   appears in the usage text), then add its input filter and its run step at the
#   [PROJECT-SPECIFIC] points. The reusable scoping logic lives in scripts/ProjectScripts.psm1,
#   which is delivered by the Agents release zip, is shared across repositories, and must never
#   be edited here.
#   With no arguments the script prints the usage text and exits 1; -All must still run every
#   check (CI relies on that), and never remove or weaken a check to make it pass.

param(
    # Run every check (what CI runs).
    [switch]$All,

    # Run only the checks whose inputs changed.
    [switch]$Changed,

    # Git reference to compare against for -Changed (default: origin/main, else main).
    [string]$Base,

    # Run only the named checks (see the usage text for the valid names).
    [string[]]$Check,

    # Print which checks would run and exit without running them.
    [switch]$DryRun,

    # Print the usage text and exit 0.
    [switch]$Help
)

Import-Module (Join-Path $PSScriptRoot 'scripts/ProjectScripts.psm1') -Force

# ==============================================================================
# CHECK TABLE
# Every check in run order: its -Check name, the title shown in progress output, and the
# reason shown when -Changed skips it. [PROJECT-SPECIFIC] Add repository-specific checks here.
# ==============================================================================

$checks = [ordered]@{
    yamllint    = @{ Title = 'YAML';             Skip = 'no YAML files changed' }
    textlint    = @{ Title = 'spelling';         Skip = 'no spell-checked files changed' }
    lintmark    = @{ Title = 'markdown';         Skip = 'no Markdown files changed' }
    'doc-sets'  = @{ Title = 'document sets';    Skip = 'no documentation chapters or printmark.yaml files changed' }
    reqstream   = @{ Title = 'reqstream';        Skip = 'no requirements files changed' }
    versionmark = @{ Title = 'versionmark';      Skip = '.versionmark.yaml not changed' }
    reviewmark  = @{ Title = 'reviewmark';       Skip = 'no reviewed files changed' }
    sysml2tools = @{ Title = 'sysml2tools';      Skip = 'no SysML2 model files changed' }
    format      = @{ Title = 'dotnet format';    Skip = 'no C# or project files changed' }
    # [PROJECT-SPECIFIC] The license allow-list of the package dependencies (see DEPENDENCY LICENSES below)
    licenses    = @{ Title = 'dependency licenses'; Skip = 'no project or package configuration changed' }
}

# ==============================================================================
# USAGE AND SCOPE VALIDATION
# ==============================================================================

function Show-Usage {
    Write-ScriptUsage -Script 'lint.ps1' -IterateWith '-Changed (or -Check)' `
        -Purpose 'run the lint checks (the CI merge gate); exits 1 if any check fails.' `
        -Options ([ordered]@{
            '-All'           = 'Every check (what CI runs); cannot be combined with another scope.'
            '-Changed'       = 'Only the checks whose inputs changed (since the base, plus uncommitted); they run repository-wide.'
            '-Base <ref>'    = 'Base reference for -Changed (default origin/main, else main).'
            '-Check <names>' = 'Only the named checks, in full; with -Changed, only the named checks whose inputs changed.'
            '-DryRun'        = 'Print which checks would run or be skipped, then exit 0 without running anything.'
            '-Help'          = 'Print this text and exit 0.'
        }) `
        -ChecksLabel 'Checks' -Checks @($checks.Keys) `
        -Examples @('-Changed', '-Check lintmark,textlint', '-Check format -Changed -DryRun', '-All')
}

if ($Help) { Show-Usage; exit 0 }

$scopeProblems = Test-ScopeArguments -Base $Base -Scopes ([ordered]@{
        All     = $All.IsPresent
        Changed = $Changed.IsPresent
        Check   = [bool]$Check
    })
if ($scopeProblems.Count -gt 0) {
    $scopeProblems | ForEach-Object { Write-Host "Error: $_" }
    Write-Host ""
    Show-Usage
    exit 1
}

$wanted = @($checks.Keys)
if ($Check) {
    $wanted = Resolve-NameList -Names $Check -Valid @($checks.Keys) -Label 'check'
    if ($null -eq $wanted) { exit 1 }
}

# ==============================================================================
# CHECK SELECTION
# A check runs when it is wanted (-All, or named by -Check) and, with -Changed, when a file
# it reads changed. When the changed files cannot be determined, every wanted check runs.
# ==============================================================================

$inputsChanged = @{}
foreach ($name in $checks.Keys) { $inputsChanged[$name] = $true }
$formatInclude = @()

if ($Changed) {
    $files = Get-ChangedFiles -Base $Base
    if ($null -eq $files) {
        Write-Host "Running all selected checks: the changed files could not be determined."
    } else {
        Write-Host "Changed files: $($files.Count)"

        # A tool manifest change can change any dotnet tool, so it runs them all
        $toolManifest = Test-AnyMatch $files '^\.config/dotnet-tools\.json$'

        # YamlLint: YAML files (including .yamllint.yaml)
        $inputsChanged.yamllint = $toolManifest -or (Test-AnyMatch $files '\.ya?ml$')

        # TextLint: the file types in the 'files' setting of .textlint.yaml (and that YAML file itself)
        $inputsChanged.textlint = $toolManifest -or (Test-AnyMatch $files '\.(md|yaml|yml|json|cs|cpp|hpp|h|txt)$')

        # LintMark: Markdown files, .lintmark.yaml, and .editorconfig (LintMark reads both)
        $inputsChanged.lintmark = $toolManifest -or (Test-AnyMatch $files '\.md$|(^|/)\.lintmark\.yaml$|(^|/)\.editorconfig$')

        # Document sets: the Markdown chapters under docs/ and the printmark.yaml project files that list them
        $inputsChanged['doc-sets'] = Test-AnyMatch $files '^docs/(.*\.md|(.*/)?printmark\.yaml)$'

        # ReqStream: the requirements tree
        $inputsChanged.reqstream = $toolManifest -or (Test-AnyMatch $files '^requirements\.yaml$|^docs/reqstream/')

        # VersionMark: its definition file
        $inputsChanged.versionmark = $toolManifest -or (Test-AnyMatch $files '^\.versionmark\.yaml$')

        # ReviewMark: its definition and the files its 'needs-review' patterns track
        $inputsChanged.reviewmark = $toolManifest -or (Test-AnyMatch $files "^\.reviewmark\.yaml$|$(Get-ReviewMarkPattern)")

        # SysML2Tools: the architecture model
        $inputsChanged.sysml2tools = $toolManifest -or (Test-AnyMatch $files '^docs/sysml2/')

        # dotnet format: the changed .cs files only, or everything when project or build configuration changed
        $formatScope = Get-DotnetFormatScope $files
        $inputsChanged.format = $formatScope.Run
        $formatInclude = $formatScope.Include

        # [PROJECT-SPECIFIC] Add input filters for repository-specific checks here.

        # Dependency licenses: the project files and everything that changes what NuGet restores
        $inputsChanged.licenses = Test-AnyMatch $files '\.(csproj|props|targets)$|(^|/)nuget\.config$|^global\.json$|(^|/)packages\.lock\.json$'

        # A change to this script or the shared module changes the selection logic itself, so every selected
        # check runs over the whole repository (no input filter could say what it affects)
        if (Test-AnyMatch $files '^(lint\.ps1|scripts/ProjectScripts\.psm1)$') {
            Write-Host "Running all selected checks over the whole repository: lint.ps1 or scripts/ProjectScripts.psm1 changed."
            foreach ($name in $checks.Keys) { $inputsChanged[$name] = $true }
            $formatInclude = @()
        }
    }
}

$run = @{}
$skipReason = @{}
foreach ($name in $checks.Keys) {
    $run[$name] = ($name -in $wanted) -and $inputsChanged[$name]
    if ($name -notin $wanted) { $skipReason[$name] = 'not selected by -Check' }
    else { $skipReason[$name] = $checks[$name].Skip }
}
if (-not $run.format) { $formatInclude = @() }

function Write-Skipped {
    param([string]$Name)
    Write-Host "Linting: $($checks[$Name].Title)... skipped ($($skipReason[$Name]))"
}

if ($DryRun) {
    foreach ($name in $checks.Keys) {
        Write-Host ("  {0,-12} {1}" -f $name, ($run[$name] ? 'run' : "skip ($($skipReason[$name]))"))
    }
    if ($formatInclude.Count -gt 0) { Write-Host "  dotnet format limited to: $($formatInclude -join ' ')" }
    Write-Host "Dry run: no check was run."
    exit 0
}

# ==============================================================================
# LINT CHECKS
# Runs the selected lint checks. Exits 1 if any check fails.
# ==============================================================================

$lintError = $false

# --- DOTNET TOOLS RESTORE ---
# Restores the local dotnet tools; required by YamlLint, TextLint, LintMark, and the compliance tools.
$skipDotnetTools = $true
if ($run.yamllint -or $run.textlint -or $run.lintmark -or $run.reqstream -or $run.versionmark -or $run.reviewmark -or $run.sysml2tools) {
    $skipDotnetTools = $false
    dotnet tool restore > $null
    if ($LASTEXITCODE -ne 0) { $lintError = $true; $skipDotnetTools = $true }
}

# --- YAML SECTION ---
# Runs YamlLint using the settings in .yamllint.yaml.
if ($run.yamllint) {
    Write-Host "Linting: YAML..."
    if (-not $skipDotnetTools) {
        dotnet yamllint .
        if ($LASTEXITCODE -ne 0) { $lintError = $true }
    }
} else {
    Write-Skipped 'yamllint'
}

# --- SPELLING SECTION ---
# Runs TextLint using the files configured in .textlint.yaml.
if ($run.textlint) {
    Write-Host "Linting: spelling..."
    if (-not $skipDotnetTools) {
        dotnet textlint
        if ($LASTEXITCODE -ne 0) { $lintError = $true }
    }
} else {
    Write-Skipped 'textlint'
}

# --- MARKDOWN SECTION ---
# Runs LintMark using the settings in .lintmark.yaml.
if ($run.lintmark) {
    Write-Host "Linting: markdown..."
    if (-not $skipDotnetTools) {
        dotnet lintmark
        if ($LASTEXITCODE -ne 0) { $lintError = $true }
    }
} else {
    Write-Skipped 'lintmark'
}

# --- DOCUMENT-SET SECTION ---
# PrintMark compiles only the files that a collection's printmark.yaml lists, so a chapter added to the folder but not
# listed is silently missing from the PDF. Every .md file below a project that declares 'printmark: 1' (outside
# generated/ folders and nested projects) must occur in the project text as a whole path token, or match one of its
# glob tokens. Other files named printmark.yaml (such as ReqStream OTS requirements) are not projects.
if ($run['doc-sets']) {
    Write-Host "Linting: document sets..."
    $sep = [System.IO.Path]::DirectorySeparatorChar
    $projects = @(Get-ChildItem docs -Recurse -File -Filter printmark.yaml -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch '[\\/]generated[\\/]' -and
            (Get-Content -LiteralPath $_.FullName -Raw) -match '(?m)^printmark:\s*["'']?1["'']?\s*(#.*)?$' })
    $bound = '[\s"''\[\],{}:]'
    foreach ($project in $projects) {
        $folder = "$($project.DirectoryName)$sep"
        $text = (Get-Content -LiteralPath $project.FullName | Where-Object { $_ -notmatch '^\s*#' } |
                ForEach-Object { $_ -replace '\s+#.*$', '' }) -join "`n"
        $globs = @([regex]::Matches($text, '[^\s"''\[\],{}:]*[*?][^\s"''\[\],{}:]*') |
                ForEach-Object { Convert-GlobToRegex ($_.Value -replace '^(\./|\$\{\.\}/)', '') })
        $nested = @($projects.DirectoryName | ForEach-Object { "$_$sep" } | Where-Object { $_ -ne $folder -and $_.StartsWith($folder) })
        foreach ($chapter in Get-ChildItem -LiteralPath $folder -Recurse -File -Filter *.md) {
            $relative = $chapter.FullName.Substring($folder.Length) -replace '\\', '/'
            if ("/$relative" -match '/generated/' -or @($nested | Where-Object { $chapter.FullName.StartsWith($_) })) { continue }
            $token = "(^|$bound)(\./|\`$\{\.\}/)?$([regex]::Escape($relative))($|$bound)"
            if ($text -notmatch $token -and -not @($globs | Where-Object { $relative -match $_ })) {
                $paths = @($chapter, $project) | ForEach-Object { [System.IO.Path]::GetRelativePath($PWD, $_.FullName) -replace '\\', '/' }
                Write-Host "document-set: $($paths[0]) is not listed in $($paths[1]), so PrintMark leaves it out of the PDF"
                $lintError = $true
            }
        }
    }
} else {
    Write-Skipped 'doc-sets'
}

# [PROJECT-SPECIFIC] Add additional lint checks here.

# --- DOTNET LINTING SECTION ---
# Runs compliance tools: reqstream, versionmark, reviewmark, sysml2tools.
if ($run.reqstream) {
    Write-Host "Linting: reqstream..."
    if (-not $skipDotnetTools) {
        dotnet reqstream --lint --enforce --requirements requirements.yaml
        if ($LASTEXITCODE -ne 0) { $lintError = $true }
    }
} else {
    Write-Skipped 'reqstream'
}

if ($run.versionmark) {
    Write-Host "Linting: versionmark..."
    if (-not $skipDotnetTools) {
        dotnet versionmark --lint
        if ($LASTEXITCODE -ne 0) { $lintError = $true }
    }
} else {
    Write-Skipped 'versionmark'
}

if ($run.reviewmark) {
    Write-Host "Linting: reviewmark..."
    if (-not $skipDotnetTools) {
        dotnet reviewmark --lint
        if ($LASTEXITCODE -ne 0) { $lintError = $true }
    }
} else {
    Write-Skipped 'reviewmark'
}

if ($run.sysml2tools) {
    Write-Host "Linting: sysml2tools..."
    if (-not $skipDotnetTools -and (Test-Path docs/sysml2)) {
        dotnet sysml2tools lint --strict-unresolved 'docs/sysml2/**/*.sysml'
        if ($LASTEXITCODE -ne 0) { $lintError = $true }
    }
} else {
    Write-Skipped 'sysml2tools'
}

# [PROJECT-SPECIFIC] Add additional dotnet tool lint checks here.
# Example:
#   if (-not $skipDotnetTools) {
#       dotnet custom-tool --lint
#       if ($LASTEXITCODE -ne 0) { $lintError = $true }
#   }

# --- DOTNET FORMATTING SECTION ---
# Verifies C# code formatting matches .editorconfig rules.
if ($run.format) {
    if ($formatInclude.Count -gt 0) {
        Write-Host "Linting: dotnet format ($($formatInclude.Count) changed C# files)..."
    } else {
        Write-Host "Linting: dotnet format..."
    }
    $skipDotnetFormat = $false
    dotnet restore > $null
    if ($LASTEXITCODE -ne 0) { $lintError = $true; $skipDotnetFormat = $true }

    if (-not $skipDotnetFormat) {
        $formatArgs = @('--verify-no-changes', '--no-restore')
        if ($formatInclude.Count -gt 0) { $formatArgs += @('--include') + $formatInclude }
        dotnet format @formatArgs
        if ($LASTEXITCODE -ne 0) { $lintError = $true }
    }
} else {
    Write-Skipped 'format'
}

# [PROJECT-SPECIFIC] Add additional format verification checks here.
# The fuzz harness is outside the solution, so the solution-wide dotnet format above never sees it. It is verified
# here, always as a whole (it is small), restored for the one framework that it targets.
if ($run.format) {
    Write-Host "Linting: dotnet format (fuzz harness)..."
    $fuzzProject = 'fuzz/DemaConsulting.SbomMark.Fuzz/DemaConsulting.SbomMark.Fuzz.csproj'
    dotnet restore $fuzzProject -p:TargetFrameworks=net10.0 > $null
    if ($LASTEXITCODE -ne 0) {
        $lintError = $true
    } else {
        dotnet format $fuzzProject --verify-no-changes --no-restore
        if ($LASTEXITCODE -ne 0) { $lintError = $true }
    }
}
# Example (clang-format check for C/C++):
#   Get-ChildItem -Recurse -Include "*.cpp","*.hpp","*.h" | ForEach-Object {
#       $result = clang-format --dry-run --Werror $_.FullName 2>&1
#       if ($LASTEXITCODE -ne 0) { Write-Output $result; $lintError = $true }
#   }

# ==============================================================================
# [PROJECT-SPECIFIC] DEPENDENCY LICENSES
# Checks the license metadata (the nuspec of each restored package) against an allow-list and writes the evidence log
# artifacts/licenses/dependency-licenses.log, which FileAssert (tag 'licenses') checks in CI.
#
# - Shipped closure: every package that the shipped projects (the core library, the tool and the MSBuild extension)
#   bring to their consumers, per target framework: the direct package references that are not PrivateAssets="all"
#   (build-only analyzers and tools are excluded) and the packages of referenced projects, with all their transitive
#   dependencies. Packages referenced with ExcludeAssets="runtime" stay in, to err on the safe side. A package passes
#   only with a license expression of allow-listed identifiers, or, for old packages without a license element, a
#   reviewed license URL. A license file, any other expression, an unknown URL or no license is rejected.
# - Every project (src and test, fixtures excluded): a package with a license file (custom license terms, such as an
#   end-user license agreement) is rejected unless it is a reviewed build-only exception.
# - Negative controls: an end-user license agreement package and a GPL package, held in memory, must be rejected on
#   every run; if a control is accepted, the check itself is broken and fails.
#
# requireLicenseAcceptance is logged but is no criterion: many MIT-licensed Microsoft packages set it.
# ==============================================================================

# Shipped projects whose runtime dependency closure must be allow-listed
$LicenseShippedProjects = @(
    'src/DemaConsulting.SbomMark/DemaConsulting.SbomMark.csproj'
    'src/DemaConsulting.SbomMark.Tool/DemaConsulting.SbomMark.Tool.csproj'
    'src/DemaConsulting.SbomMark.MSBuild/DemaConsulting.SbomMark.MSBuild.csproj'
)

# SPDX license identifiers allowed in the shipped closure
$LicenseAllowedIds = @('MIT', 'Apache-2.0', 'BSD-2-Clause', 'BSD-3-Clause')

# Reviewed license URLs of old Microsoft packages that predate the license element, with the license they name
$LicenseReviewedUrls = @{
    'http://go.microsoft.com/fwlink/?LinkId=329770'              = 'MICROSOFT .NET LIBRARY License'
    'https://github.com/dotnet/standard/blob/master/LICENSE.TXT' = 'MIT (dotnet/standard)'
    'https://github.com/dotnet/corefx/blob/master/LICENSE.TXT'   = 'MIT (dotnet/corefx)'
    'https://github.com/Microsoft/dotnet/blob/master/LICENSE'    = 'MIT (Microsoft/dotnet)'
}

# Reviewed packages with a license file; each is build-only and never ships
$LicenseFileExceptions = @{
    'SonarAnalyzer.CSharp' = 'SonarSource license, build-only analyzer'
}

# Reads the license metadata of a nuspec document
function Get-NuspecLicense {
    param([xml]$Nuspec)
    $metadata = $Nuspec.package.metadata
    $info = @{
        Id      = [string]$metadata.id
        Version = [string]$metadata.version
        Kind    = 'none'
        Value   = ''
        Rla     = ([string]$metadata.requireLicenseAcceptance) -eq 'true'
    }
    $license = $metadata.license
    if ($null -ne $license) {
        if ($license -is [string]) {
            $info.Kind = 'expression'
            $info.Value = $license.Trim()
        } else {
            $info.Kind = [string]$license.type
            $info.Value = ([string]$license.InnerText).Trim()
        }
    } elseif (-not [string]::IsNullOrWhiteSpace([string]$metadata.licenseUrl)) {
        $info.Kind = 'url'
        $info.Value = ([string]$metadata.licenseUrl).Trim()
    }
    return $info
}

# Describes license metadata for the log
function Format-License {
    param($Info)
    $text = switch ($Info.Kind) {
        'expression' { "license expression '$($Info.Value)'" }
        'file' { "license file '$($Info.Value)'" }
        'url' { "license URL '$($Info.Value)'" }
        'none' { 'no license' }
        default { "license of type '$($Info.Kind)' '$($Info.Value)'" }
    }
    if ($Info.Rla) { $text += ' (requireLicenseAcceptance)' }
    return $text
}

# Decides whether a package may be in the shipped closure; returns the reason when it may not be, else $null
function Test-ShippedLicense {
    param($Info)
    switch ($Info.Kind) {
        'expression' {
            $tokens = @($Info.Value -split '[\s()]+' | Where-Object { $_ })
            if ($tokens.Count -eq 0) { return 'empty license expression' }
            foreach ($token in $tokens) {
                if ($token -in @('AND', 'OR')) { continue }
                if ($token -cnotin $LicenseAllowedIds) { return "'$token' is not an allow-listed license" }
            }
            return $null
        }
        'url' {
            if ($LicenseReviewedUrls.ContainsKey($Info.Value)) { return $null }
            return 'license URL not reviewed'
        }
        'file' { return 'license file (custom license terms)' }
        default { return 'no allow-listed license' }
    }
}

# Decides whether a package may be used by any project; returns the reason when it may not be, else $null
function Test-AnyProjectLicense {
    param($Info)
    if ($Info.Kind -eq 'file' -and -not $LicenseFileExceptions.ContainsKey($Info.Id)) {
        return 'license file (custom license terms) outside the reviewed build-only exceptions'
    }
    return $null
}

# Reads the license metadata of a restored package from its nuspec in the package folder
function Read-PackageLicense {
    param($Assets, [string]$Key, [hashtable]$Cache)
    if ($Cache.ContainsKey($Key)) { return $Cache[$Key] }
    $library = $Assets.libraries[$Key]
    $nuspecFile = @($library.files | Where-Object { $_ -like '*.nuspec' })[0]
    $info = $null
    if ($library -and $nuspecFile) {
        # Search every package folder (the global folder and any fallback folders) for the restored nuspec
        foreach ($folder in @($Assets.packageFolders.Keys)) {
            $path = Join-Path (Join-Path $folder $library.path) $nuspecFile
            if (Test-Path $path) {
                $info = Get-NuspecLicense ([xml](Get-Content -Raw $path))
                break
            }
        }
    }
    if ($null -eq $info) {
        $parts = $Key -split '/'
        $info = @{ Id = $parts[0]; Version = $parts[1]; Kind = 'none'; Value = 'nuspec not found'; Rla = $false }
    }
    $Cache[$Key] = $info
    return $info
}

if ($run.licenses) {
    Write-Host "Linting: dependency licenses..."
    $licenseLog = [System.Collections.Generic.List[string]]::new()
    $licenseChecked = 0
    $licenseRejected = 0
    $licenseControlsOk = $true

    # Negative controls: the shape of an end-user license agreement package (the json-everything OSMF EULA of
    # JsonSchema.Net 9.3.0) and a GPL package must both be rejected by the rules below
    $controls = @(
        @{
            Name   = 'end-user license agreement package'
            Rules  = @('shipped', 'any')
            Nuspec = '<package><metadata><id>JsonSchema.Net</id><version>9.3.0</version>' +
                '<requireLicenseAcceptance>true</requireLicenseAcceptance>' +
                '<license type="file">OSMFEULA.txt</license></metadata></package>'
        }
        @{
            Name   = 'GPL package'
            Rules  = @('shipped')
            Nuspec = '<package><metadata><id>Sample.Gpl</id><version>1.0.0</version>' +
                '<license type="expression">GPL-3.0-only</license></metadata></package>'
        }
    )
    foreach ($control in $controls) {
        $info = Get-NuspecLicense ([xml]$control.Nuspec)
        foreach ($rule in $control.Rules) {
            $reason = ($rule -eq 'shipped') ? (Test-ShippedLicense $info) : (Test-AnyProjectLicense $info)
            $label = ($rule -eq 'shipped') ? 'shipped-closure rule' : 'any-project rule'
            if ($reason) {
                $licenseLog.Add("Negative control rejected: $($control.Name) $($info.Id) $($info.Version), $(Format-License $info), by the ${label}: $reason")
            } else {
                $licenseLog.Add("Negative control ACCEPTED: $($control.Name) $($info.Id) $($info.Version), $(Format-License $info), by the $label")
                $licenseControlsOk = $false
            }
        }
    }

    dotnet restore > $null
    if ($LASTEXITCODE -ne 0) {
        $licenseLog.Add('Restore failed: the dependency licenses could not be checked')
        $licenseControlsOk = $false
    } else {
        $nuspecCache = @{}

        # Shipped closure, per shipped project and target framework
        foreach ($project in $LicenseShippedProjects) {
            $assetsPath = Join-Path (Split-Path $project -Parent) 'obj/project.assets.json'
            if (-not (Test-Path $assetsPath)) {
                $licenseLog.Add("REJECT $project (assets file $assetsPath not found)")
                $licenseRejected++
                continue
            }
            $assets = Get-Content -Raw $assetsPath | ConvertFrom-Json -AsHashtable
            if ($assets.version -ne 4) {
                $licenseLog.Add("REJECT $project (assets file version $($assets.version) is not supported)")
                $licenseRejected++
                continue
            }
            foreach ($alias in $assets.project.frameworks.Keys) {
                $target = $assets.targets[$alias]
                if ($null -eq $target) {
                    $licenseLog.Add("REJECT $project $alias (no restore target)")
                    $licenseRejected++
                    continue
                }

                # Roots: direct package references that flow to consumers, and the packages of referenced projects
                $pending = [System.Collections.Generic.Queue[string]]::new()
                $direct = $assets.project.frameworks[$alias].dependencies
                foreach ($name in @($direct.Keys | Where-Object { $_ })) {
                    $dependency = $direct[$name]
                    if ($dependency.target -eq 'Package' -and $dependency.suppressParent -ne 'All') { $pending.Enqueue($name) }
                }
                foreach ($key in @($target.Keys)) {
                    if ($target[$key].type -eq 'project' -and $target[$key].dependencies) {
                        foreach ($name in @($target[$key].dependencies.Keys)) { $pending.Enqueue($name) }
                    }
                }

                # Walk the transitive dependencies of the resolved packages
                $seen = @{}
                while ($pending.Count -gt 0) {
                    $name = $pending.Dequeue()
                    $key = @($target.Keys | Where-Object { ($_ -split '/')[0] -eq $name -and $target[$_].type -eq 'package' })[0]
                    if (-not $key) {
                        $licenseLog.Add("REJECT $project $alias $name (dependency not resolved)")
                        $licenseRejected++
                        continue
                    }
                    if ($seen.ContainsKey($key)) { continue }
                    $seen[$key] = $true
                    if ($target[$key].dependencies) {
                        foreach ($next in @($target[$key].dependencies.Keys)) { $pending.Enqueue($next) }
                    }

                    $info = Read-PackageLicense $assets $key $nuspecCache
                    $reason = Test-ShippedLicense $info
                    $licenseChecked++
                    $version = ($key -split '/')[1]
                    if ($reason) {
                        $licenseLog.Add("REJECT $project $alias $($info.Id) $version $(Format-License $info): $reason")
                        $licenseRejected++
                    } else {
                        $licenseLog.Add("PASS $project $alias $($info.Id) $version $(Format-License $info)")
                    }
                }
            }
        }

        # Every project: no license-file package outside the reviewed build-only exceptions
        $allProjects = Get-ChildItem -Path src, test -Recurse -Filter *.csproj -File |
            Where-Object { $_.FullName -notmatch '[\\/](Fixtures|bin|obj)[\\/]' } |
            ForEach-Object { [System.IO.Path]::GetRelativePath((Get-Location).Path, $_.FullName) -replace '\\', '/' } |
            Sort-Object
        foreach ($project in $allProjects) {
            $assetsPath = Join-Path (Split-Path $project -Parent) 'obj/project.assets.json'
            if (-not (Test-Path $assetsPath)) {
                $licenseLog.Add("REJECT $project (assets file $assetsPath not found)")
                $licenseRejected++
                continue
            }
            $assets = Get-Content -Raw $assetsPath | ConvertFrom-Json -AsHashtable
            $projectCache = @{}
            foreach ($key in @($assets.libraries.Keys | Sort-Object)) {
                if ($assets.libraries[$key].type -ne 'package') { continue }
                $info = Read-PackageLicense $assets $key $projectCache
                $reason = Test-AnyProjectLicense $info
                $licenseChecked++
                $version = ($key -split '/')[1]
                if ($reason) {
                    $licenseLog.Add("REJECT $project (any) $($info.Id) $version $(Format-License $info): $reason")
                    $licenseRejected++
                } elseif ($info.Kind -eq 'file') {
                    $licenseLog.Add("EXCEPTION $project (any) $($info.Id) $version $(Format-License $info): $($LicenseFileExceptions[$info.Id])")
                }
            }
        }
    }

    $licenseLog.Add("Summary: $licenseChecked packages checked, rejected: $licenseRejected")
    New-Item -ItemType Directory -Force -Path artifacts/licenses > $null
    $licenseLog | Set-Content -Path artifacts/licenses/dependency-licenses.log -Encoding utf8
    $licenseLog | Where-Object { $_ -match '^(REJECT|Negative control ACCEPTED|Restore failed)' } | ForEach-Object { Write-Host $_ }
    Write-Host "Summary: $licenseChecked packages checked, rejected: $licenseRejected (log: artifacts/licenses/dependency-licenses.log)"
    if ($licenseRejected -gt 0 -or -not $licenseControlsOk) { $lintError = $true }
} else {
    Write-Skipped 'licenses'
}

exit ($lintError ? 1 : 0)
