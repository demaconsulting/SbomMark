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

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using DemaConsulting.SbomMark.Tool.Cli;
using DemaConsulting.SbomMark.Tool.Utilities;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     The <c>generate</c> command: writes the CycloneDX and SPDX SBOMs of a <c>.nupkg</c> package, or embeds them
///     into it.
/// </summary>
/// <remarks>
///     A thin caller of <see cref="SbomGenerator"/> and <see cref="NupkgSbom"/>: it reads the options from the
///     <see cref="Context"/>, builds the generation options, writes or embeds the documents and reports the
///     diagnostics. It holds no SBOM logic.
///     Stateless and thread-safe.
/// </remarks>
internal static class GenerateCommand
{
    /// <summary>
    ///     The flags that apply only when the package is given with <c>--nupkg</c>.
    /// </summary>
    private static readonly string[] PackageOnlyFlags = ["--embed", "--embed-notices"];

    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    internal const string Name = "generate";

    /// <summary>
    ///     The characters that separate several conformance profile names in one <c>--conformance</c> value.
    /// </summary>
    private static readonly char[] ProfileSeparators = [';', ','];

    /// <summary>
    ///     The keys of a <c>--conclude-license</c> value.
    /// </summary>
    private static readonly string[] ConclusionKeys = ["id", "version", "declared", "license", "reason"];

    /// <summary>
    ///     The keys of a <c>--waive</c> value.
    /// </summary>
    private static readonly string[] WaiverKeys = ["rule", "component", "reason", "reviewed-by", "until"];

    /// <summary>
    ///     The characters that separate the target frameworks of a <c>--framework</c> value.
    /// </summary>
    private static readonly char[] FrameworkSeparators = [',', ';'];

    /// <summary>
    ///     The keys of a <c>--project-license</c> value.
    /// </summary>
    private static readonly string[] ProjectLicenseKeys = ["name", "alias", "license", "file"];

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context that holds the options and receives the output.</param>
    /// <remarks>
    ///     Diagnostics of the generator and of the writers are reported through
    ///     <see cref="Context.WriteDiagnostic"/>; an error diagnostic sets the exit code of the context to 1 and
    ///     no file is written.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when an option is missing or has an invalid value, or the generator rejects the subject kind.
    /// </exception>
    /// <exception cref="IOException">Thrown when an output file cannot be written.</exception>
    public static void Run(Context context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Read and check every option before any work is done
        var nupkg = context.GetOption("--nupkg");
        var folder = context.GetOption("--folder");
        var msi = context.GetOption("--msi");
        CheckInputOptions(context, nupkg, folder, msi);
        var formats = ParseFormats(context.GetOption("--format"));
        IReadOnlyList<SbomDecoration> decorations;
        try
        {
            decorations = LoadDecorations(context);
        }
        catch (SbomException ex)
        {
            context.WriteFailure(ex);
            return;
        }

        // The decorations of the projects of the same build are loaded now too, so that a file that cannot be loaded ends
        // the command before any work is done (decision D68)
        IReadOnlyList<SbomProjectLicense> projectLicenses;
        try
        {
            projectLicenses = [.. context.GetOptions("--project-license").Select(ParseProjectLicense)];
        }
        catch (SbomException ex)
        {
            context.WriteFailure(ex);
            return;
        }

        var embed = context.HasFlag("--embed");
        if (context.HasFlag("--embed-notices") && !embed)
        {
            throw new ArgumentException("--embed-notices requires --embed");
        }

        var documents = ParseDocumentOptions(context);
        var assets = ParseAssetsOptions(context);
        var outputName = ParseOutputName(context, formats, assets, embed);
        var conformanceOutput = ParseConformanceOutput(context);

        // An MSI is described through its administrative image, which lives until the documents are written
        using var image = PrepareInstaller(context, ref folder, msi, out var evidence);
        var options = new SbomGenerationOptions
        {
            PackagePath = nupkg,
            PayloadDirectory = folder,
            InstallerEvidence = evidence,
            SubjectName = context.GetOption("--subject-name"),
            SubjectVersion = context.GetOption("--subject-version"),
            SubjectLicense = context.GetOption("--subject-license"),
            SubjectPurl = context.GetOption("--subject-purl"),
            SubjectUrl = context.GetOption("--subject-url"),
            ExpectedName = context.GetOption("--expected-name"),
            ExpectedVersion = context.GetOption("--expected-version"),
            SubjectKind = context.GetOption("--kind"),
            Supplier = context.GetOption("--supplier"),
            Author = context.GetOption("--author"),
            AuthorUrl = context.GetOption("--author-url"),
            AuthorEmail = context.GetOption("--author-email"),
            ManufacturerUrl = context.GetOption("--manufacturer-url"),
            Assets = assets,
            PublishedProjects = context.GetOptions("--published-project"),
            Detectors = context.GetOptions("--detector"),
            PackageFolders = context.GetOptions("--package-folder"),
            PackagesConfigs = context.GetOptions("--packages-config"),
            PackagesDirectory = context.GetOption("--packages-dir"),
            TrustAssetsPackageFolders = context.HasFlag("--trust-assets-package-folders"),
            AssemblyNames = context.GetOptions("--assembly-name"),
            IncludeBuildDependencies = ParseBuildDependencies(context.GetOption("--build-dependencies")),
            ExcludedPackages = context.GetOptions("--exclude-package"),
            ExcludeImplicitPackages = context.HasFlag("--exclude-implicit-packages"),
            ConcludeFromDeclared = context.HasFlag("--conclude-from-declared"),
            Timestamp = context.GetOption("--timestamp"),
            DeterministicTimestamp = context.GetOption("--deterministic-timestamp"),
            NamespaceBase = context.GetOption("--namespace-base"),
            RandomIdentity = context.HasFlag("--random-identity"),
            Decorations = decorations,
            InputSboms = [.. context.GetOptions("--input-sbom").Select(ParseInputSbom)],
            LicenseConclusions = [.. context.GetOptions("--conclude-license").Select(ParseConclusion)],
            Waivers = [.. context.GetOptions("--waive").Select(ParseWaiver)],
            ProjectLicenses = projectLicenses,
            ConformanceProfiles = ParseConformance(context.GetOption("--conformance")),
            ConformanceIncludeExcluded = context.HasFlag("--conformance-include-excluded"),
            UpstreamConformance = CheckCommand.ParseUpstreamConformance(context.GetOption("--upstream-conformance"))
        };
        var outputFolder = context.GetOption("--output") ?? (embed ? null : ".");

        // Generate; an error diagnostic is thrown and ends the command
        SbomGenerationResult result;
        try
        {
            result = SbomGenerator.Generate(options);
        }
        catch (SbomException ex)
        {
            context.WriteFailure(ex);
            return;
        }

        // The conformance warnings and information are summarized unless --verbose asks for each one; an error is always
        // written, so that the exit code and the errors that a user sees do not depend on the option (decision D80)
        var quieted = QuietedConformance(result, conformanceOutput);
        foreach (var diagnostic in result.Diagnostics.Where(d => !quieted.Contains(d)))
        {
            context.WriteDiagnostic(diagnostic);
        }

        WriteConformance(context, result, options, conformanceOutput);

        // The file names are decided before anything is embedded or written, so that a name that does not expand to a
        // file name leaves the package and the output folder as they were
        var files = PlanFiles(options, nupkg ?? msi, result.Document, formats, outputFolder, outputName);

        // Embed into the package first, so that no sidecar describes a package that was not changed
        if (embed && !Embed(context, nupkg!, result.Document, formats, documents.Notices))
        {
            return;
        }

        // Write the documents that the build includes, from the same document that was embedded
        WriteDocuments(context, result.Document, documents);

        // Write one file per format, named after the package file or the subject of the folder
        foreach (var (format, path) in files)
        {
            PathHelpers.CreateParentDirectory(path);
            foreach (var diagnostic in result.Document.Save(path, format))
            {
                context.WriteDiagnostic(diagnostic);
            }

            context.WriteLine($"Wrote {path}");
        }
    }

    /// <summary>
    ///     The options of <c>generate</c> that control the conformance output.
    /// </summary>
    /// <param name="Verbose">Whether each conformance finding is written (<c>--verbose</c>).</param>
    /// <param name="ReportFile">The file of <c>--conformance-report</c>, or null.</param>
    /// <param name="FailOn">The severity of <c>--conformance-fail-on</c>.</param>
    private sealed record ConformanceOutput(bool Verbose, string? ReportFile, ConformanceFailOn FailOn);

    /// <summary>
    ///     Reads <c>--verbose</c>, <c>--conformance-report</c> and <c>--conformance-fail-on</c> and checks them before any
    ///     work is done.
    /// </summary>
    /// <param name="context">The context that holds the options.</param>
    /// <returns>The options.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the report file is blank, the gate is not <c>none</c>, <c>warning</c> or <c>error</c>, or a report or
    ///     a gate is asked for while <c>--conformance none</c> evaluates no profile (the report would be an empty file
    ///     and the gate could never fail, so the request is a mistake).
    /// </exception>
    private static ConformanceOutput ParseConformanceOutput(Context context)
    {
        var reportFile = context.GetOption("--conformance-report");
        if (reportFile != null && string.IsNullOrWhiteSpace(reportFile))
        {
            throw new ArgumentException("--conformance-report requires a file name");
        }

        var failOn = context.GetOption("--conformance-fail-on")?.ToLowerInvariant() switch
        {
            null or "none" => ConformanceFailOn.None,
            "warning" => ConformanceFailOn.Warning,
            "error" => ConformanceFailOn.Error,
            var other => throw new ArgumentException($"--conformance-fail-on must be none, warning or error, not '{other}'")
        };

        // With --conformance none nothing is evaluated: a report would list no profile and a gate could never fail
        if (ParseConformance(context.GetOption("--conformance")).Length == 0)
        {
            if (reportFile != null)
            {
                throw new ArgumentException("--conformance-report requires a conformance profile, but --conformance none evaluates none");
            }

            if (failOn != ConformanceFailOn.None)
            {
                throw new ArgumentException("--conformance-fail-on requires a conformance profile, but --conformance none evaluates none");
            }
        }

        return new ConformanceOutput(context.HasFlag("--verbose"), reportFile, failOn);
    }

    /// <summary>
    ///     Finds the conformance diagnostics that the summary line replaces: the warnings and the information of every
    ///     profile and the notes, unless <c>--verbose</c> is given. Errors are never quieted.
    /// </summary>
    /// <param name="result">The result of the generation.</param>
    /// <param name="output">The conformance output options.</param>
    /// <returns>The diagnostics (compared by reference) that are not written one by one.</returns>
    private static HashSet<SbomDiagnostic> QuietedConformance(SbomGenerationResult result, ConformanceOutput output) =>
        output.Verbose
            ? []
            : new HashSet<SbomDiagnostic>(
                result.Conformance.Profiles.SelectMany(profile => profile.Findings)
                    .Concat(result.Conformance.Notes)
                    .Where(d => d.Severity != SbomSeverity.Error),
                ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     Writes the conformance summary line of each profile, the JSON report when it is asked for, and the error of the
    ///     gate when it fails.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="result">The result of the generation.</param>
    /// <param name="options">The generation options.</param>
    /// <param name="output">The conformance output options.</param>
    /// <remarks>
    ///     The report is written before the gate decides, so that a failed gate leaves the report that explains it. The gate
    ///     does not stop the command: the SBOMs are still written, as they are for any other error finding, and the exit code
    ///     is 1. The path of the report is used as it is: no decision depends on its text.
    /// </remarks>
    /// <exception cref="IOException">Thrown when the report file cannot be written.</exception>
    private static void WriteConformance(
        Context context,
        SbomGenerationResult result,
        SbomGenerationOptions options,
        ConformanceOutput output)
    {
        var hint = " Use --verbose or --conformance-report <file> for the findings.";
        if (output.ReportFile != null)
        {
            hint = " See the report or use --verbose for the findings.";
        }

        if (output.Verbose)
        {
            hint = string.Empty;

            // The findings that recorded waivers accept are named like the findings, so that an accepted gap is visible
            foreach (var waived in result.Conformance.Profiles.SelectMany(profile => profile.Waived))
            {
                context.WriteLine(ConformanceReport.WaivedLine(waived));
            }
        }

        foreach (var profile in result.Conformance.Profiles)
        {
            context.WriteLine(ConformanceReport.Line(profile, hint));
        }

        if (output.ReportFile != null)
        {
            PathHelpers.CreateParentDirectory(output.ReportFile);
            File.WriteAllBytes(
                output.ReportFile,
                ConformanceReport.Build(result, options.ConformanceIncludeExcluded, options.UpstreamConformance, output.FailOn));
            context.WriteLine($"Wrote {output.ReportFile}");
        }

        var failing = ConformanceReport.Failing(result.Conformance, output.FailOn);
        if (failing > 0)
        {
            context.WriteCodedError(
                "SBM7311",
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Conformance failed: {0} finding(s) at or above {1}.",
                    failing,
                    ConformanceReport.Name(output.FailOn)));
        }
    }

    /// <summary>
    ///     Decides the path of the file of each format, before anything is embedded or written.
    /// </summary>
    /// <param name="options">The generation options.</param>
    /// <param name="inputFile">The package or the MSI that is described, or null for a folder.</param>
    /// <param name="document">The generated document.</param>
    /// <param name="formats">The formats to write.</param>
    /// <param name="outputFolder">The output folder, or null when no file is written.</param>
    /// <param name="outputName">The pattern of <c>--output-name</c>, or null for the default names.</param>
    /// <returns>The format and path of each file; empty when no file is written.</returns>
    /// <remarks>
    ///     The default name is the package file name without its extension, or the subject name and version of a folder
    ///     or an MSI with each character that a file name cannot hold replaced by <c>_</c>, followed by the extension of
    ///     the format. The pattern expands the name and the version of the subject (the options for a folder or an MSI,
    ///     the document for a package), the runtime identifier of the first <c>--assets</c> value that has one and the
    ///     extension. The path is the name joined to the output folder; the name is a file name by the structural check of
    ///     <see cref="OutputName"/>, and nothing else is checked: the host names the folder and the pattern (decision
    ///     D79).
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when the pattern expands to something that is not a file name.</exception>
    private static List<(SbomFormat Format, string Path)> PlanFiles(
        SbomGenerationOptions options,
        string? inputFile,
        SbomDocument document,
        SbomFormat[] formats,
        string? outputFolder,
        OutputName? outputName)
    {
        if (outputFolder == null)
        {
            return [];
        }

        var name = options.SubjectName?.Trim();
        var version = options.SubjectVersion?.Trim();
        if (options.PackagePath != null)
        {
            name = document.Subject?.Name;
            version = document.Subject?.Version;
        }

        var baseName = inputFile != null
            ? Path.GetFileNameWithoutExtension(inputFile)
            : FileNameOf(name + "." + version);
        return
        [
            .. formats.Select(format => (format, Path.Join(
                outputFolder,
                outputName != null
                    ? outputName.Expand(name ?? string.Empty, version, RuntimeOf(options.Assets), format)
                    : baseName + "." + OutputName.Extension(format))))
        ];
    }

    /// <summary>
    ///     Reads <c>--output-name</c> and checks it before any work is done.
    /// </summary>
    /// <param name="context">The context that holds the options.</param>
    /// <param name="formats">The formats to write.</param>
    /// <param name="assets">The bindings of the <c>--assets</c> values, which may name the runtime identifier.</param>
    /// <param name="embed">Whether <c>--embed</c> is given.</param>
    /// <returns>The pattern, or null when the option is not given.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the pattern is invalid, names one file for several formats, uses <c>{rid}</c> without a runtime
    ///     identifier, or no file is written because <c>--embed</c> is given without <c>--output</c>.
    /// </exception>
    private static OutputName? ParseOutputName(Context context, SbomFormat[] formats, IReadOnlyList<SbomAssetsBinding> assets, bool embed)
    {
        var value = context.GetOption("--output-name");
        if (value == null)
        {
            return null;
        }

        if (embed && context.GetOption("--output") == null)
        {
            throw new ArgumentException("--output-name requires --output when --embed is given, because no file is written without it");
        }

        return OutputName.Parse(value, formats.Length, RuntimeOf(assets));
    }

    /// <summary>
    ///     Finds the runtime identifier of the run: that of the first <c>--assets</c> value that has one.
    /// </summary>
    /// <param name="assets">The bindings of the <c>--assets</c> values.</param>
    /// <returns>The runtime identifier, or null when no value has one.</returns>
    private static string? RuntimeOf(IReadOnlyList<SbomAssetsBinding> assets) =>
        assets.Select(binding => binding.RuntimeIdentifier).FirstOrDefault(rid => !string.IsNullOrWhiteSpace(rid));

    /// <summary>
    ///     Checks the options that choose and describe the input: a package, or a folder or an MSI with a subject.
    /// </summary>
    /// <param name="context">The context that holds the options.</param>
    /// <param name="nupkg">The value of <c>--nupkg</c>, or null.</param>
    /// <param name="folder">The value of <c>--folder</c>, or null.</param>
    /// <param name="msi">The value of <c>--msi</c>, or null.</param>
    /// <exception cref="ArgumentException">Thrown when the options do not name exactly one input or do not fit it.</exception>
    private static void CheckInputOptions(Context context, string? nupkg, string? folder, string? msi)
    {
        CheckInputChoice(context, nupkg, folder, msi);
        CheckMisplacedOptions(context, nupkg, folder, msi);
        if (nupkg != null)
        {
            return;
        }

        CheckSubjectOptions(context, msi);
    }

    /// <summary>
    ///     Checks that exactly one input is named and that <c>--packages-dir</c> comes with <c>--packages-config</c>.
    /// </summary>
    /// <param name="context">The context that holds the options.</param>
    /// <param name="nupkg">The value of <c>--nupkg</c>, or null.</param>
    /// <param name="folder">The value of <c>--folder</c>, or null.</param>
    /// <param name="msi">The value of <c>--msi</c>, or null.</param>
    /// <exception cref="ArgumentException">Thrown when the options do not name exactly one input.</exception>
    private static void CheckInputChoice(Context context, string? nupkg, string? folder, string? msi)
    {
        var inputs = new[] { nupkg, folder, msi }.Count(input => input != null);
        if (inputs == 0)
        {
            throw new ArgumentException("generate requires --nupkg <file>, --folder <dir> or --msi <file>");
        }

        if (inputs > 1)
        {
            throw new ArgumentException("--nupkg, --folder and --msi cannot be combined");
        }

        if (context.GetOption("--packages-dir") != null && context.GetOptions("--packages-config").Count == 0)
        {
            throw new ArgumentException("--packages-dir requires --packages-config <file>");
        }
    }

    /// <summary>
    ///     Checks that no option that belongs to another kind of input is given.
    /// </summary>
    /// <param name="context">The context that holds the options.</param>
    /// <param name="nupkg">The value of <c>--nupkg</c>, or null.</param>
    /// <param name="folder">The value of <c>--folder</c>, or null.</param>
    /// <param name="msi">The value of <c>--msi</c>, or null.</param>
    /// <exception cref="ArgumentException">Thrown when an option does not fit the input.</exception>
    private static void CheckMisplacedOptions(Context context, string? nupkg, string? folder, string? msi)
    {
        // The options of the other kind of input would be ignored silently, so they are errors; --detector is not one of
        // them: a named detector that cannot apply to the input is ignored and the generator warns with SBM3028
        // (decision D31). --packages-config and --packages-dir are evidence, which every input accepts (decision D33),
        // and so are --assets, --package-folder and --published-project, which feed the restore graph of a folder
        // (decision D45).
        string[] subjectOnly = ["--subject-name", "--subject-version", "--subject-license", "--subject-purl", "--subject-url"];
        string[] packageOnly = ["--expected-name", "--expected-version"];
        var misplaced = (nupkg != null ? subjectOnly : packageOnly).FirstOrDefault(option => context.GetOption(option) != null);
        if (misplaced != null)
        {
            throw new ArgumentException($"{misplaced} applies only with {(nupkg != null ? "--folder or --msi" : "--nupkg")}");
        }

        if (msi == null && context.GetOption("--fallback-folder") != null)
        {
            throw new ArgumentException("--fallback-folder applies only with --msi");
        }

        if (folder == null && context.HasFlag("--msi-payload"))
        {
            throw new ArgumentException("--msi-payload applies only with --folder");
        }
    }

    /// <summary>
    ///     Checks the options of a folder or an MSI: no package-only flag, and a subject.
    /// </summary>
    /// <param name="context">The context that holds the options.</param>
    /// <param name="msi">The value of <c>--msi</c>, or null.</param>
    /// <exception cref="ArgumentException">Thrown when a package-only flag is given or the subject is incomplete.</exception>
    private static void CheckSubjectOptions(Context context, string? msi)
    {
        var packageFlag = PackageOnlyFlags.FirstOrDefault(context.HasFlag);
        if (packageFlag != null)
        {
            throw new ArgumentException($"{packageFlag} applies only with --nupkg");
        }

        if (context.GetOption("--subject-name") == null || context.GetOption("--subject-version") == null)
        {
            throw new ArgumentException($"{(msi != null ? "--msi" : "--folder")} requires --subject-name <name> and --subject-version <version>");
        }
    }

    /// <summary>
    ///     Finds the folder to describe when the input is an MSI or the payload of one.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="folder">The folder to describe; for an MSI it receives the administrative image.</param>
    /// <param name="msi">The value of <c>--msi</c>, or null.</param>
    /// <param name="evidence">Receives what the files of the folder stand for.</param>
    /// <returns>The administrative image to dispose after the documents are written, or null.</returns>
    /// <remarks>
    ///     The files of an MSI are hashed from its administrative image, so the hashes are those of the installed bytes.
    ///     When the image cannot be made and <c>--fallback-folder</c> names the payload, the payload is described instead
    ///     and the document says so (fallback evidence, SBM3022).
    /// </remarks>
    /// <exception cref="IOException">Thrown when the image cannot be made and there is no fallback folder.</exception>
    private static MsiImage? PrepareInstaller(Context context, ref string? folder, string? msi, out SbomInstallerEvidence evidence)
    {
        if (msi == null)
        {
            evidence = context.HasFlag("--msi-payload") ? SbomInstallerEvidence.PayloadFolder : SbomInstallerEvidence.None;
            return null;
        }

        var fallback = context.GetOption("--fallback-folder");
        try
        {
            var image = MsiImage.Extract(msi);
            folder = image.Folder;
            evidence = SbomInstallerEvidence.InstalledBytes;
            return image;
        }
        catch (IOException ex) when (fallback != null)
        {
            context.WriteLine($"{ex.Message} Describing the fallback folder '{fallback}' instead.");
            folder = fallback;
            evidence = SbomInstallerEvidence.FallbackFolder;
            return null;
        }
    }
    /// <summary>
    ///     Makes a file name of a text by replacing the characters that a file name cannot hold.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The file name.</returns>
    private static string FileNameOf(string text) =>
        string.Concat(text.Select(c => Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0 ? '_' : c));

    /// <summary>
    ///     Reads the decoration files named by <c>--decoration</c>, with the variables of <c>--variable-file</c> and
    ///     <c>--variable</c>.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <returns>The decorations in the order of the options; empty when <c>--decoration</c> is not given.</returns>
    /// <remarks>
    ///     The variables come from the <c>--variable-file</c> files in order (a later file wins), and a <c>--variable</c>
    ///     value wins over every file (decision D37). Every decoration file gets the same variables.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when <c>--variable</c> is not <c>name=value</c>, or a variable option is given without a decoration.</exception>
    /// <exception cref="SbomException">Thrown with SBM4001 to SBM4010 when a decoration file or a variable file is invalid.</exception>
    private static IReadOnlyList<SbomDecoration> LoadDecorations(Context context)
    {
        var paths = context.GetOptions("--decoration");
        var files = context.GetOptions("--variable-file");
        if (paths.Count == 0)
        {
            return files.Count == 0 && context.GetOptions("--variable").Count == 0
                ? []
                : throw new ArgumentException("--variable and --variable-file require --decoration <file>");
        }

        var variables = BuildVariables(files, context.GetOptions("--variable"), "--variable");
        return [.. paths.Select(path => SbomDecoration.Load(path, variables))];
    }

    /// <summary>
    ///     Parses the value of <c>--input-sbom</c>: <c>&lt;file&gt;[;role=&lt;role&gt;][;scope=&lt;scope&gt;]</c>.
    /// </summary>
    /// <param name="spec">The option value.</param>
    /// <returns>The input SBOM; the generator checks the role and the scope (SBM3041).</returns>
    /// <exception cref="ArgumentException">Thrown when the file is missing, a part is not <c>role=</c> or <c>scope=</c>, or a part is repeated.</exception>
    private static SbomInputSbom ParseInputSbom(string spec)
    {
        var parts = spec.Split(';');
        var path = parts[0].Trim();
        if (path.Length == 0)
        {
            throw new ArgumentException($"--input-sbom requires a file path, not '{spec}'");
        }

        string? role = null;
        string? scope = null;
        foreach (var part in parts.Skip(1).Select(p => p.Trim()).Where(p => p.Length > 0))
        {
            if (part.StartsWith("role=", StringComparison.OrdinalIgnoreCase) && role == null)
            {
                role = part[5..].Trim();
            }
            else if (part.StartsWith("scope=", StringComparison.OrdinalIgnoreCase) && scope == null)
            {
                scope = part[6..].Trim();
            }
            else
            {
                throw new ArgumentException($"--input-sbom part '{part}' must be role=<role> or scope=<scope>, each at most once");
            }
        }

        return new SbomInputSbom { Path = path, Role = role, Scope = scope };
    }

    /// <summary>
    ///     Parses the value of <c>--conclude-license</c>:
    ///     <c>id=&lt;id&gt;[&amp;version=&lt;version or range&gt;][&amp;declared=&lt;expression&gt;]&amp;license=&lt;expression&gt;&amp;reason=&lt;text&gt;</c>,
    ///     in which every value is percent-encoded, so that free text may hold <c>;</c>, <c>&amp;</c>, <c>=</c> and
    ///     <c>%</c> (decisions D54 and D55).
    /// </summary>
    /// <param name="spec">The option value.</param>
    /// <returns>The conclusion; the generator checks the values (SBM3048).</returns>
    /// <exception cref="ArgumentException">Thrown when a part is empty (a leading, trailing or doubled <c>&amp;</c>), is not <c>id=</c>, <c>version=</c>, <c>declared=</c>, <c>license=</c> or <c>reason=</c>, or is repeated.</exception>
    private static SbomLicenseConclusion ParseConclusion(string spec)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in spec.Split('&'))
        {
            if (part.Length == 0)
            {
                throw new ArgumentException(
                    $"--conclude-license value '{spec}' has an empty part; remove the leading, trailing or doubled '&' (encode a literal '&' as %26)");
            }

            var split = part.IndexOf('=', StringComparison.Ordinal);
            var key = split < 0 ? string.Empty : part[..split];
            if (!ConclusionKeys.Contains(key, StringComparer.OrdinalIgnoreCase) ||
                !values.TryAdd(key, Uri.UnescapeDataString(part[(split + 1)..])))
            {
                throw new ArgumentException(
                    $"--conclude-license part '{part}' must be id=, version=, declared=, license= or reason=, each at most once, with a percent-encoded value");
            }
        }

        return new SbomLicenseConclusion
        {
            PackageId = values.GetValueOrDefault("id", string.Empty),
            Version = values.GetValueOrDefault("version"),
            Declared = values.GetValueOrDefault("declared"),
            License = values.GetValueOrDefault("license", string.Empty),
            Reason = values.GetValueOrDefault("reason", string.Empty),
        };
    }

    /// <summary>
    ///     Parses the value of <c>--waive</c>:
    ///     <c>rule=&lt;SBMnnnn&gt;&amp;component=&lt;component&gt;&amp;reason=&lt;text&gt;[&amp;reviewed-by=&lt;name&gt;][&amp;until=&lt;yyyy-MM-dd&gt;]</c>,
    ///     in which every value is percent-encoded, so that free text may hold <c>;</c>, <c>&amp;</c>, <c>=</c> and
    ///     <c>%</c>. The component is <c>subject</c>, a decoration component id, <c>purl:&lt;purl&gt;</c> or a package id
    ///     (issue 101).
    /// </summary>
    /// <param name="spec">The option value.</param>
    /// <returns>The waiver; the generator checks the values and resolves the component (SBM4005, SBM4006, SBM4009).</returns>
    /// <exception cref="ArgumentException">Thrown when a part is empty (a leading, trailing or doubled <c>&amp;</c>), is not <c>rule=</c>, <c>component=</c>, <c>reason=</c>, <c>reviewed-by=</c> or <c>until=</c>, or is repeated.</exception>
    private static SbomWaiver ParseWaiver(string spec)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in spec.Split('&'))
        {
            if (part.Length == 0)
            {
                throw new ArgumentException(
                    $"--waive value '{spec}' has an empty part; remove the leading, trailing or doubled '&' (encode a literal '&' as %26)");
            }

            var split = part.IndexOf('=', StringComparison.Ordinal);
            var key = split < 0 ? string.Empty : part[..split];
            if (!WaiverKeys.Contains(key, StringComparer.OrdinalIgnoreCase) ||
                !values.TryAdd(key, Uri.UnescapeDataString(part[(split + 1)..])))
            {
                throw new ArgumentException(
                    $"--waive part '{part}' must be rule=, component=, reason=, reviewed-by= or until=, each at most once, with a percent-encoded value");
            }
        }

        return new SbomWaiver
        {
            Rule = values.GetValueOrDefault("rule", string.Empty),
            Component = values.GetValueOrDefault("component", string.Empty),
            Reason = values.GetValueOrDefault("reason", string.Empty),
            ReviewedBy = values.GetValueOrDefault("reviewed-by"),
            Until = values.GetValueOrDefault("until"),
        };
    }

    /// <summary>
    ///     Parses the value of <c>--project-license</c>:
    ///     <c>name=&lt;name&gt;[&amp;alias=&lt;name&gt;]&amp;license=&lt;expression&gt;</c> or
    ///     <c>name=&lt;name&gt;[&amp;alias=&lt;name&gt;]&amp;file=&lt;path&gt;</c>, optionally followed by the decorations of the
    ///     project: <c>&amp;decoration=&lt;path&gt;</c>, <c>&amp;variable-file=&lt;path&gt;</c> and
    ///     <c>&amp;variable=&lt;name&gt;%3D&lt;value&gt;</c>, each repeatable. Every value is percent-encoded (decision D68).
    /// </summary>
    /// <param name="spec">The option value.</param>
    /// <returns>The project license; the generator checks the values.</returns>
    /// <remarks>
    ///     The decorations are loaded with the variables of the project, built as the variables of the decorations of the
    ///     run are: the <c>variable-file=</c> files in order (a later file wins), then the <c>variable=</c> entries, which
    ///     win over every file. The generator reads only what concludes the project itself.
    /// </remarks>
    /// <exception cref="ArgumentException">
    ///     Thrown when a part is empty (a leading, trailing or doubled <c>&amp;</c>), is not one of the keys, a key that
    ///     may be given once is repeated, a <c>variable=</c> is not <c>name=value</c>, or a variable is given without a
    ///     decoration.
    /// </exception>
    /// <exception cref="SbomException">Thrown with SBM4001 to SBM4010 when a decoration file or a variable file of the project is invalid.</exception>
    private static SbomProjectLicense ParseProjectLicense(string spec)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var decorationPaths = new List<string>();
        var variableFiles = new List<string>();
        var assignments = new List<string>();
        foreach (var part in spec.Split('&'))
        {
            if (part.Length == 0)
            {
                throw new ArgumentException(
                    $"--project-license value '{spec}' has an empty part; remove the leading, trailing or doubled '&' (encode a literal '&' as %26)");
            }

            var split = part.IndexOf('=', StringComparison.Ordinal);
            var key = split < 0 ? string.Empty : part[..split];
            var value = split < 0 ? string.Empty : Uri.UnescapeDataString(part[(split + 1)..]);
            if (string.Equals(key, "decoration", StringComparison.OrdinalIgnoreCase))
            {
                decorationPaths.Add(value);
            }
            else if (string.Equals(key, "variable-file", StringComparison.OrdinalIgnoreCase))
            {
                variableFiles.Add(value);
            }
            else if (string.Equals(key, "variable", StringComparison.OrdinalIgnoreCase))
            {
                assignments.Add(value);
            }
            else if (!ProjectLicenseKeys.Contains(key, StringComparer.OrdinalIgnoreCase) || !values.TryAdd(key, value))
            {
                throw new ArgumentException(
                    $"--project-license part '{part}' must be name=, alias=, license=, file=, decoration=, variable-file= or variable=; all but the last three at most once, with a percent-encoded value");
            }
        }

        if (decorationPaths.Count == 0 && (variableFiles.Count > 0 || assignments.Count > 0))
        {
            throw new ArgumentException($"--project-license value '{spec}' gives variables but no decoration=<path>");
        }

        // The decorations are the project's own: they are loaded with its variables, and a file that cannot be loaded is
        // an error, because the project's own pack would fail on it too
        var variables = BuildVariables(variableFiles, assignments, "--project-license variable=");
        return new SbomProjectLicense
        {
            Name = values.GetValueOrDefault("name", string.Empty),
            Alias = values.GetValueOrDefault("alias"),
            License = values.GetValueOrDefault("license"),
            LicenseFile = values.GetValueOrDefault("file"),
            Decorations = [.. decorationPaths.Select(path => SbomDecoration.Load(path, variables))],
        };
    }

    /// <summary>
    ///     Builds the variables of decorations: the variable files in order (a later file wins), then the assignments,
    ///     which win over every file (decision D37).
    /// </summary>
    /// <param name="files">The variable files.</param>
    /// <param name="assignments">The <c>name=value</c> assignments.</param>
    /// <param name="option">The option, for the message.</param>
    /// <returns>The variables.</returns>
    /// <exception cref="ArgumentException">Thrown when an assignment is not <c>name=value</c>.</exception>
    /// <exception cref="SbomException">Thrown with SBM4001 to SBM4010 when a variable file is invalid.</exception>
    private static Dictionary<string, string> BuildVariables(IEnumerable<string> files, IEnumerable<string> assignments, string option)
    {
        var variables = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            foreach (var pair in SbomDecoration.LoadVariables(file))
            {
                variables[pair.Key] = pair.Value;
            }
        }

        foreach (var text in assignments)
        {
            var split = text.IndexOf('=', StringComparison.Ordinal);
            if (split <= 0)
            {
                throw new ArgumentException($"{option} requires name=value, not '{text}'");
            }

            variables[text[..split].Trim()] = text[(split + 1)..];
        }

        return variables;
    }

    /// <summary>
    ///     Reads and checks the options of the generated documents.
    /// </summary>
    /// <param name="context">The context that holds the options.</param>
    /// <returns>The options, checked before any work is done.</returns>
    /// <remarks>
    ///     The report uses the global <c>--depth</c> and the <c>--report-*</c> options, the notices, whether written to a
    ///     file or embedded, use <c>--notices-depth</c>.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when an option has an invalid value.</exception>
    private static DocumentOptions ParseDocumentOptions(Context context)
    {
        var notices = new SbomNoticesOptions { Depth = ParseDepth(context.GetOption("--notices-depth")) };
        var report = new SbomReportOptions
        {
            Depth = context.HeadingDepth,
            GroupBy = ReportCommand.ParseGrouping(context.GetOption("--report-group")),
            ThirdPartyOnly = context.HasFlag("--report-third-party-only"),
            Dependencies = ReportCommand.ParseDependencies(context.GetOption("--report-dependencies")),
            IncludeBuildDependencies = context.HasFlag("--report-build-dependencies"),
            IncludePurl = context.HasFlag("--report-purl")
        };
        return new DocumentOptions(context.GetOption("--report-file"), context.GetOption("--notices-file"), report, notices);
    }

    /// <summary>
    ///     Writes the dependency report and the third-party notices to the files that were asked for.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="document">The document of the package.</param>
    /// <param name="documents">The checked options of the documents.</param>
    /// <remarks>Both files are written as UTF-8 without a byte order mark and with LF line endings.</remarks>
    private static void WriteDocuments(Context context, SbomDocument document, DocumentOptions documents)
    {
        if (documents.ReportFile != null)
        {
            WriteText(context, documents.ReportFile, writer => document.WriteDependencyReport(writer, documents.Report));
        }

        if (documents.NoticesFile != null)
        {
            WriteText(context, documents.NoticesFile, writer => document.WriteThirdPartyNotices(writer, documents.Notices));
        }
    }

    /// <summary>
    ///     The checked options of the generated documents.
    /// </summary>
    /// <param name="ReportFile">The report file, or null.</param>
    /// <param name="NoticesFile">The notices file, or null.</param>
    /// <param name="Report">The options of the report.</param>
    /// <param name="Notices">The options of the notices.</param>
    private sealed record DocumentOptions(string? ReportFile, string? NoticesFile, SbomReportOptions Report, SbomNoticesOptions Notices);

    /// <summary>
    ///     Writes a generated text to a file, creating its folder.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="path">The file path.</param>
    /// <param name="write">Writes the text.</param>
    private static void WriteText(Context context, string path, Action<TextWriter> write)
    {
        using var writer = new StringWriter { NewLine = "\n" };
        write(writer);
        PathHelpers.CreateParentDirectory(path);
        File.WriteAllText(path, writer.ToString(), new UTF8Encoding(false));
        context.WriteLine($"Wrote {path}");
    }

    /// <summary>
    ///     Parses the value of <c>--notices-depth</c>.
    /// </summary>
    /// <param name="value">The value, or null for the default.</param>
    /// <returns>The heading depth, 1 to 6.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is not an integer from 1 to 6.</exception>
    private static int ParseDepth(string? value)
    {
        if (value == null)
        {
            return 1;
        }

        if (int.TryParse(value, out var depth) && depth is >= 1 and <= 6)
        {
            return depth;
        }

        throw new ArgumentException($"--notices-depth requires an integer between 1 and 6, not '{value}'");
    }

    /// <summary>
    ///     Embeds the SBOMs, and when asked the notices, into the package.
    /// </summary>
    /// <param name="context">The context that holds the options and receives the output.</param>
    /// <param name="nupkg">The package path.</param>
    /// <param name="document">The document of the package.</param>
    /// <param name="formats">The formats to embed.</param>
    /// <param name="notices">The options of the notices to embed when <c>--embed-notices</c> is given.</param>
    /// <returns><see langword="true"/> when the package was changed; otherwise <see langword="false"/>.</returns>
    /// <remarks>
    ///     Ctrl+C and SIGTERM cancel the embedding, which leaves the package intact and removes the temporary file
    ///     (decision D19). A process that is killed cannot clean up, so the next run removes its leftovers.
    /// </remarks>
    private static bool Embed(Context context, string nupkg, SbomDocument document, SbomFormat[] formats, SbomNoticesOptions notices)
    {
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler onCancelKey = (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += onCancelKey;
        using var termination = PosixSignalRegistration.Create(PosixSignal.SIGTERM, signal =>
        {
            signal.Cancel = true;
            cancellation.Cancel();
        });

        try
        {
            var diagnostics = NupkgSbom.Embed(
                nupkg,
                document,
                new SbomEmbedOptions
                {
                    Formats = formats,
                    Notices = context.HasFlag("--embed-notices") ? notices : null,
                    CancellationToken = cancellation.Token
                });
            foreach (var diagnostic in diagnostics)
            {
                context.WriteDiagnostic(diagnostic);
            }

            context.WriteLine($"Embedded the SBOMs into {nupkg}");
            return true;
        }
        catch (SbomException ex)
        {
            context.WriteFailure(ex);
            return false;
        }
        catch (OperationCanceledException)
        {
            context.WriteError("The embedding was cancelled; the package is unchanged.");
            return false;
        }
        finally
        {
            Console.CancelKeyPress -= onCancelKey;
        }
    }

    /// <summary>
    ///     Parses the value of <c>--format</c>.
    /// </summary>
    /// <param name="value">The value, or null for the default.</param>
    /// <returns>The formats to write.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is not <c>cyclonedx</c>, <c>spdx</c> or <c>all</c>.</exception>
    internal static SbomFormat[] ParseFormats(string? value) =>
        value?.ToLowerInvariant() switch
        {
            null or "all" => [SbomFormat.CycloneDx, SbomFormat.Spdx],
            "cyclonedx" => [SbomFormat.CycloneDx],
            "spdx" => [SbomFormat.Spdx],
            _ => throw new ArgumentException($"--format must be cyclonedx, spdx or all, not '{value}'")
        };

    /// <summary>
    ///     Parses the value of <c>--conformance</c>: profile names separated by <c>;</c> or <c>,</c>, or <c>none</c>.
    /// </summary>
    /// <param name="value">The value, or null for the default profile <c>bsi-tr-03183-2</c>.</param>
    /// <returns>The profile names; empty for <c>none</c>.</returns>
    private static string[] ParseConformance(string? value)
    {
        if (value == null)
        {
            return ["bsi-tr-03183-2"];
        }

        // A blank name is kept, so that the library rejects it instead of silently checking nothing
        return value.Trim().Equals("none", StringComparison.OrdinalIgnoreCase)
            ? []
            : [.. value.Split(ProfileSeparators).Select(name => name.Trim())];
    }

    /// <summary>
    ///     Parses the value of <c>--build-dependencies</c>.
    /// </summary>
    /// <param name="value">The value, or null for the default.</param>
    /// <returns><see langword="true"/> to include build-time dependencies.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is not <c>include</c> or <c>exclude</c>.</exception>
    private static bool ParseBuildDependencies(string? value) =>
        value?.ToLowerInvariant() switch
        {
            null or "include" => true,
            "exclude" => false,
            _ => throw new ArgumentException($"--build-dependencies must be include or exclude, not '{value}'")
        };

    /// <summary>
    ///     Reads the <c>--assets</c> values together with <c>--framework</c> and <c>--runtime</c>.
    /// </summary>
    /// <param name="context">The context that holds the options.</param>
    /// <returns>The bindings, one for each <c>--assets</c> value; empty when the option is not given.</returns>
    /// <remarks>
    ///     <c>--framework</c> and <c>--runtime</c> apply to every <c>--assets</c> value. The separate options and the
    ///     <c>tfm=</c> and <c>rid=</c> parts of a value are two forms of the same information, so giving both is an
    ///     error rather than a silent choice of one.
    /// </remarks>
    /// <exception cref="ArgumentException">
    ///     Thrown when a value is invalid, <c>--framework</c> or <c>--runtime</c> is given without <c>--assets</c> or
    ///     together with a <c>tfm=</c> or <c>rid=</c> part, or <c>--runtime</c> is given more than once.
    /// </exception>
    private static List<SbomAssetsBinding> ParseAssetsOptions(Context context)
    {
        var specs = context.GetOptions("--assets");
        var frameworkValues = context.GetOptions("--framework");
        var runtimeValues = context.GetOptions("--runtime");
        var separate = frameworkValues.Count > 0 ? "--framework" : null;
        separate ??= runtimeValues.Count > 0 ? "--runtime" : null;

        if (runtimeValues.Count > 1)
        {
            throw new ArgumentException("--runtime can be given only once");
        }

        if (separate == null)
        {
            return [.. specs.Select(ParseAssets)];
        }

        if (specs.Count == 0)
        {
            throw new ArgumentException($"{separate} requires --assets <file>");
        }

        // The separate options are read first, so that an empty value is reported as such
        var frameworks = ParseFrameworks(frameworkValues);
        var runtime = ParseRuntime(runtimeValues);
        var bindings = new List<SbomAssetsBinding>();
        foreach (var spec in specs)
        {
            var binding = ParseAssets(spec);
            if (HasBindingPart(spec))
            {
                throw new ArgumentException(
                    "--framework and --runtime cannot be combined with the tfm= and rid= parts of --assets; use one form");
            }

            bindings.Add(new SbomAssetsBinding
            {
                Path = binding.Path,
                TargetFrameworks = frameworks,
                RuntimeIdentifier = runtime,
                Bundled = binding.Bundled
            });
        }

        return bindings;
    }

    /// <summary>
    ///     Parses the values of <c>--framework</c>: target framework monikers separated by <c>,</c> or <c>;</c>.
    /// </summary>
    /// <param name="values">The values, one for each use of the option.</param>
    /// <returns>The target frameworks in the order given; empty when the option is not given.</returns>
    /// <exception cref="ArgumentException">Thrown when a value or an element of a list is empty.</exception>
    private static List<string> ParseFrameworks(IReadOnlyList<string> values)
    {
        var frameworks = new List<string>();
        foreach (var value in values)
        {
            foreach (var framework in value.Split(FrameworkSeparators, StringSplitOptions.TrimEntries))
            {
                if (framework.Length == 0)
                {
                    throw new ArgumentException($"--framework requires target framework monikers, not '{value}'");
                }

                frameworks.Add(framework);
            }
        }

        return frameworks;
    }

    /// <summary>
    ///     Parses the value of <c>--runtime</c>.
    /// </summary>
    /// <param name="values">The values, one for each use of the option.</param>
    /// <returns>The runtime identifier, or null when the option is not given.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is empty.</exception>
    private static string? ParseRuntime(IReadOnlyList<string> values)
    {
        if (values.Count == 0)
        {
            return null;
        }

        var runtime = values[0].Trim();
        return runtime.Length > 0 ? runtime : throw new ArgumentException("--runtime requires a runtime identifier");
    }

    /// <summary>
    ///     Determines whether an <c>--assets</c> value has a <c>tfm=</c> or <c>rid=</c> part, even an empty one.
    /// </summary>
    /// <param name="spec">The value.</param>
    /// <returns><see langword="true"/> when a part names a framework or a runtime identifier.</returns>
    private static bool HasBindingPart(string spec) =>
        spec.Split(';').Skip(1).Select(part => part.Trim()).Any(part =>
            part.StartsWith("tfm=", StringComparison.OrdinalIgnoreCase) ||
            part.StartsWith("rid=", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     Parses an <c>--assets</c> value: <c>path[;tfm=a[,b]][;rid=r][;bundled]</c>.
    /// </summary>
    /// <param name="spec">The value.</param>
    /// <returns>The binding; a spec without <c>tfm=</c> has no target frameworks, which the generator reports for a package and infers for a folder.</returns>
    /// <exception cref="ArgumentException">Thrown when the path is empty or a part is not <c>tfm=</c>, <c>rid=</c> or <c>bundled</c>.</exception>
    private static SbomAssetsBinding ParseAssets(string spec)
    {
        var parts = spec.Split(';');
        var path = parts[0].Trim();
        if (path.Length == 0)
        {
            throw new ArgumentException($"--assets requires a file path, not '{spec}'");
        }

        var frameworks = new List<string>();
        string? runtimeIdentifier = null;
        var bundled = false;
        foreach (var part in parts.Skip(1).Select(p => p.Trim()).Where(p => p.Length > 0))
        {
            if (part.StartsWith("tfm=", StringComparison.OrdinalIgnoreCase))
            {
                frameworks.AddRange(part[4..].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
            }
            else if (part.StartsWith("rid=", StringComparison.OrdinalIgnoreCase))
            {
                runtimeIdentifier = part[4..].Trim();
            }
            else if (part.Equals("bundled", StringComparison.OrdinalIgnoreCase))
            {
                bundled = true;
            }
            else
            {
                throw new ArgumentException($"--assets part '{part}' must be tfm=<tfm>[,<tfm>], rid=<rid> or bundled");
            }
        }

        return new SbomAssetsBinding
        {
            Path = path,
            TargetFrameworks = frameworks,
            RuntimeIdentifier = string.IsNullOrEmpty(runtimeIdentifier) ? null : runtimeIdentifier,
            Bundled = bundled
        };
    }
}
