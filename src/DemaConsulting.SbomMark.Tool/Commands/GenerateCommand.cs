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

using DemaConsulting.SbomMark.Tool.Cli;
using DemaConsulting.SbomMark.Tool.Utilities;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     The <c>generate</c> command: writes the CycloneDX and SPDX SBOMs of a <c>.nupkg</c> package.
/// </summary>
/// <remarks>
///     A thin caller of <see cref="SbomGenerator"/>: it reads the options from the <see cref="Context"/>, builds
///     the generation options, writes the documents and reports the diagnostics. It holds no SBOM logic.
///     Stateless and thread-safe.
/// </remarks>
internal static class GenerateCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    internal const string Name = "generate";

    /// <summary>
    ///     The characters that separate several conformance profile names in one <c>--conformance</c> value.
    /// </summary>
    private static readonly char[] ProfileSeparators = [';', ','];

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
        var nupkg = context.GetOption("--nupkg") ??
                    throw new ArgumentException("generate requires --nupkg <file>");
        var formats = ParseFormats(context.GetOption("--format"));
        SbomDecoration? decoration;
        try
        {
            decoration = LoadDecoration(context);
        }
        catch (SbomException ex)
        {
            context.WriteFailure(ex);
            return;
        }
        var options = new SbomGenerationOptions
        {
            PackagePath = nupkg,
            SubjectKind = context.GetOption("--kind"),
            Supplier = context.GetOption("--supplier"),
            Author = context.GetOption("--author"),
            AuthorUrl = context.GetOption("--author-url"),
            AuthorEmail = context.GetOption("--author-email"),
            ManufacturerUrl = context.GetOption("--manufacturer-url"),
            Assets = [.. context.GetOptions("--assets").Select(ParseAssets)],
            PublishedProjects = context.GetOptions("--published-project"),
            IncludeBuildDependencies = ParseBuildDependencies(context.GetOption("--build-dependencies")),
            ConcludeFromDeclared = context.HasFlag("--conclude-from-declared"),
            Timestamp = context.GetOption("--timestamp"),
            DeterministicTimestamp = context.GetOption("--deterministic-timestamp"),
            NamespaceBase = context.GetOption("--namespace-base"),
            RandomIdentity = context.HasFlag("--random-identity"),
            Decoration = decoration,
            ConformanceProfiles = ParseConformance(context.GetOption("--conformance"))
        };
        var outputFolder = context.GetOption("--output") ?? ".";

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

        foreach (var diagnostic in result.Diagnostics)
        {
            context.WriteDiagnostic(diagnostic);
        }

        // Write one file per format, named after the package file
        var baseName = Path.GetFileNameWithoutExtension(nupkg);
        foreach (var format in formats)
        {
            var path = Path.Join(outputFolder, baseName + (format == SbomFormat.CycloneDx ? ".cdx.json" : ".spdx.json"));
            PathHelpers.CreateParentDirectory(path);
            foreach (var diagnostic in result.Document.Save(path, format))
            {
                context.WriteDiagnostic(diagnostic);
            }

            context.WriteLine($"Wrote {path}");
        }
    }

    /// <summary>
    ///     Reads the decoration file named by <c>--decoration</c>, with the <c>--variable</c> values.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <returns>The decoration, or null when <c>--decoration</c> is not given.</returns>
    /// <exception cref="ArgumentException">Thrown when <c>--variable</c> is not <c>name=value</c> or is given without a decoration.</exception>
    /// <exception cref="SbomException">Thrown with SBM4001 to SBM4009 when the decoration file is invalid.</exception>
    private static SbomDecoration? LoadDecoration(Context context)
    {
        var variables = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var text in context.GetOptions("--variable"))
        {
            var split = text.IndexOf('=', StringComparison.Ordinal);
            if (split <= 0)
            {
                throw new ArgumentException($"--variable requires name=value, not '{text}'");
            }

            variables[text[..split].Trim()] = text[(split + 1)..];
        }

        var path = context.GetOption("--decoration");
        if (path == null)
        {
            return variables.Count == 0
                ? null
                : throw new ArgumentException("--variable requires --decoration <file>");
        }

        return SbomDecoration.Load(path, variables);
    }

    /// <summary>
    ///     Parses the value of <c>--format</c>.
    /// </summary>
    /// <param name="value">The value, or null for the default.</param>
    /// <returns>The formats to write.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is not <c>cyclonedx</c>, <c>spdx</c> or <c>all</c>.</exception>
    private static SbomFormat[] ParseFormats(string? value) =>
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
    ///     Parses an <c>--assets</c> value: <c>path[;tfm=a[,b]][;rid=r]</c>.
    /// </summary>
    /// <param name="spec">The value.</param>
    /// <returns>The binding; a spec without <c>tfm=</c> has no target frameworks, which the generator reports.</returns>
    /// <exception cref="ArgumentException">Thrown when the path is empty or a part is not <c>tfm=</c> or <c>rid=</c>.</exception>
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
            else
            {
                throw new ArgumentException($"--assets part '{part}' must be tfm=<tfm>[,<tfm>] or rid=<rid>");
            }
        }

        return new SbomAssetsBinding
        {
            Path = path,
            TargetFrameworks = frameworks,
            RuntimeIdentifier = string.IsNullOrEmpty(runtimeIdentifier) ? null : runtimeIdentifier
        };
    }
}
