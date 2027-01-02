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
///     The whole public API of SbomMark: generate CycloneDX and SPDX software bills of materials (SBOMs) for NuGet
///     packages and folders, embed them in packages, and read, check, decorate, save and report on SBOMs. Start at
///     <see cref="SbomGenerator"/> to create an SBOM, <see cref="SbomDocument"/> to work with one, and
///     <see cref="NupkgSbom"/> to move SBOMs into and out of a package.
/// </summary>
/// <remarks>
///     <para>
///         How the types fit together: <see cref="SbomGenerator.Generate"/> takes an
///         <see cref="SbomGenerationOptions"/> (the package or folder, the bound <c>project.assets.json</c> files as
///         <see cref="SbomAssetsBinding"/>, the package folders, optional timestamp and identity settings, an optional
///         <see cref="SbomDecoration"/>) and returns an <see cref="SbomGenerationResult"/> that holds the
///         <see cref="SbomDocument"/> and the diagnostics of the run. <see cref="SbomDocument.Load(string)"/> reads an
///         existing CycloneDX 1.4 to 1.7 or SPDX 2.2 or 2.3 JSON file, detecting the format from the content.
///     </para>
///     <para>
///         A document is viewed through <see cref="SbomDocument.Subject"/>, <see cref="SbomDocument.Components"/> and
///         <see cref="ComponentInfo.DependsOn"/>; checked with <see cref="SbomDocument.Check"/> and
///         <see cref="SbomCheckOptions"/> (conformance profiles and a license policy; <see cref="SbomDocument.CheckDetailed"/>
///         also lists the findings that the <see cref="SbomWaiver"/>s of the caller accept, and the waivers that the
///         document records without applying them); changed with
///         <see cref="SbomDocument.Apply"/> and an <see cref="SbomDecoration"/>; written with
///         <see cref="SbomDocument.Save(string, SbomFormat)"/> in an <see cref="SbomFormat"/>; and reported on with
///         <see cref="SbomDocument.WriteDependencyReport"/> (<see cref="SbomReportOptions"/>) and
///         <see cref="SbomDocument.WriteThirdPartyNotices"/> (<see cref="SbomNoticesOptions"/>).
///     </para>
///     <para>
///         <see cref="NupkgSbom"/> embeds a document in a package (<see cref="NupkgSbom.Embed"/> with
///         <see cref="SbomEmbedOptions"/>), reads it back (<see cref="NupkgSbom.ReadEmbedded"/>), checks that it still
///         describes the package (<see cref="NupkgSbom.Verify(string)"/>) and writes sidecar files
///         (<see cref="NupkgSbom.Extract(string, string, IReadOnlyList{SbomFormat}, SbomExtractOptions)"/> with
///         <see cref="SbomExtractOptions"/>).
///         <see cref="SbomMarkLibrary.Version"/> reports the version of the library.
///     </para>
///     <para>
///         Errors and findings: an operation that cannot produce a result throws an <see cref="SbomException"/>; one
///         that can returns its warnings and information as <see cref="SbomDiagnostic"/> objects. Both carry the same
///         codes (<c>SBM</c> plus four digits), each with one fixed severity (<see cref="SbomSeverity"/>), so a caller
///         can filter by code. The exceptions to "returned means not an error" are <see cref="SbomDocument.Check"/>
///         and <see cref="NupkgSbom.Verify(string)"/>: their purpose is to report problems, so the findings they
///         return can have error severity (the license policy SBM7301 to SBM7303, and SBM6001 to SBM6005), and the
///         caller must test <see cref="SbomDiagnostic.Severity"/>. <see cref="SbomDiagnostic"/> lists the code areas
///         and the codes that callers meet most. The options types are immutable, with <c>init</c>-only members and
///         useful defaults.
///     </para>
///     <para>
///         Documents cannot be constructed directly: they come from <see cref="SbomDocument.Load(string)"/>,
///         <see cref="SbomGenerator.Generate"/> or <see cref="NupkgSbom.ReadEmbedded"/>, and the only way to change one
///         is a decoration (<see cref="SbomDocument.Apply"/>), which is also how an SBOM is created from scratch: a
///         folder SBOM plus a decoration that adds the components. See <see cref="SbomDecoration"/> for the file
///         format.
///     </para>
///     <para>
///         Guarantees: no network access is used; identical inputs and an identical timestamp give byte-identical
///         SBOMs on every operating system (set <see cref="SbomGenerationOptions.Timestamp"/>; the default is the
///         current time); the documents and options are immutable views that are safe to read from
///         several threads, except that one <see cref="SbomDocument"/> must not be saved or decorated from several
///         threads at once. No SBOM format library type appears in the API.
///     </para>
/// </remarks>
/// <example>
///     Generate the SBOM of a package, embed it, and check that it describes the package.
///     <code language="csharp">
/// using DemaConsulting.SbomMark;
///
/// var package = "bin/Release/MyLib.1.0.0.nupkg";
/// var result = SbomGenerator.Generate(new SbomGenerationOptions
/// {
///     PackagePath = package,
///     Assets = [new SbomAssetsBinding { Path = "obj/project.assets.json", TargetFrameworks = ["net10.0"] }],
///     PackageFolders = ["/home/me/.nuget/packages"],
/// });
///
/// NupkgSbom.Embed(package, result.Document, new SbomEmbedOptions());
/// var findings = NupkgSbom.Verify(package);
///
/// var document = SbomDocument.Load("bom.cdx.json");
/// var problems = document.Check(new SbomCheckOptions { Profiles = ["ntia-2021"] });
/// </code>
/// </example>
internal static class NamespaceDoc
{
}
