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


namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     An organization or a person that supplies, manufactures, originates or authors an element.
/// </summary>
/// <remarks>
///     Mutable while the model is built; <see cref="ModelOrdering.Canonicalize"/> trims the strings. BSI TR-03183-2
///     needs an email or a URL for the SBOM creator and the component creator, so both are carried.
/// </remarks>
internal sealed class Party
{
    /// <summary>
    ///     Gets or sets whether the party is an organization or a person.
    /// </summary>
    public PartyKind Kind { get; set; } = PartyKind.Organization;

    /// <summary>
    ///     Gets or sets the name of the party. Never empty in a canonical model.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the contact email, or null when unknown.
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    ///     Gets or sets the web address, or null when unknown.
    /// </summary>
    public string? Url { get; set; }

    /// <summary>
    ///     Gets or sets where the value came from (decision D11).
    /// </summary>
    public ValueSource Source { get; set; } = ValueSource.Declared;
}
