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

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     The options that <c>generate</c> and <c>check</c> share: <c>--decoration</c> with its <c>--variable</c> and
///     <c>--variable-file</c>, and <c>--waive</c> (issue 101).
/// </summary>
/// <remarks>
///     Both commands give the caller's waivers to the library the same way, so that a <c>check</c> that is given the
///     decoration files and <c>--waive</c> options of a <c>generate</c> run applies the same waivers. The parsing lives
///     here once. Stateless and thread-safe.
/// </remarks>
internal static class CommandOptions
{
    /// <summary>
    ///     The keys of a <c>--waive</c> value.
    /// </summary>
    private static readonly string[] WaiverKeys = ["rule", "component", "reason", "reviewed-by", "until"];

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
    internal static IReadOnlyList<SbomDecoration> LoadDecorations(Context context)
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
    ///     Builds the variables of decorations: the variable files in order (a later file wins), then the assignments,
    ///     which win over every file (decision D37).
    /// </summary>
    /// <param name="files">The variable files.</param>
    /// <param name="assignments">The <c>name=value</c> assignments.</param>
    /// <param name="option">The option, for the message.</param>
    /// <returns>The variables.</returns>
    /// <exception cref="ArgumentException">Thrown when an assignment is not <c>name=value</c>.</exception>
    /// <exception cref="SbomException">Thrown with SBM4001 to SBM4010 when a variable file is invalid.</exception>
    internal static Dictionary<string, string> BuildVariables(IEnumerable<string> files, IEnumerable<string> assignments, string option)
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
    ///     Parses the value of <c>--waive</c>:
    ///     <c>rule=&lt;SBMnnnn&gt;&amp;component=&lt;component&gt;&amp;reason=&lt;text&gt;[&amp;reviewed-by=&lt;name&gt;][&amp;until=&lt;yyyy-MM-dd&gt;]</c>,
    ///     in which every value is percent-encoded, so that free text may hold <c>;</c>, <c>&amp;</c>, <c>=</c> and
    ///     <c>%</c>. The component is <c>subject</c>, a decoration component id, <c>purl:&lt;purl&gt;</c> or a package id
    ///     (issue 101).
    /// </summary>
    /// <param name="spec">The option value.</param>
    /// <returns>The waiver; the library checks the values and resolves the component (SBM4005, SBM4006, SBM4009).</returns>
    /// <exception cref="ArgumentException">Thrown when a part is empty (a leading, trailing or doubled <c>&amp;</c>), is not <c>rule=</c>, <c>component=</c>, <c>reason=</c>, <c>reviewed-by=</c> or <c>until=</c>, or is repeated.</exception>
    internal static SbomWaiver ParseWaiver(string spec)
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
}
