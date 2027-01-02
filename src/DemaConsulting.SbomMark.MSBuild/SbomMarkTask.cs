// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace DemaConsulting.SbomMark.MSBuild;

/// <summary>
///     MSBuild task that generates the SBOMs of one produced package and embeds them into it, by running the bundled
///     SbomMark tool out of process: <c>dotnet SbomMark.Tool.dll generate --embed</c>.
/// </summary>
/// <remarks>
///     The tool runs in its own process because loading System.Text.Json and its dependencies into the .NET
///     Framework MSBuild of Visual Studio is the version conflict to avoid (decisions D47 and D52). The tool prints its
///     diagnostics in the MSBuild canonical format, which this task logs as warnings and errors with their SBM codes.
///     Canceling the build ends the tool process; the tool's atomic embedding leaves the package intact either way
///     (decision D19).
/// </remarks>
public sealed class SbomMarkTask : ToolTask
{
    /// <summary>
    ///     The prefix of the lines that the tool prints for an error that it did not give a code.
    /// </summary>
    private const string ToolErrorPrefix = "Error:";

    /// <summary>
    ///     The prefix of the codes of conformance findings, which <c>TreatWarningsAsErrors</c> does not promote.
    /// </summary>
    private const string ConformanceCodePrefix = "SBM7";

    /// <summary>
    ///     The oldest major version of the .NET runtime that runs the tool (the tool targets net10.0 and rolls forward).
    /// </summary>
    internal const int RequiredRuntimeMajor = 10;

    /// <summary>
    ///     How long the host may take to list its runtimes, in milliseconds.
    /// </summary>
    private const int RuntimeListTimeoutMilliseconds = 30_000;

    /// <summary>
    ///     The start of the line that the tool prints for each file that it writes.
    /// </summary>
    private const string WroteLinePrefix = "Wrote ";


    /// <summary>
    ///     A line of the output of <c>dotnet --list-runtimes</c> that names a <c>Microsoft.NETCore.App</c> runtime.
    /// </summary>
    private static readonly Regex RuntimeLine = new(
        @"^Microsoft\.NETCore\.App (?<major>\d+)\.",
        RegexOptions.CultureInvariant | RegexOptions.Multiline | RegexOptions.Compiled,
        TimeSpan.FromSeconds(1));

    /// <summary>
    ///     A warning line of the tool in the MSBuild canonical format, split around the word <c>warning</c>.
    /// </summary>
    private static readonly Regex ToolWarningLine = new(
        @"^(?<before>.*?:\s*)warning(?<after>\s+(?<code>SBM\d{4})\s*:.*)$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromSeconds(1));

    /// <summary>
    ///     Gets whether the tool printed a line in the current run, which only a process that started can do.
    /// </summary>
    internal bool OutputSeen { get; private set; }

    /// <summary>
    ///     Gets or sets the path of the tool assembly, <c>DemaConsulting.SbomMark.Tool.dll</c>.
    /// </summary>
    [Required]
    public string ToolDllPath { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the path of the package to generate the SBOMs for and embed them into. Exactly one of
    ///     <see cref="Package"/>, <see cref="Msi"/> and <see cref="PayloadFolder"/> is set.
    /// </summary>
    public string? Package { get; set; }

    /// <summary>
    ///     Gets or sets the path of the built <c>.msi</c> to write the SBOMs for from its administrative image, or empty.
    /// </summary>
    public string? Msi { get; set; }

    /// <summary>
    ///     Gets or sets the payload folder to describe as it is: the output folder of a project, or, with
    ///     <see cref="InstallerPayload"/>, the payload that is bound into an installer that is not built yet, to write
    ///     the SBOMs that the installer carries (they describe the payload, SBM3023), or empty.
    /// </summary>
    public string? PayloadFolder { get; set; }

    /// <summary>
    ///     Gets or sets whether the <see cref="PayloadFolder"/> is the payload of an installer that is not built yet
    ///     (<c>--msi-payload</c>); the default is <see langword="false"/>, which describes the folder as the output of a
    ///     project.
    /// </summary>
    public bool InstallerPayload { get; set; }

    /// <summary>
    ///     Gets or sets the <c>packages.config</c> files that list the packages that the output was built with; each is
    ///     passed as <c>--packages-config</c>.
    /// </summary>
    public ITaskItem[] PackagesConfig { get; set; } = [];

    /// <summary>
    ///     Gets or sets the folder that holds the installed packages of the <see cref="PackagesConfig"/> files, or empty
    ///     to let the tool find it.
    /// </summary>
    public string? PackagesDirectory { get; set; }

    /// <summary>
    ///     Gets or sets the payload folder that describes an <see cref="Msi"/> when no administrative image can be made
    ///     (fallback evidence), or empty.
    /// </summary>
    public string? FallbackFolder { get; set; }

    /// <summary>
    ///     Gets or sets the name of the subject of an installer SBOM; required with <see cref="Msi"/> and
    ///     <see cref="PayloadFolder"/>.
    /// </summary>
    public string? SubjectName { get; set; }

    /// <summary>
    ///     Gets or sets the version of the subject of an installer SBOM; required with <see cref="Msi"/> and
    ///     <see cref="PayloadFolder"/>.
    /// </summary>
    public string? SubjectVersion { get; set; }

    /// <summary>
    ///     Gets or sets the path of the settings file that <see cref="SbomMarkWriteSettings"/> wrote.
    /// </summary>
    [Required]
    public string SettingsFile { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the path of the <c>project.assets.json</c> of the project: the package that is embedded into, or
    ///     the project that the <see cref="PayloadFolder"/> or the <see cref="Msi"/> was built from.
    /// </summary>
    public string? AssetsFile { get; set; }

    /// <summary>
    ///     Gets or sets the target frameworks that the assets file is bound to, separated by semicolons; empty for a
    ///     folder or an installer binds the only target of the file.
    /// </summary>
    public string? TargetFrameworks { get; set; }

    /// <summary>
    ///     Gets or sets the runtime identifier that the assets file is bound to for this package, or empty.
    /// </summary>
    public string? RuntimeIdentifier { get; set; }

    /// <summary>
    ///     Gets or sets the additional assets files; each carries <c>TargetFramework</c> and optionally
    ///     <c>RuntimeIdentifier</c> and <c>Bundled</c> (<c>true</c> for the restore data of a project whose output the
    ///     package bundles) metadata.
    /// </summary>
    public ITaskItem[] ExtraAssets { get; set; } = [];

    /// <summary>
    ///     Gets or sets the folder that receives byte copies of the embedded SBOMs, or empty.
    /// </summary>
    public string? SidecarDirectory { get; set; }

    /// <summary>
    ///     Gets or sets the file that receives the Markdown dependency report, or empty.
    /// </summary>
    public string? ReportFile { get; set; }

    /// <summary>
    ///     Gets or sets the file that receives the third-party notices, or empty.
    /// </summary>
    public string? NoticesFile { get; set; }

    /// <summary>
    ///     Gets or sets the path of the <c>dotnet</c> host, or empty to find it.
    /// </summary>
    public string? DotNetHostPath { get; set; }

    /// <summary>
    ///     Gets or sets the <c>TreatWarningsAsErrors</c> property of the project. MSBuild applies only
    ///     <c>WarningsAsErrors</c>, <c>MSBuildWarningsAsErrors</c> and <c>NoWarn</c> to the warnings of a task, so the
    ///     task makes the generation and packaging warnings that the tool prints (<c>SBM1xxx</c> to <c>SBM6xxx</c>) errors
    ///     itself when this is <see langword="true"/>; conformance findings (<c>SBM7xxx</c>) are not promoted.
    /// </summary>
    public bool TreatWarningsAsErrors { get; set; }

    /// <summary>
    ///     Gets or sets the <c>WarningsNotAsErrors</c> property of the project: the codes, separated by semicolons or
    ///     commas, that stay warnings although <see cref="TreatWarningsAsErrors"/> is set.
    /// </summary>
    public string? WarningsNotAsErrors { get; set; }

    /// <summary>
    ///     Gets or sets the <c>NoWarn</c> property of the project: the codes that are not promoted to errors, because
    ///     MSBuild turns them into messages.
    /// </summary>
    public string? NoWarn { get; set; }

    /// <summary>
    ///     Gets or sets whether a failed run deletes the package and its symbol package (decision D51), so that no package
    ///     without its SBOMs stays in the output folder; a signed package is kept. The targets set it unless the project
    ///     sets <c>SbomMarkKeepPackageOnError</c>. The default is <see langword="false"/>.
    /// </summary>
    public bool DeletePackageOnFailure { get; set; }

    /// <summary>
    ///     Gets the files that the tool reported writing in the run, one for each <c>Wrote {path}</c> line, as the tool
    ///     prints them. With <c>SbomMarkOutputName</c> only the tool knows the names of the sidecar files (decision D79),
    ///     so the targets keep this list as the outputs of the incremental build.
    /// </summary>
    [Output]
    public ITaskItem[] WrittenFiles { get; private set; } = [];

    /// <summary>
    ///     Gets or sets the function that reads an environment variable; the tests replace it.
    /// </summary>
    internal Func<string, string?> GetEnvironmentVariable { get; set; } = Environment.GetEnvironmentVariable;

    /// <inheritdoc />
    protected override string ToolName => Path.DirectorySeparatorChar == '\\' ? "dotnet.exe" : "dotnet";

    /// <inheritdoc />
    protected override MessageImportance StandardOutputLoggingImportance => MessageImportance.Normal;

    /// <inheritdoc />
    protected override MessageImportance StandardErrorLoggingImportance => MessageImportance.Normal;

    /// <summary>
    ///     Runs the tool, or reports that the input is wrong (SBM5005) or that the <c>dotnet</c> host was not found
    ///     (SBM5004).
    /// </summary>
    /// <param name="toolRan"><see langword="true"/> when the tool was started, so that generation really ran.</param>
    /// <returns><see langword="true"/> when the tool succeeded.</returns>
    private bool RunTool(out bool toolRan)
    {
        toolRan = false;
        var inputs = new[] { Package, Msi, PayloadFolder }.Count(input => !string.IsNullOrWhiteSpace(input));
        if (inputs != 1)
        {
            Log.LogError(
                null,
                "SBM5005",
                null,
                null,
                0,
                0,
                0,
                0,
                "The SbomMark task needs exactly one of Package, Msi and PayloadFolder.");
            return false;
        }

        var host = ResolveHost();
        if (host == null)
        {
            Log.LogError(
                null,
                "SBM5004",
                null,
                null,
                0,
                0,
                0,
                0,
                "The dotnet host that runs the SbomMark tool was not found. Install the .NET 10 runtime or set DOTNET_HOST_PATH.");
            return false;
        }

        // A host without a .NET 10 runtime would start the tool and fail with an unspecific error of the host
        var runtimes = ListRuntimeMajors(host);
        if (runtimes != null && !runtimes.Any(major => major >= RequiredRuntimeMajor))
        {
            Log.LogError(
                null,
                "SBM5004",
                null,
                null,
                0,
                0,
                0,
                0,
                "The dotnet host '{0}' has no .NET {1} or later runtime (installed Microsoft.NETCore.App major versions: {2}), which the SbomMark tool needs. Install the .NET {1} runtime, or set DOTNET_HOST_PATH or DOTNET_ROOT to a .NET installation that has it.",
                host,
                RequiredRuntimeMajor,
                runtimes.Count == 0 ? "none" : string.Join(", ", runtimes.Distinct().OrderBy(major => major)));
            return false;
        }

        // A promoted warning is an error although the tool succeeded, so it must fail the task
        OutputSeen = false;
        WrittenFiles = [];
        var succeeded = base.Execute() && !Log.HasLoggedErrors;

        // MSBuild reports exit code -1 when it could not start the process (MSB6003); a process that ran has printed a
        // line or has its own exit code, so only a launch failure leaves both unset
        toolRan = OutputSeen || ExitCode != -1;
        return succeeded;
    }

    /// <summary>
    ///     Runs the tool and, when generation ran and failed and <see cref="DeletePackageOnFailure"/> is set, deletes the
    ///     package. A failure before the tool started (a wrong input, a missing host) has not touched the package, which
    ///     stays.
    /// </summary>
    /// <returns><see langword="true"/> when the tool succeeded.</returns>
    public override bool Execute()
    {
        var succeeded = RunTool(out var toolRan);
        if (!succeeded && toolRan && DeletePackageOnFailure)
        {
            DeleteFailedPackage();
        }

        return succeeded;
    }

    /// <summary>
    ///     Deletes the package that the pack produced and its symbol package after a failure, so that no package without
    ///     the SBOMs that the build promised stays in the output folder (decision D51). A signed package is kept: it is a
    ///     finished artifact, and the failure (SBM5007) is that SbomMark refused to change it.
    /// </summary>
    private void DeleteFailedPackage()
    {
        if (string.IsNullOrWhiteSpace(Package) || !File.Exists(Package) || IsSigned(Package!))
        {
            return;
        }

        try
        {
            var stem = Package!.Substring(0, Package.Length - Path.GetExtension(Package).Length);
            foreach (var path in new[] { Package, stem + ".snupkg", stem + ".symbols.nupkg" }.Where(File.Exists))
            {
                File.Delete(path);
            }

            Log.LogMessage(
                MessageImportance.High,
                "SbomMark failed: the package {0} was deleted from the pack output so that it is not published without its SBOMs. Set SbomMarkKeepPackageOnError to true to keep it.",
                Package);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.LogMessage(MessageImportance.High, "SbomMark failed and the package {0} could not be deleted: {1}", Package, ex.Message);
        }
    }

    /// <summary>
    ///     Checks whether a package carries a NuGet signature.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <returns><see langword="true"/> when the package has the signature entry; a file that is not a package is not signed.</returns>
    private static bool IsSigned(string package)
    {
        try
        {
            using var archive = System.IO.Compression.ZipFile.OpenRead(package);
            return archive.Entries.Any(entry => string.Equals(entry.FullName, ".signature.p7s", StringComparison.Ordinal));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Builds the command line that the tool receives after the tool assembly.
    /// </summary>
    /// <returns>The arguments, one per element, before quoting.</returns>
    internal IReadOnlyList<string> BuildToolArguments()
    {
        var arguments = new List<string>();
        if (!string.IsNullOrWhiteSpace(Msi))
        {
            arguments.AddRange(["generate", "--msi", Escape(Msi!)]);
            AddOption(arguments, "--fallback-folder", FallbackFolder);
            AddInstallerSubject(arguments);
            arguments.Add("--msbuild-diagnostics");
        }
        else if (!string.IsNullOrWhiteSpace(PayloadFolder))
        {
            arguments.AddRange(["generate", "--folder", Escape(PayloadFolder!)]);
            if (InstallerPayload)
            {
                arguments.Add("--msi-payload");
            }

            AddInstallerSubject(arguments);
            arguments.Add("--msbuild-diagnostics");
        }
        else
        {
            arguments.AddRange(["generate", "--nupkg", Escape(Package ?? string.Empty), "--embed", "--msbuild-diagnostics"]);
        }

        // The restore graph of a package, and of the project that a folder or an installer was built from (decision D45)
        AddAssets(arguments, AssetsFile, TargetFrameworks, RuntimeIdentifier);
        foreach (var item in ExtraAssets)
        {
            // The full path, so that the tool (which runs in the working folder of the build process, not of the project)
            // finds a file that the project named relative to itself
            AddAssets(
                arguments,
                item.GetMetadata("FullPath") is { Length: > 0 } fullPath ? fullPath : item.ItemSpec,
                item.GetMetadata("TargetFramework"),
                item.GetMetadata("RuntimeIdentifier"),
                string.Equals(item.GetMetadata("Bundled"), "true", StringComparison.OrdinalIgnoreCase));
        }

        foreach (var item in PackagesConfig)
        {
            AddOption(arguments, "--packages-config", item.GetMetadata("FullPath") is { Length: > 0 } fullPath ? fullPath : item.ItemSpec);
        }

        AddOption(arguments, "--packages-dir", PackagesDirectory);
        AddOption(arguments, "--output", SidecarDirectory);
        AddOption(arguments, "--report-file", ReportFile);
        AddOption(arguments, "--notices-file", NoticesFile);
        arguments.Add("@" + SettingsFile);

        // The values that a response file cannot carry follow it (a value that starts with #, or holds a line break)
        arguments.AddRange(ReadLiteralArguments());
        return arguments;
    }

    /// <summary>
    ///     Reads the arguments that the settings file asks for on the command line.
    /// </summary>
    /// <returns>The arguments; empty when the settings file is not there.</returns>
    private IReadOnlyList<string> ReadLiteralArguments()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(SettingsFile) || !File.Exists(SettingsFile))
            {
                return [];
            }

            // The pairs are an option and its value; the value is escaped like every other argument, because the tool
            // expands an argument that starts with @ on the command line too
            return [.. SbomMarkWriteSettings.ReadLiteralArguments(File.ReadAllText(SettingsFile, System.Text.Encoding.UTF8))
                .Select((argument, index) => index % 2 == 1 ? Escape(argument) : argument)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The tool reports the settings file that it cannot read
            return [];
        }
    }

    /// <summary>
    ///     Escapes an argument that the tool would read as a response file (see
    ///     <see cref="SbomMarkWriteSettings.EscapeResponseValue"/>).
    /// </summary>
    /// <param name="argument">The argument.</param>
    /// <returns>The argument as the tool must receive it.</returns>
    private static string Escape(string argument) => SbomMarkWriteSettings.EscapeResponseValue(argument);

    /// <inheritdoc />
    protected override string GenerateFullPathToTool() => ResolveHost() ?? ToolName;

    /// <inheritdoc />
    protected override string GenerateCommandLineCommands() => CreateCommandLine();

    /// <summary>
    ///     Builds the command line that follows the <c>dotnet</c> host: the quoted tool assembly and the arguments.
    /// </summary>
    /// <returns>The command line.</returns>
    internal string CreateCommandLine()
    {
        var builder = new CommandLineBuilder();
        builder.AppendFileNameIfNotNull(ToolDllPath);
        foreach (var argument in BuildToolArguments())
        {
            builder.AppendTextUnquoted(" ");
            builder.AppendTextUnquoted(Quote(argument));
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    protected override void LogEventsFromTextOutput(string singleLine, MessageImportance messageImportance) =>
        RelayToolLine(singleLine, messageImportance);

    /// <summary>
    ///     Logs one output line of the tool: an error without a code as SBM5005, any other line as MSBuild parses it, so
    ///     that the SBM code reaches the log and the warning-control properties of the project apply.
    /// </summary>
    /// <param name="singleLine">The output line.</param>
    /// <param name="messageImportance">The importance of a line that is a plain message.</param>
    internal void RelayToolLine(string singleLine, MessageImportance messageImportance)
    {
        OutputSeen = true;
        if (singleLine.StartsWith(WroteLinePrefix, StringComparison.Ordinal))
        {
            // The path is everything after the fixed prefix: only the line terminator is removed, because a literal output
            // name can end in white space, and a trimmed path would name a file other than the one that was written
            var written = singleLine.Substring(WroteLinePrefix.Length).TrimEnd('\r', '\n');
            if (written.Length > 0)
            {
                WrittenFiles = [.. WrittenFiles, new TaskItem(written)];
            }
        }

        if (!TryLogToolError(singleLine))
        {
            // With TreatWarningsAsErrors the warning is logged as an error
            base.LogEventsFromTextOutput(PromoteWarning(singleLine), messageImportance);
        }
    }

    /// <summary>
    ///     Decides whether a warning code is logged as an error: when <c>TreatWarningsAsErrors</c> is set, the code is a
    ///     generation or packaging code (<c>SBM1xxx</c> to <c>SBM6xxx</c>: a real problem with the SBOM), and it is
    ///     neither in <c>WarningsNotAsErrors</c> nor in <c>NoWarn</c>. A conformance finding (<c>SBM7xxx</c>) is a
    ///     judgment of the SBOM against a profile, which the profile setting and <c>sbommark check --fail-on</c> gate, so
    ///     <c>TreatWarningsAsErrors</c> never promotes it. The other properties (<c>WarningsAsErrors</c>,
    ///     <c>MSBuildTreatWarningsAsErrors</c>, <c>-warnaserror</c>) are applied by MSBuild itself, also to
    ///     conformance findings.
    /// </summary>
    /// <param name="code">The diagnostic code, such as <c>SBM3004</c>.</param>
    /// <param name="treatWarningsAsErrors">The value of <c>TreatWarningsAsErrors</c>.</param>
    /// <param name="warningsNotAsErrors">The value of <c>WarningsNotAsErrors</c>, or null.</param>
    /// <param name="noWarn">The value of <c>NoWarn</c>, or null.</param>
    /// <returns><see langword="true"/> when the warning must be logged as an error.</returns>
    internal static bool IsPromotedToError(string code, bool treatWarningsAsErrors, string? warningsNotAsErrors, string? noWarn) =>
        treatWarningsAsErrors &&
        !code.StartsWith(ConformanceCodePrefix, StringComparison.OrdinalIgnoreCase) &&
        !InList(warningsNotAsErrors, code) &&
        !InList(noWarn, code);

    /// <summary>
    ///     Turns a warning line of the tool into the same line as an error when the project asks for it.
    /// </summary>
    /// <param name="line">The output line.</param>
    /// <returns>The line that is logged: an error line for a promoted SBM warning, else the line as it is.</returns>
    internal string PromoteWarning(string line)
    {
        var match = ToolWarningLine.Match(line);
        return match.Success && IsPromotedToError(match.Groups["code"].Value, TreatWarningsAsErrors, WarningsNotAsErrors, NoWarn)
            ? match.Groups["before"].Value + "error" + match.Groups["after"].Value
            : line;
    }

    /// <summary>
    ///     Tells whether a list of codes, separated by semicolons, commas or white space, holds a code, in any letter
    ///     case.
    /// </summary>
    /// <param name="list">The list, or null.</param>
    /// <param name="code">The code.</param>
    /// <returns><see langword="true"/> when the code is in the list.</returns>
    private static bool InList(string? list, string code) =>
        (list ?? string.Empty).Split([';', ',', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Any(entry => string.Equals(entry, code, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     Logs a line that the tool printed for an error that it gave no code, such as a bad argument or a file
    ///     problem, as the error SBM5005.
    /// </summary>
    /// <param name="line">The output line.</param>
    /// <returns><see langword="true"/> when the line was such an error and was logged.</returns>
    internal bool TryLogToolError(string line)
    {
        if (!line.StartsWith(ToolErrorPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        Log.LogError(null, "SBM5005", null, null, 0, 0, 0, 0, line.Substring(ToolErrorPrefix.Length).Trim());
        return true;
    }

    /// <inheritdoc />
    protected override bool HandleTaskExecutionErrors() => ReportToolFailure();

    /// <summary>
    ///     Reports that the tool failed, unless the errors that it printed are in the log already.
    /// </summary>
    /// <returns>Always <see langword="false"/>, the result of a failed task.</returns>
    internal bool ReportToolFailure()
    {
        if (!Log.HasLoggedErrors)
        {
            Log.LogError(null, "SBM5005", null, Msi ?? PayloadFolder ?? Package, 0, 0, 0, 0, "The SbomMark tool failed with exit code {0}.", ExitCode);
        }

        return false;
    }

    /// <summary>
    ///     Finds the <c>dotnet</c> host: the override, <c>DOTNET_HOST_PATH</c> (set by the .NET SDK), then the
    ///     <c>PATH</c> and <c>DOTNET_ROOT</c>.
    /// </summary>
    /// <returns>The path of the host, or null when none was found.</returns>
    internal string? ResolveHost()
    {
        var candidates = new List<string?> { DotNetHostPath, GetEnvironmentVariable("DOTNET_HOST_PATH") };
        var root = GetEnvironmentVariable("DOTNET_ROOT");
        if (!string.IsNullOrEmpty(root))
        {
            candidates.Add(Path.Join(root, ToolName));
        }

        candidates.AddRange(
            (GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator)
            .Where(directory => directory.Length > 0)
            .Select(directory => Path.Join(directory.Trim('"'), ToolName)));
        return candidates.FirstOrDefault(path => !string.IsNullOrEmpty(path) && File.Exists(path));
    }

    /// <summary>
    ///     Adds the options that name the subject of an installer SBOM.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    private void AddInstallerSubject(List<string> arguments)
    {
        AddOption(arguments, "--subject-name", SubjectName);
        AddOption(arguments, "--subject-version", SubjectVersion);
    }

    /// <summary>
    ///     Adds an <c>--assets</c> option for an assets file.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="file">The assets file, or empty.</param>
    /// <param name="targetFrameworks">The target frameworks, separated by semicolons.</param>
    /// <param name="runtimeIdentifier">The runtime identifier, or empty.</param>
    /// <param name="bundled">True when the file is the restore data of a project that the package bundles.</param>
    private static void AddAssets(List<string> arguments, string? file, string? targetFrameworks, string? runtimeIdentifier, bool bundled = false)
    {
        if (string.IsNullOrWhiteSpace(file))
        {
            return;
        }

        var frameworks = string.Join(
            ",",
            (targetFrameworks ?? string.Empty).Split(';', ',').Select(f => f.Trim()).Where(f => f.Length > 0));
        var spec = file!.Trim() + (frameworks.Length > 0 ? ";tfm=" + frameworks : string.Empty);
        if (!string.IsNullOrWhiteSpace(runtimeIdentifier))
        {
            spec += ";rid=" + runtimeIdentifier!.Trim();
        }

        if (bundled)
        {
            spec += ";bundled";
        }

        arguments.Add("--assets");
        arguments.Add(Escape(spec));
    }

    /// <summary>
    ///     Lists the major versions of the <c>Microsoft.NETCore.App</c> runtimes that a <c>dotnet</c> host can run, by
    ///     asking it (<c>dotnet --list-runtimes</c>).
    /// </summary>
    /// <param name="host">The path of the host.</param>
    /// <returns>
    ///     The major versions, empty when the host has no runtime; null when the host could not be asked (it did not
    ///     start, failed or took too long), in which case the tool is started anyway and reports what is wrong.
    /// </returns>
    internal static IReadOnlyList<int>? ListRuntimeMajors(string host)
    {
        try
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo(host, "--list-runtimes")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using var process = System.Diagnostics.Process.Start(startInfo);
            if (process == null)
            {
                return null;
            }

            // Read both streams without blocking, so that a host that fills one of them cannot stall the wait
            var output = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(RuntimeListTimeoutMilliseconds))
            {
                process.Kill();
                return null;
            }

            process.WaitForExit();
            return process.ExitCode != 0
                ? null
                : RuntimeLine.Matches(output.Result)
                    .Cast<Match>()
                    .Select(match => int.Parse(match.Groups["major"].Value, System.Globalization.CultureInfo.InvariantCulture))
                    .ToList();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException or
                                       NotSupportedException or OverflowException or FormatException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Adds an option and its value when the value is not empty.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="option">The option name.</param>
    /// <param name="value">The value, or null.</param>
    private static void AddOption(List<string> arguments, string option, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            // The tool reads an argument that starts with @ as a response file; @@ is the literal
            var text = value!.Trim();
            arguments.Add(option);
            arguments.Add(Escape(text));
        }
    }

    /// <summary>
    ///     Quotes an argument for the command line when it has blanks, quotes, semicolons or line breaks.
    /// </summary>
    /// <param name="argument">The argument.</param>
    /// <returns>The argument as the command line carries it.</returns>
    internal static string Quote(string argument)
    {
        if (argument.Length > 0 && argument.IndexOfAny([' ', '\t', '"', ';', '\r', '\n']) < 0)
        {
            return argument;
        }

        // A backslash run before a quote or the end doubles, as the C runtime of the tool process expects
        var builder = new System.Text.StringBuilder("\"");
        var backslashes = 0;
        foreach (var c in argument)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }

            if (c == '"')
            {
                builder.Append('\\', (backslashes * 2) + 1).Append('"');
            }
            else
            {
                builder.Append('\\', backslashes).Append(c);
            }

            backslashes = 0;
        }

        return builder.Append('\\', backslashes * 2).Append('"').ToString();
    }
}
