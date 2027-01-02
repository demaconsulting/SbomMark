### FormatShared

![Formats Structure](FormatsView.svg)

#### Purpose

`FormatShared` holds the helpers that the readers, the writers and the format models of the Formats subsystem share. Its
single responsibility is to keep the conventions on which a reader and a writer must agree in one place: the names of
the properties that carry data the formats have no field for, the text of a license provenance, the mapping of the SPDX
relationship types, the allocation of unique element keys, the reading of enumerated values and the handling of the
extension bags. It does not read or write a document itself.

The unit is in `FormatShared.cs`. It is a unit of its own so that the shared code has one owner, one set of requirements
and one review; the six units that use it (CycloneDxWriter, CycloneDxReader, SpdxWriter, SpdxReader, CycloneDxJsonModel
and SpdxJsonModel) depend on it (see *Callers*). All its types are `internal`.

#### Data Model

- **PropertyNames**: `static class` of string constants, the property names and values that the readers and writers
  exchange through CycloneDX properties and SPDX comment lines, so that writer and reader agree. The `bsi:component:*`
  names and values are the literals of the BSI CycloneDX property taxonomy: `bsi:component:filename`,
  `bsi:component:executable` (`executable`, `non-executable`), `bsi:component:archive` (`archive`, `no archive`),
  `bsi:component:structured` (`structured`, `unstructured`) and `bsi:component:effectiveLicense`. The `sbommark:*`
  names carry data that the formats have no field for: `sbommark:kind`, `sbommark:supplierSource`,
  `sbommark:supplierKind`, `sbommark:containedBy`, `sbommark:dependencyScope`, `sbommark:versionSource`,
  `sbommark:licenseProvenance`, `sbommark:noticeText`, `sbommark:generationContext` and `sbommark:sourceRepository`.
  `KnownPrefixes` (`sbommark:` and `bsi:`) restricts the SPDX comment-line parsing.
- **FormatText**: `static class` — the unmapped-data categories (`relationship types`, `hash algorithms` and `CycloneDX
  1.7 only data`) and the text conversions that both writers and both readers share.
- **SpdxRelationshipTypes**: `static class` — the SPDX relationship types that the neutral model represents, and their
  mapping onto kinds and scopes [D6].
- **KeyAllocator**: `sealed class` — allocates the element keys of one read; one instance serves one read and is not
  thread-safe.
- **EnumeratedStringConverter** and **EnumeratedStringListConverter**: `abstract class` converter bases of the
  enumerated values of the format models. Each enumeration has a small sealed subclass in the format model, so that a
  `JsonConverterAttribute` can name it and the source generator can create it.
- **ModeledArrays**: `static class` — the read type descriptions of the readers, which refuse a null element in every
  array that the format types define [D73].
- **BagJson**: `static class` — the JSON helpers of the extension bags.
- **WaiverAnnotations** (file `WaiverAnnotations.cs`, decision D82): `static class` — the SPDX annotations of the
  conformance waivers of a component. It holds no state; the annotation type is `REVIEW`, the annotator of a waiver
  without a reviewer is `Tool: SbomMark`, the valid annotator prefixes are `Tool:`, `Person:` and `Organization:`, the
  annotation date format is `yyyy-MM-ddTHH:mm:ssZ`, and the annotation date of a document without a creation time is
  `1970-01-01T00:00:00Z`.
Every other type is stateless and thread-safe.

#### Key Methods

**FormatText.SupplierSourceText** and **ParseSupplierSource**: Convert the source of a supplier to the value of the
property `sbommark:supplierSource` (`inferred` [D11], `embedded-sbom` [D63], `decoration` [D65]) and back; the other
sources give no text and are not written, and an unknown or missing text parses as `Declared`.

**FormatText.Provenance** and **ParseProvenance**: Convert a license provenance to its text (`decoration`, `url-table`,
`first-party`, `declared-copy`, `review`, `source`) [D23, D54] and back; an unknown text parses to nothing. The
provenance `review` marks a reviewed license conclusion; its reason is the component property
`sbommark:licenseReason` (`GenerationProperties.LicenseReason`), which both writers write and both readers read back as
an ordinary property; the declared license that was reviewed (the guard of decision D55) is the property
`sbommark:licenseReviewedDeclared` (`GenerationProperties.LicenseReviewedDeclared`), which travels the same way and
needs no code in the format units; the readers put the reason of a loaded document on one line
(`NormalizeLicenseReason`), because
the SPDX comments are line-based.

**FormatText.ReadLicense**: Parses a loaded license value. An empty text is NOASSERTION; an invalid expression becomes
NOASSERTION with SBM1104 naming the element.

**FormatText.WholeSeconds**: Converts a loaded time to a UTC timestamp in whole seconds; an unspecified kind is taken as
UTC.

**FormatText.ReportUnmapped**: Reports `SbomModel.UnmappedCounts` on save: one diagnostic per non-empty category with
its count, SBM2001 for the category `relationship types`, SBM2009 for `hash algorithms` and SBM2006 for every other
category. A save in the family of the source restores the data of the extension bags [D21], so it reports only the
categories in `UnrestoredCategories`; a save in the other family restores nothing and reports every category.

**SpdxRelationshipTypes.Map**, **DefaultType** and **Describes**: `Map` turns a relationship type into a kind, a scope
and a direction (`false` for a type that the model cannot represent; `STATIC_LINK` and `DYNAMIC_LINK` are runtime
dependencies, and `LinkageOf` gives their linkage); `DefaultType` gives the type that the writer
derives from a kind and a scope; `Describes` is true when a source type still describes an edge, that is, when it maps
onto the same kind and scope. Several SPDX types map onto one kind and scope, so the reader keeps the source type of an
edge whose type differs from the derived one (`Relationship.SourceType`), and a same-family save writes it again [D21].

**KeyAllocator.Allocate** and **TryResolve**: A loaded key is the source reference verbatim [D21]; an element without a
reference gets the fallback key; a repeated reference is renamed with a deterministic numeric suffix after a
format-specific separator (`#` for CycloneDX, `-` for SPDX, so that the key stays a valid SPDXID) and reported as
SBM1102, and `TryResolve` maps a source reference to the key of its first element [D27].

**EnumeratedStringConverter**: Reads a JSON string whose value is one of the enumerated values of a format specification
as its canonical specification spelling. A read value matches ignoring the letter case and, when the specification
allows both spellings, treating a hyphen and an underscore as equal. A value outside the specification, or a JSON token
that is not a string, throws a `JsonException` without a message, so that the serializer adds the JSON path and position
(the document API reports it as SBM1003). A JSON null is left to the serializer. Writing writes the value unchanged.

**ModeledArrays.ReadTypeInfo** and **RequireNoNullElement**: `ReadTypeInfo` copies the options of a source-generated
context and adds a type-info modifier to its resolver; the modifier wraps the setter of every list property of every
object type, except the `[JsonExtensionData]` members, so that a list holding a null reference or a JSON null element
throws a `JsonException` that names the member (the document API reports it as SBM1003) [D73]. The readers create their
read type description once. `RequireNoNullElement` is the same check for a list that a converter builds itself (the
legacy tools of CycloneDX). Members that the types do not define, and opaque `JsonElement` members, keep their null
elements, which the extension bags carry and the same-family writer writes back.

**BagJson**: `Compact`, `Serialize`, `Element`, `Deserialize`, `Array`, `String`, `Strings`, `ReadString` and
`ReadStrings` convert between JSON text and values; `Strip` removes named members from an object or from every object of
an array and counts them; `Merge` restores the members of a bag into the extension data of a format object.

**WaiverAnnotations.Extract**: Moves the recorded waivers of a loaded SPDX package into the properties of its component.

- *Parameters*: `SpdxJsonPackage source`, `Component component`, `DiagnosticList diagnostics`.
- *Postconditions*: every annotation of the package that has the recorded form (`annotationType` `REVIEW`, an annotator
  that starts with `Tool:`, `Person:` or `Organization:` and has a name, an `annotationDate` of the form
  `yyyy-MM-ddTHH:mm:ssZ`, and a comment that is one complete waiver: only waiver lines of one rule, including the
  reason line `sbommark:waiver:SBMnnnn=` with a reason that is not empty) is removed from `source.Annotations` (the
  list becomes null when nothing is left), and each `name=value` line of its comment is
  set as a property of the component. An annotation that has the form but records a rule that the component already
  records with other content is a conflict: it stays in the package as a foreign annotation and the diagnostics get one
  SBM1108 (the component name and the rule); an annotation that repeats the content exactly is dropped silently. The
  other annotations (any other type, annotator or date, an incomplete waiver such as one without a reason, or a comment
  that mixes waiver lines with other lines) stay in the package, so the
  reader counts them as unmapped and keeps them in the extension bag as before. The annotator and the date are
  validated and not otherwise read.

**WaiverAnnotations.Append**: Writes the waivers of a component as annotations of an SPDX package.

- *Parameters*: `SpdxJsonPackage target`, `Component component`, `DateTimeOffset? created` (the creation time of the
  document).
- *Postconditions*: the waiver properties are grouped by rule code, in code order, and one annotation is appended for
  each group (after the annotations that the extension bag restored): `annotationType` `REVIEW`, the annotator
  `Person: {reviewed-by}` (put on one line) or `Tool: SbomMark`, the date as `yyyy-MM-ddTHH:mm:ssZ` in UTC, and the
  `comment` of the sorted `name=value` lines joined by a line feed. Nothing is appended for a component without waiver
  properties.

#### Error Handling

- An unknown provenance text, an unmapped relationship type and an unresolved reference give null or false; they are not
  errors.
- An invalid license expression gives SBM1104 and NOASSERTION; a repeated reference gives SBM1102; nothing throws for
  data of a loaded document.
- An enumerated value that does not match the specification, and a null element of an array that the format types
  define, throw `JsonException`, which the load reports as SBM1003.

#### Dependencies

- **SbomModel** (Model) — the model types, `UnmappedCounts`, `UnrestoredCategories`, `LicenseValue` and the relationship
  kinds and scopes; `WaiverProperties` for the names, the one-line form and the notion of a waiver property.
- **SbomDiagnostic** (Api) — `DiagnosticList` receives SBM1102, SBM1104, SBM2001, SBM2006 and SBM2009.
- **.NET BCL** — `System.Text.Json`.

#### Callers

- **CycloneDxWriter** and **SpdxWriter** — the property names, `FormatText`, `SpdxRelationshipTypes` and `BagJson`;
  `SpdxWriter` also calls `WaiverAnnotations.Append`.
- **CycloneDxReader** and **SpdxReader** — the property names, `FormatText`, `SpdxRelationshipTypes`, `KeyAllocator`,
  `ModeledArrays` and `BagJson`; `SpdxReader` also calls `WaiverAnnotations.Extract`.
- **CycloneDxJsonModel** and **SpdxJsonModel** — the enumerated string converter bases and `BagJson`;
  `CdxToolsConverter` also uses `ModeledArrays`.
