### RuleEngine

![Conformance Structure](ConformanceView.svg)

#### Purpose

`RuleEngine` evaluates conformance profiles over a model and aggregates the findings into one diagnostic per failed
rule. Its single responsibility is to turn rules into diagnostics: it knows the profile names, picks the rules of each
profile, runs them, and formats the result, but it holds no rule of its own. `ConformanceRule`, the class that carries
one rule (its code, its clause and the function that finds the failing elements), is part of the unit, with the text
helpers `RuleText` that the profiles share.

#### Data Model

**ConformanceRule** (internal, immutable, thread-safe):

- `Code`: `string` — the catalog code of the rule.
- `Clause`: `string` — the clause of the specification behind the rule.
- `DocumentLevel`: `bool` — whether the rule is about the document as a whole. Such a rule returns at most one entry,
  which is empty or a short detail.
- `ComponentLevel`: `bool` — the opposite: the rule examines the components one by one, so the scope of delivery applies
  to it (decision D54).
- `Evaluate(SbomModel, IReadOnlySet<string> skipKeys)`: `IReadOnlyList<string>` — the names of the failing components,
  or the one detail. A component rule does not examine a component whose key is in `skipKeys`; a document rule ignores
  the set.

`ForComponents` creates a rule from a predicate over a component, and `ForDocument` creates a rule from a function that
returns null when the document passes. A component is named by its name, or by its key when the name is empty.

**RuleText.NotShipped** (internal static): the keys of the components that do not ship, computed in one pass from two
reachability sets over the same roots; skipping requires positive evidence. The roots are the described components (the
subject first) and every component that no relationship reaches, so a flat document without relationships skips nothing.
The *runtime* traversal follows, from a component that ships, the `Contains` and `DerivedFrom` relationships and the
`DependsOn` relationships with a runtime or no scope (this includes the SPDX `BUILD_DEPENDENCY_OF`, a compile-scope
dependency that ships), from the dependent to the dependency (both readers normalize the direction of every SPDX type
that way, so `BUILD_TOOL_OF` becomes a build-scope edge from the dependent to the tool). The *any-path* traversal
follows every relationship of every kind and scope from every component it reaches, including one that does not ship. A
component does not ship when the any-path traversal reaches it and the runtime traversal does not, so a runtime
dependency of a build tool, or a component that a build tool contains, does not ship unless another runtime path reaches
it; a component of mixed scopes ships. A component that no root reaches by any path (for example a runtime cycle that
nothing reaches) is evaluated, whereas a cycle that only a build edge reaches is skipped. The visited sets end cycles.
Because the model keeps the
scope on the relationships, the definition gives the same answer for a generated model and for one loaded from CycloneDX
(`scope: excluded`) or SPDX (`BUILD_TOOL_OF`, `DEV_TOOL_OF`, `DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF`, `TEST_TOOL_OF`).
The CycloneDX reader closes the former limitation (decision D58): a component with `scope: excluded` that no
`dependencies` entry reaches gets a build or development relationship from the subject when it is loaded, so this
definition recognizes it. Only a document without a subject, and an excluded component that a contains relationship
reaches, still carry no scope.

**RuleText.IsAssembledContent** (internal static): whether a component is content that was assembled into a file of
another component and has no file of its own (decision D59, BSI TR-03183-2 v2.1.0, 3.2.1). It is true when the
component has no own-file evidence (a file name, any hash of itself or of its distribution, or a contained file) and a
`Contains` or `DerivedFrom` edge reaches it from a component that has own-file evidence or is itself assembled content
(the chain is followed with a visited set, so a cycle ends). The evidence is structural and positive, like the scope of
delivery: it needs an edge from a container that demonstrably has a file, and a component that states a file name or a
hash in a decoration claims a file of its own, so it is evaluated by every rule. `BsiProfile` uses it to leave SBM7205,
SBM7208 and SBM7209 out for such a component; the creator, license, dependency and identifier rules still apply. The
result is the same for a generated model and for one that was saved as CycloneDX and loaded, because the edges and the
absence of a hash survive the round trip.

**RuleText.UpstreamOnly** (internal static): the keys of the components that only the SBOM of a dependency package
describes (decision D69): every detector in `sbommark:detector` is `embedded-sbom` and the component has a
`sbommark:sourceSbom`. A component that another detector also produced, or that records no detector (a decoration, a
loaded document that never recorded one), is not in the set. The set uses only properties of the model, so it is the
same for a generated model and for one that was saved and loaded. `RuleText.UpstreamSources` gives the attribution of a
component, `<package URL> <path>`, from the entries of `sbommark:sourceSbom`.

**RuleEngine** (internal static, thread-safe):

- `ProfileNames`: `ntia-2021`, `cisa-2025` and `bsi-tr-03183-2`.
- `GenerationExamples`: 5, the number of names in a generation-time diagnostic.

#### Key Methods

**NormalizeProfiles**: Validates profile names.

- *Parameters*: `IEnumerable<string> profiles`.
- *Returns*: the distinct names in lowercase, in the order given.
- *Preconditions*: None.
- *Postconditions*: Every returned name is a known profile.

**Evaluate**: Evaluates profiles over a model.

- *Parameters*: `SbomModel model`, `IEnumerable<string> profiles`, `int maxExamples`, `bool includeExcluded` (default
  false), `SbomUpstreamConformance upstream` (default `Warn`).
- *Returns*: one diagnostic per failed rule, and one SBM7307 information when components were skipped, ordered by code;
  the failed rules of the upstream-only components are SBM7308, SBM7309 or one SBM7310 (below).
- *Preconditions*: The model and the names are not null.
- *Postconditions*: The model is not modified.

For each normalized profile the engine takes the rules of the profile (the BSI rules of a model from SPDX are only the
format rule) and evaluates each over the model; a rule with failures becomes one diagnostic through `Aggregate`. Unless
`includeExcluded` is true, the engine first computes `RuleText.NotShipped` once and passes the set to every rule, so
every component-level rule of every profile skips the components that do not ship, and the document-level rules are not
affected (decision D54). When at least one evaluated rule is component-level and the set is not empty, the engine adds
one SBM7307 information with the count and at most five names in order (`{n} skipped ({names}, and {m} more)`); a BSI
check of an SPDX document evaluates only the format rule, so it skips nothing and adds nothing.

**Upstream findings** (decision D69): the engine also computes `RuleText.UpstreamOnly` once. The first evaluation of
every rule skips the delivery skip set and the upstream-only components, so a finding about any other component keeps
its rule code and clause. When the set is not empty, each component-level rule is evaluated a second time, skipping the
delivery skip set and every component that is not upstream-only; its failures are collected apart. By the setting
(`SbomUpstreamConformance`) they become, for each failed rule, one SBM7308 warning (`Warn`) or one SBM7309 error
(`Error`), whose message is the rule code and title, the count and the names (as `Aggregate` writes them) and
`upstream:` with up to three sources, sorted, as `{package URL} {path}` separated by `; `, and `; and {n} more` for
the rest, with the clause of the rule as the clause of the diagnostic; or (`Ignore`) one SBM7310 information with the
number of findings and the codes of the rules. Nothing is reported when no upstream-only component fails a rule. The
model is the final, decorated one, so a supplier that a decoration or another detector set has already removed the
component from the failures. `Warn` is the default.

**EvaluateDetailed** (decision D80): Evaluates like `Evaluate` and keeps the findings of each profile apart.

- *Parameters*: as `Evaluate`.
- *Returns*: a `RuleEvaluation` (internal record): `Profiles` (the findings of each normalized profile, in the order of
  the names, an empty list for a profile that passes), `Notes` (the diagnostics that belong to no profile: SBM7307 and
  SBM7310) and `All` (every diagnostic, in the order that `Evaluate` returns). The diagnostics are the same objects in
  every list.
- *Preconditions* and *Postconditions*: as `Evaluate`, which returns `EvaluateDetailed(...).All`, so that its order and
  content are unchanged.

The engine records each diagnostic with its profile while it evaluates, in the order of the evaluation (the rule
findings by profile and rule, then the upstream findings, then SBM7307), sorts the entries by code with the stable sort
that `Evaluate` always used, and then splits them. A finding about upstream-only components (SBM7308, SBM7309) belongs
to the profile of the rule that produced it, because its code is the upstream code whatever the rule; the SBM7310
information covers the rules of every profile, so it is a note.

**EvaluateForGeneration**: Calls `Evaluate` with `GenerationExamples`, the `includeExcluded` flag and the upstream
setting; `EvaluateForGenerationDetailed` does the same with `EvaluateDetailed`, and is the hook that the generation
pipeline calls once the model is complete.

**Aggregate**: Creates the diagnostic of one rule or code.

- *Parameters*: the code, the clause, whether the rule is about the document, the failures and `maxExamples`.
- *Returns*: the diagnostic, made by `DiagnosticCatalog.Create` with the clause.

A document-level failure gives the title of the code, with the detail when there is one. A component rule gives the
title with `{count} affected ({names})`: the count is the number of failing components, the names are the distinct
names in order of first occurrence, up to `maxExamples`, followed by `, and {n} more` for the rest.

#### Error Handling

An unknown or empty profile name throws `SbomException` with SBM7306, which names the name and the known profiles.
Null arguments throw `ArgumentNullException`. The engine does not catch exceptions of the rules.

#### Dependencies

- **NtiaProfile**, **CisaProfile** and **BsiProfile** — the rules of each profile.
- **SbomDiagnostic** — `DiagnosticCatalog` for the severity, the title and the exception.
- **Model** — `SbomModel` and its components.

#### Callers

- **SbomDocument** — `Check` calls `NormalizeProfiles` and `Evaluate`.
- **LicensePolicy** — calls `Aggregate` for its findings.
- **SbomGenerator** — calls `EvaluateForGenerationDetailed` once the generated model is complete, returns the warnings
  with the diagnostics of the generation and groups them by profile in `SbomGenerationResult.Conformance`.
