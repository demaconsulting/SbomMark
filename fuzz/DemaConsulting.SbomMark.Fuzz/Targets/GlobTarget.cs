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

using System.Text.Json;
using DemaConsulting.SbomMark.Conformance;
using DemaConsulting.SbomMark.Decoration;

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     Fuzz target for the wildcard patterns of decorations and license policies: compiles the input as a decoration
///     glob and as a policy exception pattern, and matches both against a fixed set of names.
/// </summary>
/// <remarks>
///     A decoration glob (<c>files</c> and <c>match</c> patterns) is translated into a regular expression and matched
///     against payload paths and component names; a policy exception pattern is matched against the name, the
///     <c>name@version</c> and the purl of every component. The names include dot names, backslashes, parent
///     segments, long names, and non-ASCII names. A pattern with so many wildcards that the matcher cannot compile it
///     is refused by design (the decoration validator reports SBM4009 and the policy reader SBM7305); any other
///     exception, a match that times out, and a hang are defects.
/// </remarks>
internal static class GlobTarget
{
    /// <summary>The fixed names the patterns are matched against.</summary>
    private static readonly string[] Names =
    [
        "a",
        "a.txt",
        "./a",
        "a/../b",
        ".hidden",
        "dir/.hidden",
        "lib/net10.0/Fuzz.Dep.dll",
        "lib/net10.0/Fuzz.Dep.DLL",
        "lib\\net10.0\\file.dll",
        "a b/c d.txt",
        "deep/a/b/c/d/e/f/g/h/i/j/k.txt",
        "Microsoft.Extensions.Logging",
        "{brace}.txt",
        "[bracket].txt",
        "\u00fcn\u00ef/c\u00f6d\u00e9/\u0444\u0430\u0439\u043b.txt",
        "\u65e5\u672c\u8a9e/\u30d5\u30a1\u30a4\u30eb.json",
        "x.tar.gz",
        "trailing.",
        "a//b",
        "long/" + new string('a', 200) + ".dll",
        new string('a', 64) + "/" + new string('a', 64) + "/" + new string('a', 64)
    ];

    /// <summary>
    ///     A fixed SBOM whose components carry the fixed names, so that a policy exception pattern is matched against
    ///     each of them.
    /// </summary>
    private static readonly string NamesSbom = BuildNamesSbom();

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the pattern, read as UTF-8.</param>
    /// <exception cref="FuzzCrashException">Thrown when the policy evaluation reported an internal error.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        var pattern = TargetSupport.Decode(data);

        // The decoration glob, matched against every name; a pattern too complex to compile is refused by the
        // decoration validator (SBM4009) by design
        if (DecorationGlob.IsSupported(pattern))
        {
            var glob = DecorationGlob.ToRegex(pattern);
            foreach (var name in Names)
            {
                _ = glob.IsMatch(name);
            }
        }

        // The policy exception pattern, in a single-quoted YAML scalar (a pattern that YAML cannot hold is refused)
        LicensePolicy policy;
        try
        {
            policy = LicensePolicy.Parse(
                "schema: sbommark-license-policy/1\ndeny: [MIT]\nexceptions:\n  - match: '" + pattern.Replace("'", "''", StringComparison.Ordinal) +
                "'\n    reason: fuzz\n",
                "policy.yaml");
        }
        catch (SbomException ex)
        {
            TargetSupport.ThrowIfDefect(ex);
            return;
        }

        var document = TargetSupport.LoadFixed(NamesSbom);
        TargetSupport.ThrowIfInternalError(policy.Evaluate(document.Model, 5), "Evaluate");
    }

    /// <summary>
    ///     Builds a CycloneDX SBOM with one MIT-licensed component per fixed name.
    /// </summary>
    /// <returns>The SBOM text.</returns>
    private static string BuildNamesSbom()
    {
        var components = Names.Select((name, index) => new Dictionary<string, object>
        {
            ["type"] = "library",
            ["bom-ref"] = "c" + index,
            ["name"] = name,
            ["version"] = "1.0." + index,
            ["licenses"] = new[] { new Dictionary<string, object> { ["expression"] = "MIT" } },
            ["purl"] = "pkg:generic/" + Uri.EscapeDataString(name) + "@1.0." + index
        });
        return JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["bomFormat"] = "CycloneDX",
            ["specVersion"] = "1.6",
            ["version"] = 1,
            ["components"] = components.ToList()
        });
    }
}
