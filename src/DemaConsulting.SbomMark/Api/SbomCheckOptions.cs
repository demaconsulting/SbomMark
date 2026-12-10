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


namespace DemaConsulting.SbomMark;

/// <summary>
///     The options of <see cref="SbomDocument.Check(SbomCheckOptions)"/>: the conformance profiles to evaluate and the
///     license policy file.
/// </summary>
/// <remarks>
///     <para>
///         The profile names are <c>ntia-2021</c> (NTIA 2021 minimum elements, including known unknowns),
///         <c>cisa-2025</c> (the four elements that the CISA 2025 draft adds) and <c>bsi-tr-03183-2</c> (BSI TR-03183-2
///         v2.1.0, CycloneDX only). Names are matched without regard to letter case. The default evaluates no profile
///         and no policy.
///     </para>
///     <para>
///         The object is immutable once created and thread-safe.
///     </para>
/// </remarks>
public sealed class SbomCheckOptions
{
    /// <summary>
    ///     The snapshot of the profile names that the caller gave.
    /// </summary>
    private IReadOnlyList<string> _profiles = [];

    /// <summary>
    ///     Gets the names of the profiles to evaluate; an empty list evaluates none. The names are copied when the
    ///     property is set, so a later change of the caller's list has no effect.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> Profiles
    {
        get => _profiles;
        init => _profiles = new System.Collections.ObjectModel.ReadOnlyCollection<string>(
            [.. value ?? throw new ArgumentNullException(nameof(value))]);
    }

    /// <summary>
    ///     Gets the path of a license policy file (YAML, schema <c>sbommark-license-policy/1</c>), or null for no
    ///     license policy.
    /// </summary>
    public string? LicensePolicyPath { get; init; }
}
