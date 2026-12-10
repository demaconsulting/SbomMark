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


using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark;

/// <summary>
///     A read-only view of one component of an SBOM: the NTIA minimum elements and its dependencies.
/// </summary>
/// <remarks>
///     <para>
///         The view exposes no internal model type and no format library type. Dependencies are references to the
///         <see cref="ComponentInfo"/> objects of the same document, so a cyclic dependency graph is safe to traverse
///         (a visitor can track the objects it has seen).
///     </para>
///     <para>
///         Instances are created by <see cref="SbomDocument"/> and are immutable afterwards; they are safe to read
///         from several threads.
///     </para>
/// </remarks>
/// <example>
///     Print the dependency tree of the subject of a document, visiting each component once.
///     <code language="csharp">
/// using DemaConsulting.SbomMark;
///
/// var document = SbomDocument.Load("bom.cdx.json");
/// var seen = new HashSet&lt;ComponentInfo&gt;();
///
/// void Print(ComponentInfo component, int indent)
/// {
///     Console.WriteLine(new string(' ', indent * 2) + component + " (" + (component.License ?? "unknown license") + ")");
///     if (seen.Add(component))
///     {
///         foreach (var dependency in component.DependsOn)
///         {
///             Print(dependency, indent + 1);
///         }
///     }
/// }
///
/// if (document.Subject is { } subject)
/// {
///     Print(subject, 0);
/// }
/// </code>
/// </example>
public sealed class ComponentInfo
{
    /// <summary>
    ///     The dependencies, set once after every view object of the document exists.
    /// </summary>
    private IReadOnlyList<ComponentInfo> _dependsOn = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="ComponentInfo"/> class from a model component.
    /// </summary>
    /// <param name="component">The model component.</param>
    internal ComponentInfo(Model.Component component)
    {
        Key = component.Key;
        Name = component.Name;
        Version = component.Version;
        Supplier = component.Supplier?.Name;
        Purl = component.Purl;
        Cpe = component.Cpe;

        // The concluded license where one was concluded, else the declared one; NOASSERTION has no value
        var license = component.ConcludedLicense.IsExpression ? component.ConcludedLicense : component.DeclaredLicense;
        License = license.Kind == LicenseValueKind.NoAssertion ? null : license.ToString();
    }

    /// <summary>
    ///     Gets the component name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the component version, or null when unknown.
    /// </summary>
    public string? Version { get; }

    /// <summary>
    ///     Gets the supplier name, or null when unknown (NOASSERTION).
    /// </summary>
    public string? Supplier { get; }

    /// <summary>
    ///     Gets the package URL, or null.
    /// </summary>
    public string? Purl { get; }

    /// <summary>
    ///     Gets the CPE name, or null.
    /// </summary>
    public string? Cpe { get; }

    /// <summary>
    ///     Gets the license: the concluded SPDX expression when one was concluded, otherwise the declared one;
    ///     <c>NONE</c> when the component has no license; null when no determination was made (NOASSERTION).
    /// </summary>
    public string? License { get; }

    /// <summary>
    ///     Gets the components that this component depends on (all scopes), as references to the document's own
    ///     component views.
    /// </summary>
    public IReadOnlyList<ComponentInfo> DependsOn => _dependsOn;

    /// <summary>
    ///     Gets the element key of the component in the model.
    /// </summary>
    internal string Key { get; }

    /// <summary>
    ///     Sets the dependencies once all views of the document exist (the second phase of construction).
    /// </summary>
    /// <param name="dependsOn">The dependency views.</param>
    internal void SetDependsOn(IReadOnlyList<ComponentInfo> dependsOn) => _dependsOn = dependsOn;

    /// <summary>
    ///     Formats the component as <c>name version</c>.
    /// </summary>
    /// <returns>The name and, when known, the version.</returns>
    public override string ToString() => Version == null ? Name : Name + " " + Version;
}
