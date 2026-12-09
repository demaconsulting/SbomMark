## YamlDotNet

This document describes the integration and usage design for the `YamlDotNet` OTS software item (the NuGet package of
the same name).

### Purpose

YamlDotNet parses the YAML of the decoration file and of the license policy file. It is chosen because it exposes a
node model with source marks, which the strict decoration profile needs to reject anchors, aliases, tags, merge keys,
complex keys, duplicate keys and multiple documents, and to report the file, line and column of an error
(decision D3).

### Features Used

- **Node model with marks**: the representation stream gives the nodes with their line and column, from which the
  reader builds its own validated tree.
- **Scalar styles and anchors**: exposed on the nodes so that the reader can reject the constructs that the profile
  forbids, and so that untyped scalars stay strings.

### Integration Pattern

Only the Decoration subsystem and the license policy of the Conformance subsystem reference the package, and an
architecture test checks it. The package never deserializes into typed objects: the reader walks the node model,
applies the schema typing (only booleans and integers are typed by the schema) and substitutes variables inside parsed
scalar values. The package ships with the core library and is listed in the third-party notices (decision D25).
