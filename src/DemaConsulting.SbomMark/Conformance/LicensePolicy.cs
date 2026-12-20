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


using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Conformance;

/// <summary>
///     A license policy: allow and deny lists of SPDX license identifiers, evaluated over the SPDX expression tree
///     of the license of each component.
/// </summary>
/// <remarks>
///     <para>
///         The policy file is YAML (schema <c>sbommark-license-policy/1</c>):
///         <c>allow</c> and <c>deny</c> are lists of license identifiers (a single identifier, <c>+</c> form,
///         <c>WITH</c> exception or <c>LicenseRef-</c> each); <c>noassertion</c> is <c>error</c>, <c>warning</c>
///         (the default) or <c>ignore</c>; <c>exceptions</c> lists components that the policy exempts, each with a
///         <c>match</c> and a <c>reason</c>. A <c>match</c> is a pattern with <c>*</c> and <c>?</c> wildcards, compared
///         case-insensitively with the component name, with <c>name@version</c> and with the package URL.
///     </para>
///     <para>
///         The license of a component is its concluded license when it has one, otherwise its declared license. An
///         <c>OR</c> expression passes when any branch passes and an <c>AND</c> expression when every term passes; a
///         term passes when it is not denied and, when the allow list is not empty, is allowed. An identifier matches
///         a list entry case-insensitively; a <c>WITH</c> term also matches the entry of its license without the
///         exception, and a <c>+</c> term also matches the <c>-or-later</c> identifier. A license of
///         <c>NOASSERTION</c> or <c>NONE</c> is handled by <c>noassertion</c>. The file is read as YAML 1.2 with the
///         bounded node model of <see cref="YamlLoader.Load"/> (at most 64 levels of nesting, aliases expanded to at
///         most 100,000 nodes, no repeated key, no tag outside the Core schema), so no YAML type is constructed and
///         every YAML failure is SBM7305 with its line and column. Instances are immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class LicensePolicy
{
    /// <summary>
    ///     The schema identifier that a policy file must declare.
    /// </summary>
    public const string SchemaId = "sbommark-license-policy/1";

    /// <summary>
    ///     The keys that a policy file may contain.
    /// </summary>
    private static readonly string[] Keys = ["schema", "allow", "deny", "noassertion", "exceptions"];

    /// <summary>
    ///     The allowed license identifiers in canonical spelling.
    /// </summary>
    private readonly List<string> _allow;

    /// <summary>
    ///     The denied license identifiers in canonical spelling.
    /// </summary>
    private readonly List<string> _deny;

    /// <summary>
    ///     The handling of a license of <c>NOASSERTION</c>: <c>SBM7303</c>, <c>SBM7304</c>, or null to ignore it.
    /// </summary>
    private readonly string? _noAssertionCode;

    /// <summary>
    ///     The exempted components.
    /// </summary>
    private readonly List<(Regex Pattern, string Reason)> _exceptions;

    /// <summary>
    ///     Initializes a new instance of the <see cref="LicensePolicy"/> class.
    /// </summary>
    /// <param name="allow">The allowed identifiers.</param>
    /// <param name="deny">The denied identifiers.</param>
    /// <param name="noAssertionCode">The code for a license of NOASSERTION, or null to ignore it.</param>
    /// <param name="exceptions">The exemptions.</param>
    private LicensePolicy(
        List<string> allow,
        List<string> deny,
        string? noAssertionCode,
        List<(Regex Pattern, string Reason)> exceptions)
    {
        _allow = allow;
        _deny = deny;
        _noAssertionCode = noAssertionCode;
        _exceptions = exceptions;
    }

    /// <summary>
    ///     Gets the number of exempted component patterns.
    /// </summary>
    public int ExceptionCount => _exceptions.Count;

    /// <summary>
    ///     Reads a policy file.
    /// </summary>
    /// <param name="path">The path of the YAML file.</param>
    /// <returns>The policy.</returns>
    /// <exception cref="SbomException">Thrown with SBM7305 when the file is missing or invalid.</exception>
    public static LicensePolicy Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!File.Exists(path))
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.InvalidLicensePolicy, "the file was not found", path, null);
        }

        string text;
        try
        {
            text = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.InvalidLicensePolicy, ex.Message, path, ex);
        }

        return Parse(text, path);
    }

    /// <summary>
    ///     Parses policy text.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <param name="source">The name of the source, for messages (usually the path).</param>
    /// <returns>The policy.</returns>
    /// <exception cref="SbomException">Thrown with SBM7305 when the text is not a valid policy.</exception>
    public static LicensePolicy Parse(string text, string source)
    {
        ArgumentNullException.ThrowIfNull(text);
        var root = ReadRoot(text, source);

        // Every key is known, and the schema is declared
        var unknownKeys = root.Entries
            .Select(entry => entry.Key.Value)
            .Where(name => !Keys.Contains(name, StringComparer.Ordinal))
            .Take(1)
            .ToList();
        if (unknownKeys.Count > 0)
        {
            throw Invalid(source, $"unknown key '{unknownKeys[0]}'; the keys are {string.Join(", ", Keys)}");
        }

        var schema = Scalar(source, root, "schema", true);
        if (schema != SchemaId)
        {
            throw Invalid(source, $"schema must be '{SchemaId}', not '{schema}'");
        }

        var allow = Identifiers(source, root, "allow");
        var deny = Identifiers(source, root, "deny");
        var noAssertionCode = (Scalar(source, root, "noassertion", false) ?? "warning") switch
        {
            "error" => "SBM7303",
            "warning" => "SBM7304",
            "ignore" => null,
            var other => throw Invalid(source, $"noassertion must be error, warning or ignore, not '{other}'"),
        };
        return new LicensePolicy(allow, deny, noAssertionCode, Exceptions(source, root));
    }

    /// <summary>
    ///     Evaluates the policy over the components of a model.
    /// </summary>
    /// <param name="model">The model; it is not modified.</param>
    /// <param name="maxExamples">The maximum number of components to name in one diagnostic.</param>
    /// <returns>One diagnostic per code, ordered by code; empty when every component passes.</returns>
    public IReadOnlyList<SbomDiagnostic> Evaluate(SbomModel model, int maxExamples)
    {
        ArgumentNullException.ThrowIfNull(model);
        var findings = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var component in model.Components.Values)
        {
            if (_exceptions.Any(e => Matches(e.Pattern, component)))
            {
                continue;
            }

            var license = component.ConcludedLicense.IsExpression ? component.ConcludedLicense : component.DeclaredLicense;
            var name = ConformanceRule.Describe(component);
            if (!license.IsExpression)
            {
                if (_noAssertionCode != null)
                {
                    Add(findings, _noAssertionCode, name);
                }

                continue;
            }

            var expression = license.Expression!;
            if (Passes(expression, leaf => !IsDenied(leaf) && IsAllowed(leaf)))
            {
                continue;
            }

            // A denial wins over a missing permission: the expression fails even when only the deny list applies
            var denied = !Passes(expression, leaf => !IsDenied(leaf));
            Add(findings, denied ? "SBM7301" : "SBM7302", $"{name} ({expression})");
        }

        return findings
            .Select(entry => RuleEngine.Aggregate(entry.Key, null, false, entry.Value, maxExamples))
            .ToList();
    }

    /// <summary>
    ///     Evaluates an expression tree: <c>OR</c> passes when either branch passes, <c>AND</c> when both do.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <param name="leafPasses">The test of one license term.</param>
    /// <returns>True when the expression passes.</returns>
    private static bool Passes(LicenseExpression expression, Func<LicenseExpression, bool> leafPasses)
    {
        if (expression is not CompoundExpression compound)
        {
            return leafPasses(expression);
        }

        return compound.Operator == LicenseOperator.Or
            ? Passes(compound.Left, leafPasses) || Passes(compound.Right, leafPasses)
            : Passes(compound.Left, leafPasses) && Passes(compound.Right, leafPasses);
    }

    /// <summary>
    ///     Checks whether a license term is on the deny list.
    /// </summary>
    /// <param name="leaf">The term.</param>
    /// <returns>True when it is denied.</returns>
    private bool IsDenied(LicenseExpression leaf) => OnList(_deny, leaf);

    /// <summary>
    ///     Checks whether a license term is permitted by the allow list; an empty list permits every term.
    /// </summary>
    /// <param name="leaf">The term.</param>
    /// <returns>True when it is allowed.</returns>
    private bool IsAllowed(LicenseExpression leaf) => _allow.Count == 0 || OnList(_allow, leaf);

    /// <summary>
    ///     Checks whether a license term is on a list.
    /// </summary>
    /// <param name="list">The list of identifiers.</param>
    /// <param name="leaf">The term.</param>
    /// <returns>True when the list holds the term, its license without the exception, or its <c>-or-later</c> form.</returns>
    private static bool OnList(List<string> list, LicenseExpression leaf)
    {
        var candidates = new List<string> { leaf.ToString() };
        var license = leaf is WithExpression with ? with.License : leaf;
        if (!ReferenceEquals(license, leaf))
        {
            candidates.Add(license.ToString());
        }

        if (license is LicenseIdExpression { OrLater: true } later)
        {
            candidates.Add(later.Id + "-or-later");
        }
        else if (license is LicenseIdExpression { Id: { } deprecated } && deprecated.EndsWith('+'))
        {
            // A deprecated identifier such as GPL-2.0+ is the listed identifier, and it means the same as its -or-later form
            candidates.Add(string.Concat(deprecated.AsSpan(0, deprecated.Length - 1), "-or-later"));
        }

        return candidates.Any(candidate => list.Contains(candidate, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Checks whether a component matches an exemption pattern.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="component">The component.</param>
    /// <returns>True when the pattern matches the name, the name and version, or the package URL.</returns>
    private static bool Matches(Regex pattern, Component component) =>
        pattern.IsMatch(component.Name) ||
        (component.Version != null && pattern.IsMatch(component.Name + "@" + component.Version)) ||
        (component.Purl != null && pattern.IsMatch(component.Purl));

    /// <summary>
    ///     Adds a finding to the list of its code.
    /// </summary>
    /// <param name="findings">The findings by code.</param>
    /// <param name="code">The code.</param>
    /// <param name="item">The finding.</param>
    private static void Add(SortedDictionary<string, List<string>> findings, string code, string item)
    {
        if (!findings.TryGetValue(code, out var list))
        {
            list = [];
            findings[code] = list;
        }

        list.Add(item);
    }

    /// <summary>
    ///     Reads the root mapping of the policy text.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <param name="source">The source name.</param>
    /// <returns>The root mapping.</returns>
    /// <exception cref="SbomException">
    ///     Thrown with SBM7305 when the text is not valid YAML within the bounds of the loader (the message names the
    ///     reason, the line and the column), or is not one YAML mapping.
    /// </exception>
    private static YamlMappingNode ReadRoot(string text, string source)
    {
        var document = YamlLoader.Load(text);
        if (document.Failure is { } failure)
        {
            throw Invalid(source, failure.Message);
        }

        if (document.DocumentCount != 1 || document.Root is not YamlMappingNode root)
        {
            throw Invalid(source, "the file must hold one YAML mapping");
        }

        return root;
    }

    /// <summary>
    ///     Reads a scalar value of the root mapping.
    /// </summary>
    /// <param name="source">The source name.</param>
    /// <param name="root">The root mapping.</param>
    /// <param name="key">The key.</param>
    /// <param name="required">Whether the key must be present.</param>
    /// <returns>The value, or null when absent and not required.</returns>
    private static string? Scalar(string source, YamlMappingNode root, string key, bool required)
    {
        var node = root.Find(key);
        if (node == null)
        {
            return required ? throw Invalid(source, $"{key} is required") : null;
        }

        return node is YamlScalarNode scalar ? scalar.Value : throw Invalid(source, $"{key} must be a text");
    }

    /// <summary>
    ///     Reads a list of license identifiers of the root mapping.
    /// </summary>
    /// <param name="source">The source name.</param>
    /// <param name="root">The root mapping.</param>
    /// <param name="key">The key (<c>allow</c> or <c>deny</c>).</param>
    /// <returns>The identifiers in canonical spelling; empty when the key is absent.</returns>
    private static List<string> Identifiers(string source, YamlMappingNode root, string key)
    {
        var result = new List<string>();
        var node = root.Find(key);
        if (node == null)
        {
            return result;
        }

        // An empty value (a key without items) is an empty list
        if (node is YamlScalarNode { Value: "" or "~" })
        {
            return result;
        }

        if (node is not YamlSequenceNode sequence)
        {
            throw Invalid(source, $"{key} must be a list of license identifiers");
        }

        foreach (var text in sequence.Items.Select(item => (item as YamlScalarNode)?.Value))
        {
            if (!LicenseExpression.TryParse(text, out var expression, out var error))
            {
                throw Invalid(source, $"{key} holds '{text}', which is not an SPDX license identifier: {error}");
            }

            // A list entry is one license term; an expression with an operator is ambiguous
            if (expression is CompoundExpression)
            {
                throw Invalid(source, $"{key} holds '{text}'; an entry must be one license identifier, not an AND or OR expression");
            }

            result.Add(expression!.ToString());
        }

        return result;
    }

    /// <summary>
    ///     Reads the exemptions of the root mapping.
    /// </summary>
    /// <param name="source">The source name.</param>
    /// <param name="root">The root mapping.</param>
    /// <returns>The exemptions.</returns>
    private static List<(Regex Pattern, string Reason)> Exceptions(string source, YamlMappingNode root)
    {
        var result = new List<(Regex, string)>();
        var node = root.Find("exceptions");
        if (node == null)
        {
            return result;
        }

        if (node is YamlScalarNode { Value: "" or "~" })
        {
            return result;
        }

        if (node is not YamlSequenceNode sequence)
        {
            throw Invalid(source, "exceptions must be a list of match and reason entries");
        }

        foreach (var item in sequence.Items)
        {
            if (item is not YamlMappingNode entry ||
                entry.Entries.Any(e => e.Key.Value is not ("match" or "reason")))
            {
                throw Invalid(source, "an exception must be a mapping with the keys match and reason only");
            }

            var match = Scalar(source, entry, "match", true);
            var reason = Scalar(source, entry, "reason", true);
            if (match == null || reason == null || match.Trim().Length == 0 || reason.Trim().Length == 0)
            {
                throw Invalid(source, "an exception needs a non-empty match and a non-empty reason");
            }

            // The non-backtracking engine matches in time linear in the text, so a pattern with many wildcards cannot
            // make the match explode against a long name or purl; the timeout stays as a second guard
            var pattern = "^" + Regex.Escape(match).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            try
            {
                result.Add((
                    new Regex(
                        pattern,
                        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline | RegexOptions.NonBacktracking,
                        TimeSpan.FromSeconds(1)),
                    reason));
            }
            catch (NotSupportedException)
            {
                // A pattern with hundreds of wildcards makes an automaton larger than the engine accepts
                throw Invalid(source, "an exception match has too many wildcards");
            }
        }

        return result;
    }

    /// <summary>
    ///     Creates the exception for an invalid policy.
    /// </summary>
    /// <param name="source">The source name.</param>
    /// <param name="message">What is wrong.</param>
    /// <returns>The exception to throw.</returns>
    private static SbomException Invalid(string source, string message) =>
        DiagnosticCatalog.Exception(DiagnosticCatalog.InvalidLicensePolicy, message, source, null);
}
