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

using System.Reflection;
using DemaConsulting.SbomMark.Tool.Cli;
using DemaConsulting.SbomMark.Tool.Commands;
using DemaConsulting.SbomMark.Tool.SelfTest;

namespace DemaConsulting.SbomMark.Tool;

/// <summary>
///     Main program entry point for the SbomMark.
/// </summary>
internal static class Program
{
    /// <summary>
    ///     Gets the application version string.
    /// </summary>
    /// <remarks>
    ///     The version is read from the <see cref="AssemblyInformationalVersionAttribute"/> via
    ///     reflection on every access. There is no caching; callers that need the value more than
    ///     once should store the result locally.
    /// </remarks>
    public static string Version
    {
        get
        {
            // Get the assembly containing this program
            var assembly = typeof(Program).Assembly;

            // Try to get version from assembly attributes, fallback to AssemblyVersion, or default to 0.0.0
            return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                   ?? assembly.GetName().Version?.ToString()
                   ?? "0.0.0";
        }
    }

    /// <summary>
    ///     Main entry point for the SbomMark.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Exit code: 0 for success, non-zero for failure (1; the <c>validate</c> command returns 2 for a usage error).</returns>
    /// <exception cref="Exception">Thrown when an unexpected error occurs; re-thrown after writing to stderr.</exception>
    /// <remarks>
    ///     <para>
    ///         The <c>help</c> command is answered first, by <see cref="HelpCommand"/>, before the
    ///         command-line options are parsed: <c>help</c> is a command and not an option, so
    ///         <see cref="Context.Create"/> would reject it. Its exit code is returned as is.
    ///     </para>
    ///     <para>
    ///         Expected failures (see <see cref="IsExpectedError"/>) have their messages written to
    ///         stderr as <c>Error: {message}</c>, and exit code 1 (2 for the <c>validate</c> command, see
    ///         <see cref="ExitCodeOfExpectedError"/>) is returned without a stack trace. Any
    ///         other exception is written to stderr and then re-thrown so that the runtime can record it
    ///         in event logs.
    ///     </para>
    /// </remarks>
    public static int Main(string[] args)
    {
        try
        {
            // Answer the help command before the options are parsed
            if (HelpCommand.Default.TryRun(args, out var helpExitCode))
            {
                return helpExitCode;
            }

            // Create context from command-line arguments
            using var context = Context.Create(args);

            // Run the program logic
            Run(context);

            // Return the exit code from the context
            return context.ExitCode;
        }
        catch (Exception ex) when (IsExpectedError(ex))
        {
            // Print expected failures (bad arguments, file or data problems) and return error code
            Console.Error.WriteLine($"Error: {ex.Message}");
            return ExitCodeOfExpectedError(args);
        }
        catch (Exception ex)
        {
            // Print unexpected exceptions and re-throw to generate event logs
            Console.Error.WriteLine($"Unexpected error: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    ///     Determines whether an exception is an expected failure that is reported as a plain error.
    /// </summary>
    /// <param name="ex">The exception that reached <see cref="Main"/>. Must not be null.</param>
    /// <returns>
    ///     <see langword="true"/> for argument and operation errors, file-system errors
    ///     (<see cref="IOException"/> and its subclasses, <see cref="UnauthorizedAccessException"/>,
    ///     <see cref="NotSupportedException"/> for an unsupported path format), and bad-data errors
    ///     (<see cref="FormatException"/>, <see cref="InvalidDataException"/>); otherwise
    ///     <see langword="false"/>.
    /// </returns>
    /// <remarks>
    ///     These failures come from what the user supplied (arguments, files, data), so a one-line
    ///     <c>Error:</c> message and exit code 1 serve the user better than a stack trace and a runtime
    ///     crash code. A tool that parses JSON, XML, or YAML, or uses the network, adds the parser
    ///     exceptions it uses (such as <c>JsonException</c>, <c>XmlException</c>, or <c>YamlException</c>)
    ///     and <c>HttpRequestException</c> to this list. Stateless and thread-safe.
    /// </remarks>
    internal static bool IsExpectedError(Exception ex) =>
        ex is ArgumentException
            or InvalidOperationException
            or IOException
            or UnauthorizedAccessException
            or NotSupportedException
            or FormatException
            or InvalidDataException;

    /// <summary>
    ///     Gets the exit code for an expected failure: 2 for a usage error of the <c>validate</c> command, and 1 for every other
    ///     command and for arguments that name no command.
    /// </summary>
    /// <param name="args">The command-line arguments of the run that failed. Must not be null.</param>
    /// <returns>The exit code.</returns>
    /// <remarks>
    ///     The <c>validate</c> command has its own contract (0 valid, 1 invalid, 2 usage error, see decision D81), so it can
    ///     tell a document that does not conform from a call that was wrong or a file that cannot be read. The choice rests
    ///     on the command word of the arguments, never on a path or an option value. Self-validation (<c>--validate</c>) and
    ///     every other command keep exit code 1. Stateless and thread-safe.
    /// </remarks>
    internal static int ExitCodeOfExpectedError(string[] args) =>
        string.Equals(Context.TryFindCommand(args), ValidateCommand.Name, StringComparison.Ordinal)
            ? ValidateCommand.UsageExitCode
            : 1;

    /// <summary>
    ///     Runs the program logic based on the provided context.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <remarks>
    ///     Dispatch is priority-ordered: version check first, then help, then self-validation, then the
    ///     command, then main tool logic. Only the highest-priority matching action is executed per invocation.
    ///     The banner is printed for every action except the version query and a command, whose standard
    ///     output may be a generated document. A results file is written only by self-validation, so
    ///     <c>--results</c> without <c>--validate</c> is refused before anything else happens.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when a results file is named without <c>--validate</c>.</exception>
    public static void Run(Context context)
    {
        // A results file that no action writes would be silently ignored, so it is a usage error
        if (context.ResultsFile != null && !context.Validate)
        {
            throw new ArgumentException("--results (--result) can only be used with --validate");
        }

        // Priority 1: Version query
        if (context.Version)
        {
            context.WriteLine(Version);
            return;
        }

        // Print the application banner; a command may write a document to standard output, so it prints none
        if (context.Command == null || context.Help || context.Validate)
        {
            PrintBanner(context);
        }

        // Priority 2: Help
        if (context.Help)
        {
            PrintHelp(context);
            return;
        }

        // Priority 3: Self-Validation
        if (context.Validate)
        {
            Validation.Run(context);
            return;
        }

        // Priority 4: Commands
        if (context.Command != null)
        {
            RunCommand(context);
            return;
        }

        // Priority 5: Main tool functionality
        RunToolLogic(context);
    }

    /// <summary>
    ///     Runs the command that the context names.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    private static void RunCommand(Context context)
    {
        switch (context.Command)
        {
            case GenerateCommand.Name:
                GenerateCommand.Run(context);
                break;

            case ReportCommand.Name:
                ReportCommand.Run(context);
                break;

            case CheckCommand.Name:
                CheckCommand.Run(context);
                break;

            case VerifyCommand.Name:
                VerifyCommand.Run(context);
                break;

            case ExtractCommand.Name:
                ExtractCommand.Run(context);
                break;

            case ValidateCommand.Name:
                ValidateCommand.Run(context);
                break;

            default:
                // The parser accepts only the commands above; this guards a command added to it but not here
                throw new ArgumentException($"Unknown command '{context.Command}'");
        }
    }

    /// <summary>
    ///     Prints the application banner.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintBanner(Context context)
    {
        context.WriteLine($"SbomMark version {Version}");
        context.WriteLine("Copyright (c) DEMA Consulting");
        context.WriteLine("");
    }

    /// <summary>
    ///     Prints usage information, ending with a pointer to the built-in help topics.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintHelp(Context context)
    {
        // A command with its own help card prints that card; the usage of the whole tool would hide its options
        if (context.Command != null && HelpCommand.RenderTopic(context.Command) is { } card)
        {
            context.WriteLine(card);
            return;
        }

        context.WriteLine($"Usage: {HelpCommand.ToolName} [options]");
        context.WriteLine($"       {HelpCommand.ToolName} generate --nupkg <file> [--assets <file> [--framework <tfm>] [--runtime <rid>]] [--output <dir> [--output-name <pattern>]] [--verbose] [--conformance-report <file>] [--conformance-fail-on <none|warning|error>] [options]");
        context.WriteLine($"       {HelpCommand.ToolName} generate --folder <dir> --subject-name <name> --subject-version <version> [options]");
        context.WriteLine($"       {HelpCommand.ToolName} generate --msi <file> --subject-name <name> --subject-version <version> [options]");
        context.WriteLine($"       {HelpCommand.ToolName} report <sbom|nupkg> [--output <md>] [options]");
        context.WriteLine($"       {HelpCommand.ToolName} check <sbom|nupkg> [--profile <name>] [--policy <file>] [options]");
        context.WriteLine($"       {HelpCommand.ToolName} validate <file>... [--profile <name>]...");
        context.WriteLine($"       {HelpCommand.ToolName} verify <nupkg> [--sbom <file>]");
        context.WriteLine($"       {HelpCommand.ToolName} extract <nupkg> --output <dir> [--format <cyclonedx|spdx|all>] [--namespace-base <uri>]");
        context.WriteLine($"       {HelpCommand.ToolName} help [topic]");
        context.WriteLine("");
        context.WriteLine("Options:");
        context.WriteLine("  -v, --version              Display version information");
        context.WriteLine("  -?, -h, --help             Display this help message");
        context.WriteLine("  --silent                   Suppress console output");
        context.WriteLine("  --validate                 Run self-validation");
        context.WriteLine("  --results, --result <file> Write validation results to file (.trx or .xml)");
        context.WriteLine("  --depth <#>                Set heading depth for markdown output (default: 1)");
        context.WriteLine("  --log <file>               Write output to log file");
        context.WriteLine("  --msbuild-diagnostics      Print diagnostics in the MSBuild canonical format");
        context.WriteLine("  @<file>                    Read arguments from a response file, one per line");
        context.WriteLine("");
        context.WriteLine("Commands:");
        context.WriteLine("  generate                   Write the CycloneDX and SPDX SBOMs of a .nupkg package or a folder");
        context.WriteLine("  report                     Write the dependency report or the third-party notices");
        context.WriteLine("  check                      Check an SBOM against conformance profiles and a license policy");
        context.WriteLine("  validate                   Validate SBOM files against the official CycloneDX and SPDX schemas");
        context.WriteLine("  verify                     Check that the SBOMs of a package still describe its files");
        context.WriteLine("  extract                    Write the SBOMs of a final package as files with the package hash");
        context.WriteLine("");
        context.WriteLine(HelpCommand.Default.Footer);
    }

    /// <summary>
    ///     Runs the main tool logic.
    /// </summary>
    /// <remarks>
    ///     Reached when no command, version, help, or validation was requested: the tool reports the version of
    ///     the core library it uses and points to the commands.
    /// </remarks>
    /// <param name="context">The context containing command line arguments and program state.</param>
    private static void RunToolLogic(Context context)
    {
        context.WriteLine($"SbomMark core library version {SbomMarkLibrary.Version}");
        context.WriteLine($"No command was given. Run '{HelpCommand.ToolName} help' for the commands and options.");
    }
}
