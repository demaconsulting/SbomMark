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

using DemaConsulting.SbomMark.Tool.Utilities;

namespace DemaConsulting.SbomMark.Tool.Cli;

/// <summary>
///     Context class that handles command-line arguments and program output.
/// </summary>
internal sealed class Context : IDisposable
{
    /// <summary>
    ///     Log file stream writer (if logging is enabled).
    /// </summary>
    private StreamWriter? _logWriter;

    /// <summary>
    ///     Indicates whether errors have been reported.
    /// </summary>
    private bool _hasErrors;

    /// <summary>
    ///     Gets a value indicating whether the version flag was specified.
    /// </summary>
    public bool Version { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the help flag was specified.
    /// </summary>
    public bool Help { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the silent flag was specified.
    /// </summary>
    public bool Silent { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the validate flag was specified.
    /// </summary>
    public bool Validate { get; private init; }

    /// <summary>
    ///     Gets the validation results file path.
    /// </summary>
    public string? ResultsFile { get; private init; }

    /// <summary>
    ///     Gets the heading depth for markdown output (default is 1).
    /// </summary>
    public int HeadingDepth { get; private init; } = 1;

    /// <summary>
    ///     Gets a value indicating whether diagnostics are printed in the MSBuild canonical format.
    /// </summary>
    public bool MsbuildDiagnostics { get; private init; }

    /// <summary>
    ///     Gets the command that the arguments name (<c>generate</c> or <c>report</c>), or null when there is none.
    /// </summary>
    public string? Command { get; private init; }

    /// <summary>
    ///     Gets the positional arguments that follow the command, in order.
    /// </summary>
    public IReadOnlyList<string> Arguments { get; private init; } = [];

    /// <summary>
    ///     Gets the proposed exit code for the application (0 for success, 1 for errors).
    /// </summary>
    public int ExitCode => _hasErrors ? 1 : 0;

    /// <summary>
    ///     The values of the options of the command, by option name, in the order given.
    /// </summary>
    private Dictionary<string, List<string>> _optionValues = [];

    /// <summary>
    ///     The options of the command that were given without a value.
    /// </summary>
    private HashSet<string> _flags = [];

    /// <summary>
    ///     Private constructor - use Create factory method instead.
    /// </summary>
    private Context()
    {
    }

    /// <summary>
    ///     Creates a Context instance from command-line arguments.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>A new Context instance.</returns>
    /// <remarks>
    ///     An argument that starts with <c>@</c> is replaced by the arguments of the response file it names
    ///     before the arguments are parsed; see <see cref="ExpandResponseFiles"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when arguments are invalid or a response file is missing.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the specified log file cannot be opened.</exception>
    public static Context Create(string[] args)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(args);

        var parser = new ArgumentParser();
        parser.ParseArguments(ExpandResponseFiles(args));

        var result = new Context
        {
            Version = parser.Version,
            Help = parser.Help,
            Silent = parser.Silent,
            Validate = parser.Validate,
            ResultsFile = parser.ResultsFile,
            HeadingDepth = parser.HeadingDepth,
            MsbuildDiagnostics = parser.MsbuildDiagnostics,
            Command = parser.Command,
            Arguments = parser.Arguments,
            _optionValues = parser.OptionValues,
            _flags = parser.Flags
        };

        // Open log file if specified
        if (parser.LogFile != null)
        {
            result.OpenLogFile(parser.LogFile);
        }

        return result;
    }

    /// <summary>
    ///     The deepest nesting of response files that <see cref="ExpandResponseFiles"/> follows.
    /// </summary>
    private const int MaxResponseFileDepth = 8;

    /// <summary>
    ///     The name that the MSBuild canonical diagnostic format uses as its origin.
    /// </summary>
    private const string DiagnosticOrigin = "SbomMark";

    /// <summary>
    ///     Gets the last value that was given for an option of the command.
    /// </summary>
    /// <param name="name">The option name, such as <c>--output</c>.</param>
    /// <returns>The value, or null when the option was not given.</returns>
    public string? GetOption(string name) =>
        _optionValues.TryGetValue(name, out var values) ? values[^1] : null;

    /// <summary>
    ///     Gets every value that was given for an option of the command, in the order given.
    /// </summary>
    /// <param name="name">The option name, such as <c>--assets</c>.</param>
    /// <returns>The values; empty when the option was not given.</returns>
    public IReadOnlyList<string> GetOptions(string name) =>
        _optionValues.TryGetValue(name, out var values) ? values : [];

    /// <summary>
    ///     Gets a value indicating whether an option of the command was given without a value.
    /// </summary>
    /// <param name="name">The option name, such as <c>--notices</c>.</param>
    /// <returns><see langword="true"/> when the option was given; otherwise <see langword="false"/>.</returns>
    public bool HasFlag(string name) => _flags.Contains(name);

    /// <summary>
    ///     Finds the command that arguments name without creating a context, and without failing.
    /// </summary>
    /// <param name="args">The command-line arguments, response files included.</param>
    /// <returns>
    ///     The command, or null when the arguments name none or cannot be read (an unknown command, an option before the
    ///     command that is not a global option, a response file that is missing).
    /// </returns>
    /// <remarks>
    ///     <see cref="Program.Main"/> uses it to choose the exit code of a usage error, which the <c>validate</c>
    ///     command reports as 2 while every other command reports 1. It makes that choice from the command word and not
    ///     from any path or option value, and it reads the same arguments that <see cref="Create"/> parses.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="args"/> is null.</exception>
    public static string? TryFindCommand(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        try
        {
            return ArgumentParser.FindCommand(ExpandResponseFiles(args));
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // The arguments are invalid: Create reports why, and no command decides the exit code
            return null;
        }
    }

    /// <summary>
    ///     Replaces every argument that starts with <c>@</c> by the arguments of the response file it names.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The arguments with the response files expanded.</returns>
    /// <remarks>
    ///     A response file holds one argument per line, exactly as the line reads after leading and trailing blanks
    ///     are removed, so values with blanks need no quoting. Empty lines and lines that start with <c>#</c> are
    ///     ignored. A line that starts with <c>@</c> names another response file, whose relative path is relative
    ///     to the folder of the file that names it; nesting is limited to <see cref="MaxResponseFileDepth"/>
    ///     levels. An argument that starts with <c>@@</c> is the literal argument without its first <c>@</c>.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when a response file is missing or nests too deeply.</exception>
    private static string[] ExpandResponseFiles(string[] args)
    {
        // Skip the work when there is nothing to expand, which is the common case
        if (!args.Any(arg => arg.StartsWith('@')))
        {
            return args;
        }

        var expanded = new List<string>();
        ExpandInto(args, null, 0, expanded);
        return [.. expanded];
    }

    /// <summary>
    ///     Appends arguments to a list, expanding the response files among them.
    /// </summary>
    /// <param name="arguments">The arguments to append.</param>
    /// <param name="baseDirectory">The folder that relative response file paths are relative to, or null for the current folder.</param>
    /// <param name="depth">The nesting level of the arguments, 0 for the command line.</param>
    /// <param name="result">The list that receives the arguments.</param>
    /// <exception cref="ArgumentException">Thrown when a response file is missing or nests too deeply.</exception>
    private static void ExpandInto(IEnumerable<string> arguments, string? baseDirectory, int depth, List<string> result)
    {
        foreach (var argument in arguments)
        {
            if (argument.StartsWith("@@", StringComparison.Ordinal))
            {
                result.Add(argument[1..]);
            }
            else if (argument.StartsWith('@'))
            {
                ExpandResponseFile(argument[1..], baseDirectory, depth, result);
            }
            else
            {
                result.Add(argument);
            }
        }
    }

    /// <summary>
    ///     Appends the arguments of one response file to a list, expanding the response files among them.
    /// </summary>
    /// <param name="path">The path of the response file, without the leading <c>@</c>.</param>
    /// <param name="baseDirectory">The folder that a relative path is relative to, or null for the current folder.</param>
    /// <param name="depth">The nesting level of the argument that names the file, 0 for the command line.</param>
    /// <param name="result">The list that receives the arguments.</param>
    /// <exception cref="ArgumentException">Thrown when the file name is empty, the file is missing, or it nests too deeply.</exception>
    private static void ExpandResponseFile(string path, string? baseDirectory, int depth, List<string> result)
    {
        if (path.Length == 0)
        {
            throw new ArgumentException("@ requires a response file name");
        }

        if (depth >= MaxResponseFileDepth)
        {
            throw new ArgumentException($"Response file '{path}' is nested more than {MaxResponseFileDepth} levels deep");
        }

        var fullPath = Path.GetFullPath(path, baseDirectory ?? Directory.GetCurrentDirectory());
        if (!File.Exists(fullPath))
        {
            throw new ArgumentException($"Response file '{path}' was not found");
        }

        var lines = File.ReadAllLines(fullPath)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'));
        ExpandInto(lines, Path.GetDirectoryName(fullPath), depth + 1, result);
    }

    /// <summary>
    ///     Opens the log file for writing
    /// </summary>
    /// <param name="logFile">Log file path</param>
    /// <remarks>
    ///     The folder of the log file is created when it does not exist.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the folder cannot be created or the file cannot be opened.
    /// </exception>
    private void OpenLogFile(string logFile)
    {
        try
        {
            // Create the folder of the log file when it does not exist
            PathHelpers.CreateParentDirectory(logFile);

            // Open with AutoFlush enabled so log entries are immediately written to disk
            // even if the application terminates unexpectedly before Dispose is called
            _logWriter = new StreamWriter(logFile, append: false) { AutoFlush = true };
        }
        // Generic catch is justified here to wrap any file system exception with context, which Main
        // then reports as an expected 'Error:' line with exit code 1. Expected exceptions from
        // PathHelpers.CreateParentDirectory and the open are IOException, UnauthorizedAccessException,
        // NotSupportedException, and ArgumentException (a malformed path, such as one with a NUL character).
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to open log file '{logFile}': {ex.Message}", ex);
        }
    }

    /// <summary>
    ///     Helper class for parsing command-line arguments
    /// </summary>
    private sealed class ArgumentParser
    {
        /// <summary>
        ///     The options that take a value in every command, or without a command.
        /// </summary>
        private static readonly HashSet<string> GlobalValueOptions =
        [
            with(StringComparer.Ordinal),
            "--log",
            "--results", "--result",
            "--depth"
        ];

        /// <summary>
        ///     The options that take no value in every command, or without a command.
        /// </summary>
        private static readonly HashSet<string> GlobalFlags =
        [
            with(StringComparer.Ordinal),
            "-v", "--version",
            "-?", "-h", "--help",
            "--silent",
            "--validate",
            "--msbuild-diagnostics"
        ];

        /// <summary>
        ///     The commands, each with the options that only it accepts: those that take a value, and those that
        ///     do not.
        /// </summary>
        /// <remarks>
        ///     <c>--build-dependencies</c> takes a value for <c>generate</c> and none for <c>report</c>, so the
        ///     options of a command can only be recognized once the command is known.
        /// </remarks>
        private static readonly Dictionary<string, (HashSet<string> Values, HashSet<string> Flags)> CommandOptions =
            new(StringComparer.Ordinal)
            {
                ["generate"] = (
                    new HashSet<string>(StringComparer.Ordinal)
                    {
                        "--nupkg", "--assets", "--framework", "--runtime", "--kind", "--supplier", "--author", "--author-url", "--author-email",
                        "--manufacturer-url", "--published-project", "--detector", "--package-folder", "--assembly-name", "--format", "--output", "--output-name", "--timestamp",
                        "--deterministic-timestamp", "--namespace-base", "--build-dependencies", "--decoration",
                        "--variable", "--conformance", "--expected-name", "--expected-version", "--report-file", "--notices-file",
                        "--report-group", "--report-dependencies", "--notices-depth",
                        "--folder", "--subject-name", "--subject-version", "--subject-license", "--subject-purl", "--subject-url", "--msi", "--fallback-folder",
                        "--packages-config", "--packages-dir", "--input-sbom", "--variable-file", "--conclude-license",
                        "--project-license", "--upstream-conformance", "--exclude-package", "--conformance-report", "--conformance-fail-on",
                        "--waive"
                    },
                    new HashSet<string>(StringComparer.Ordinal)
                    {
                        "--random-identity", "--conclude-from-declared", "--embed", "--embed-notices", "--msi-payload",
                        "--report-third-party-only", "--report-build-dependencies", "--report-purl", "--trust-assets-package-folders",
                        "--conformance-include-excluded", "--exclude-implicit-packages", "--verbose"
                    }),
                ["report"] = (
                    new HashSet<string>(StringComparer.Ordinal) { "--output", "--title", "--group", "--dependencies" },
                    new HashSet<string>(StringComparer.Ordinal) { "--notices", "--third-party-only", "--build-dependencies", "--purl" }),
                ["check"] = (
                    new HashSet<string>(StringComparer.Ordinal)
                    {
                        "--profile", "--policy", "--report", "--fail-on", "--upstream-conformance",
                        "--waive", "--decoration", "--variable", "--variable-file"
                    },
                    new HashSet<string>(StringComparer.Ordinal) { "--include-excluded" }),
                ["verify"] = (
                    new HashSet<string>(StringComparer.Ordinal) { "--sbom" },
                    new HashSet<string>(StringComparer.Ordinal)),
                ["extract"] = (
                    new HashSet<string>(StringComparer.Ordinal) { "--output", "--format", "--namespace-base" },
                    new HashSet<string>(StringComparer.Ordinal)),
                ["validate"] = (
                    new HashSet<string>(StringComparer.Ordinal) { "--profile" },
                    new HashSet<string>(StringComparer.Ordinal))
            };

        /// <summary>
        ///     Every option name the parser accepts; built from the global options and <see cref="CommandOptions"/>,
        ///     and kept in step with <see cref="ParseArgument"/>.
        /// </summary>
        /// <remarks>
        ///     An option that takes a value must not swallow another option of the tool as that value
        ///     (for example <c>--log --silent</c>), so the next token is checked against this exact list.
        ///     Other values that start with <c>-</c> are still accepted.
        /// </remarks>
        private static readonly HashSet<string> KnownOptions = CreateKnownOptions();

        /// <summary>
        ///     Indicates whether the command word was already consumed by the parsing loop.
        /// </summary>
        private bool _commandConsumed;

        /// <summary>
        ///     Gets a value indicating whether the version flag was specified.
        /// </summary>
        public bool Version { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the help flag was specified.
        /// </summary>
        public bool Help { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the silent flag was specified.
        /// </summary>
        public bool Silent { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the validate flag was specified.
        /// </summary>
        public bool Validate { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether diagnostics are printed in the MSBuild canonical format.
        /// </summary>
        public bool MsbuildDiagnostics { get; private set; }

        /// <summary>
        ///     Gets the log file path.
        /// </summary>
        public string? LogFile { get; private set; }

        /// <summary>
        ///     Gets the validation results file path.
        /// </summary>
        public string? ResultsFile { get; private set; }

        /// <summary>
        ///     Gets the heading depth for markdown output.
        /// </summary>
        public int HeadingDepth { get; private set; } = 1;

        /// <summary>
        ///     Gets the command, or null when the arguments name none.
        /// </summary>
        public string? Command { get; private set; }

        /// <summary>
        ///     Gets the positional arguments that follow the command.
        /// </summary>
        public List<string> Arguments { get; } = [];

        /// <summary>
        ///     Gets the values of the options of the command, by option name.
        /// </summary>
        public Dictionary<string, List<string>> OptionValues { get; } = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     Gets the options of the command that were given without a value.
        /// </summary>
        public HashSet<string> Flags { get; } = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     Parses command-line arguments
        /// </summary>
        /// <param name="args">Command-line arguments.</param>
        /// <exception cref="ArgumentException">Thrown when an argument is not valid.</exception>
        public void ParseArguments(string[] args)
        {
            // Validate input
            ArgumentNullException.ThrowIfNull(args);

            // The command decides which options are valid, so it is found before any option is parsed
            Command = FindCommand(args);

            int i = 0;
            while (i < args.Length)
            {
                var arg = args[i++];
                i = ParseArgument(arg, args, i);
            }
        }

        /// <summary>
        ///     Creates the list of every option name the parser accepts.
        /// </summary>
        /// <returns>The global option names and the option names of every command.</returns>
        private static HashSet<string> CreateKnownOptions()
        {
            var options = new HashSet<string>(GlobalValueOptions, StringComparer.Ordinal);
            options.UnionWith(GlobalFlags);
            foreach (var (values, flags) in CommandOptions.Values)
            {
                options.UnionWith(values);
                options.UnionWith(flags);
            }

            return options;
        }

        /// <summary>
        ///     Finds the command: the first argument that is neither an option nor the value of a global option.
        /// </summary>
        /// <param name="args">Command-line arguments.</param>
        /// <returns>The command, or null when there is none.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when that argument is not a known command, or an option before it is not a global option.
        /// </exception>
        internal static string? FindCommand(string[] args)
        {
            var i = 0;
            while (i < args.Length)
            {
                var arg = args[i];
                if (GlobalValueOptions.Contains(arg))
                {
                    // Skip the option and its value
                    i += 2;
                }
                else if (GlobalFlags.Contains(arg))
                {
                    i++;
                }
                else if (arg.StartsWith('-'))
                {
                    // Only global options may come before the command; the options of a command follow it
                    throw new ArgumentException($"Unsupported argument '{arg}'");
                }
                else
                {
                    return CommandOptions.ContainsKey(arg)
                        ? arg
                        : throw new ArgumentException($"Unknown command '{arg}'");
                }
            }

            return null;
        }

        /// <summary>
        ///     Parses a single argument
        /// </summary>
        /// <param name="arg">Argument to parse</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>Updated index</returns>
        private int ParseArgument(string arg, string[] args, int index)
        {
            switch (arg)
            {
                case "-v":
                case "--version":
                    Version = true;
                    return index;

                case "-?":
                case "-h":
                case "--help":
                    Help = true;
                    return index;

                case "--silent":
                    Silent = true;
                    return index;

                case "--validate":
                    Validate = true;
                    return index;

                case "--msbuild-diagnostics":
                    MsbuildDiagnostics = true;
                    return index;

                case "--log":
                    LogFile = GetRequiredStringArgument(arg, args, index, "a filename argument");
                    return index + 1;

                case "--results":
                case "--result":
                    ResultsFile = GetRequiredStringArgument(arg, args, index, "a results filename argument");
                    return index + 1;

                case "--depth":
                    HeadingDepth = GetRequiredIntArgument(arg, args, index, "a heading depth argument", 1, 6);
                    return index + 1;

                default:
                    return ParseCommandArgument(arg, args, index);
            }
        }

        /// <summary>
        ///     Parses an argument that is the command word, a positional argument, or an option of the command.
        /// </summary>
        /// <param name="arg">Argument to parse</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>Updated index</returns>
        /// <exception cref="ArgumentException">Thrown when the argument is not valid for the command.</exception>
        private int ParseCommandArgument(string arg, string[] args, int index)
        {
            if (Command != null && !arg.StartsWith('-'))
            {
                // The first word is the command itself; the report and check commands take their input after it
                if (!_commandConsumed)
                {
                    _commandConsumed = true;
                    return index;
                }

                if (Command is "report" or "check" or "verify" or "extract" or "validate")
                {
                    Arguments.Add(arg);
                    return index;
                }
            }
            else if (Command != null)
            {
                var (values, flags) = CommandOptions[Command];
                if (values.Contains(arg))
                {
                    var value = GetRequiredStringArgument(arg, args, index, "a value");
                    if (!OptionValues.TryGetValue(arg, out var list))
                    {
                        list = [];
                        OptionValues[arg] = list;
                    }

                    list.Add(value);
                    return index + 1;
                }

                if (flags.Contains(arg))
                {
                    Flags.Add(arg);
                    return index;
                }
            }

            // No parameter name: Program prints the message, which must not end in "(Parameter 'args')"
            throw new ArgumentException($"Unsupported argument '{arg}'");
        }

        /// <summary>
        ///     Gets a required string argument value
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <param name="description">Description of what's required</param>
        /// <returns>Argument value</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when the value is missing or is one of the tool's own option names.
        /// </exception>
        private static string GetRequiredStringArgument(string arg, string[] args, int index, string description)
        {
            // A missing value, or another option of the tool in its place, is a missing value
            if (index >= args.Length || KnownOptions.Contains(args[index]))
            {
                throw new ArgumentException($"{arg} requires {description}");
            }

            return args[index];
        }

        /// <summary>
        ///     Gets a required integer argument value
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <param name="description">Description of what's required</param>
        /// <param name="min">Minimum valid value (inclusive)</param>
        /// <param name="max">Maximum valid value (inclusive)</param>
        /// <returns>Argument value as an integer in [min, max]</returns>
        private static int GetRequiredIntArgument(string arg, string[] args, int index, string description, int min = 1, int max = int.MaxValue)
        {
            var value = GetRequiredStringArgument(arg, args, index, description);
            if (!int.TryParse(value, out var result) || result < min || result > max)
            {
                throw new ArgumentException($"{arg} requires an integer between {min} and {max} for {description}");
            }

            return result;
        }
    }

    /// <summary>
    ///     Writes a line of output to the console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The message to write.</param>
    /// <remarks>
    ///     Output is written to stdout. When <see cref="Silent"/> is <c>true</c>, stdout output is
    ///     suppressed, but the message is still written to the log file when one is open.
    /// </remarks>
    public void WriteLine(string message)
    {
        // Write to console unless silent mode is enabled
        if (!Silent)
        {
            Console.WriteLine(message);
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Writes an error message to the error console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The error message to write.</param>
    /// <remarks>
    ///     <c>_hasErrors</c> is set to <c>true</c> unconditionally, so <see cref="ExitCode"/> will
    ///     return 1 regardless of whether <see cref="Silent"/> suppresses the console output.
    ///     Stderr output is suppressed when <see cref="Silent"/> is <c>true</c>, but the message
    ///     is still written to the log file when one is open.
    /// </remarks>
    public void WriteError(string message)
    {
        // Mark that we have encountered errors
        _hasErrors = true;

        // Write to error console unless silent mode is enabled
        if (!Silent)
        {
            var previousColor = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Error.WriteLine(message);
            Console.ForegroundColor = previousColor;
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Writes text to the console and log file (if logging is enabled), without adding a line ending.
    /// </summary>
    /// <param name="text">The text to write, with its own line endings.</param>
    /// <remarks>
    ///     Used for generated documents, whose line endings must reach the output unchanged. Silent mode
    ///     suppresses the console output as for <see cref="WriteLine"/>.
    /// </remarks>
    public void WriteText(string text)
    {
        if (!Silent)
        {
            Console.Out.Write(text);
        }

        _logWriter?.Write(text);
    }

    /// <summary>
    ///     Writes a diagnostic of an SBOM operation, as an error, a warning, or an information line.
    /// </summary>
    /// <param name="diagnostic">The diagnostic.</param>
    /// <param name="useErrorStream">
    ///     <see langword="true"/> to write a warning or an information line to standard error, which keeps
    ///     standard output free for a generated document; an error always goes to standard error.
    /// </param>
    /// <remarks>
    ///     The line is <c>{severity} {code}: {message}</c>, with the location in parentheses after the message
    ///     when the diagnostic has one. In the MSBuild canonical format it is
    ///     <c>SbomMark : {severity} {code}: {message}</c>, which MSBuild logs as a warning or an error with its code
    ///     (an information line as a message). An error also sets <see cref="ExitCode"/> to 1.
    /// </remarks>
    public void WriteDiagnostic(SbomDiagnostic diagnostic, bool useErrorStream = false)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);

        var line = FormatDiagnostic(diagnostic);
        if (MsbuildDiagnostics)
        {
            line = $"{DiagnosticOrigin} : {line}";
        }

        if (diagnostic.Severity == SbomSeverity.Error)
        {
            WriteError(line);
        }
        else if (useErrorStream)
        {
            // A warning on standard error does not fail the run
            if (!Silent)
            {
                Console.Error.WriteLine(line);
            }

            _logWriter?.WriteLine(line);
        }
        else
        {
            WriteLine(line);
        }
    }

    /// <summary>
    ///     Formats a diagnostic as <c>severity CODE: message</c>, then <c> (location)</c> when it has a location and
    ///     <c> [clause]</c> when it has a clause of a specification.
    /// </summary>
    /// <param name="diagnostic">The diagnostic.</param>
    /// <returns>The line, without the MSBuild origin.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="diagnostic"/> is null.</exception>
    public static string FormatDiagnostic(SbomDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);

        var severity = diagnostic.Severity switch
        {
            SbomSeverity.Error => "error",
            SbomSeverity.Warning => "warning",
            _ => "info"
        };
        var line = $"{severity} {diagnostic.Code}: {diagnostic.Message}";
        if (diagnostic.Location != null)
        {
            line += $" ({diagnostic.Location})";
        }

        return diagnostic.Clause == null ? line : $"{line} [{diagnostic.Clause}]";
    }

    /// <summary>
    ///     Writes an error that has an SBM code but no <see cref="SbomDiagnostic"/>, because the tool found it itself.
    /// </summary>
    /// <param name="code">The code, such as <c>SBM6001</c>.</param>
    /// <param name="message">The message.</param>
    /// <remarks>
    ///     The line has the shape that <see cref="WriteDiagnostic"/> gives an error: <c>error {code}: {message}</c>,
    ///     with the MSBuild origin in front in the MSBuild canonical format. <see cref="ExitCode"/> becomes 1.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="code"/> or <paramref name="message"/> is null.</exception>
    public void WriteCodedError(string code, string message)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(message);

        var line = $"error {code}: {message}";
        WriteError(MsbuildDiagnostics ? $"{DiagnosticOrigin} : {line}" : line);
    }

    /// <summary>
    ///     Writes the diagnostics of a failed SBOM operation, or its message when it carries none.
    /// </summary>
    /// <param name="exception">The exception of the failed operation.</param>
    /// <param name="useErrorStream">See <see cref="WriteDiagnostic"/>.</param>
    /// <remarks>
    ///     The exception carries at least one error diagnostic, so <see cref="ExitCode"/> becomes 1.
    /// </remarks>
    public void WriteFailure(SbomException exception, bool useErrorStream = false)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception.Diagnostics.Count == 0)
        {
            WriteError(exception.Message);
            return;
        }

        foreach (var diagnostic in exception.Diagnostics)
        {
            WriteDiagnostic(diagnostic, useErrorStream);
        }
    }

    /// <summary>
    ///     Disposes resources used by the Context.
    /// </summary>
    public void Dispose()
    {
        // Close and dispose the log file writer if it exists
        _logWriter?.Dispose();
        _logWriter = null;
    }
}
