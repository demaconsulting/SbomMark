### ComponentInfo

![Api Structure](ApiView.svg)

#### Purpose

`ComponentInfo` is the public read-only view of one component of an SBOM. Its single responsibility is to expose the
component-level NTIA minimum elements (name, version, supplier, identifiers and license) and the component's
dependencies without exposing any internal model type or format library type. Dependencies are references to the
`ComponentInfo` objects of the same document, so a cyclic dependency graph is safe to traverse: a visitor tracks the
objects it has seen.

The unit is in `ComponentInfo.cs` (a public sealed class in the root namespace `DemaConsulting.SbomMark`). It has no
public constructor; `SbomDocument` creates every instance.

#### Data Model

**Name**: `string` — the component name.

**Version**: `string?` — the component version, or null when unknown.

**Supplier**: `string?` — the name of the supplier party, or null when unknown (NOASSERTION).

**Purl**: `string?` — the package URL, or null.

**Cpe**: `string?` — the CPE name, or null.

**License**: `string?` — the license that applies to the component, chosen by this rule [D23]:

- the concluded license when it is an SPDX expression, otherwise the declared license;
- null when the chosen value is NOASSERTION (no determination was made);
- `NONE` when the chosen value is NONE (the component has no license);
- otherwise the canonical text of the expression.

**DependsOn**: `IReadOnlyList<ComponentInfo>` — the views of the components that this component depends on (all
scopes), backed by the private field `_dependsOn` (initially empty). Only *depends-on* relationships are dependencies;
*contains* relationships are not part of the view.

**Key**: `string` (internal) — the element key of the component in the model, used by `SbomDocument` to link the
views.

Invariants: every property except `DependsOn` is set by the constructor; `DependsOn` is set once by `SbomDocument`
before the view is published. Afterwards the instance does not change and is safe to read from several threads.

#### Key Methods

**ComponentInfo (internal constructor)**: Creates the view of a model component.

- *Parameters*: `Model.Component component` — the model component.
- *Returns*: the new view.
- *Preconditions*: `component` is not null.
- *Postconditions*: The properties hold the component's values; `DependsOn` is empty.

The fields are copied from the component; `Supplier` takes the name of the supplier party. `License` applies the rule
of the data model to `ConcludedLicense` and `DeclaredLicense`.

**SetDependsOn (internal)**: Sets the dependencies, the second phase of construction.

- *Parameters*: `IReadOnlyList<ComponentInfo> dependsOn` — the dependency views.
- *Returns*: `void`.
- *Preconditions*: Every view of the document exists.
- *Postconditions*: `DependsOn` returns the given list.

**ToString**: Formats the component as `name version`, or only the name when the version is unknown.

- *Parameters*: None.
- *Returns*: `string`.

#### Error Handling

N/A - the unit copies values from a valid model component and performs no operation that can fail; it throws no
exception of its own.

#### Dependencies

- **Model** — `Component`, `Party` and `LicenseValue` (`IsExpression`, `Kind` and the canonical text), see
  *Model Design*.

#### Callers

- **SbomDocument** — creates one view per component, links the dependencies with `SetDependsOn`, and exposes the
  views as `Subject`, `Components` and `DependsOn`.
- **External callers** — users of the public API read the views from a document.
