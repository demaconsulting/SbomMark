### DepsFile

![Generation Structure](GenerationView.svg)

#### Purpose

`DepsFile` reads one `*.deps.json` file, the description that `dotnet publish` writes of the libraries that an
application runs with. Its single responsibility is to turn that file into libraries, dependencies and the
folder-relative paths of the files that each library contributes, so that `FolderEngine` can attribute the files of a
folder to components. It never throws for a malformed file, because the file is data of the folder that is described.

The unit is in `DepsFile.cs`, which also holds the data types `DepsLibrary` and `DepsEntry`.

#### Data Model

**DepsLibrary**: `sealed record` of the name, the version text, the type (`package`, `project`, `reference` or
`runtimepack`) and the SHA-512 of the package file as lowercase hexadecimal text, or null.

**DepsEntry**: `sealed record` of a library, the names of the libraries that it depends on, and the paths of its files.

**DepsFile**: `sealed class`, immutable: the application name (the file name without `.deps.json`), the entries of the
selected target in file order, and the names of the libraries of type `project`.

#### Key Methods

**Read**: Reads a file.

- *Parameters*: `string path`.
- *Returns*: the parsed file, or `null` when the file cannot be opened or is not JSON or its root is not an object.
- *Postconditions*: A file without `libraries` or `targets` gives no entries.

The target is the one that `runtimeTarget.name` names; without it, the last target, which is the runtime-specific one of
a self-contained publish. JSON comments and trailing commas are accepted, and everything that the reader does not know
is ignored. The hash is read from `sha512-` followed by base64 and must be 64 bytes. The files of a library are:

- an asset of `runtime` or `native`: its file name, because a publish folder is flat;
- an asset of `resources`: the file name under the folder of its `locale`;
- an asset of `runtimeTargets`: the path that the asset names.

#### Error Handling

- `Read` reports no diagnostic of its own and never throws for the content of the file: a file that cannot be opened
  (`IOException`, `UnauthorizedAccessException`), is not JSON (`JsonException`) or whose root is not an object gives
  `null`. The caller decides what that means; `FolderEngine` reports it as SBM3019 and goes on without the components of
  that file.
- A property of an unexpected JSON type is treated as absent, so a deps file of another SDK version gives less
  information instead of an error. A library without a recognized hash keeps a null hash.
- An entry of the selected target that has no library in `libraries` is kept as a library of type `package`, with the
  name and version split from its key, so that its files are still attributed.
- A key without a name (`/1.0.0`, or a white-space name) throws `FormatException`, which `Read` catches like the other
  content failures and returns `null` for: no component can be identified from such a library (decision D73). A key
  without a version is read, with an empty version.
- No error is propagated to the caller, so no exception type is documented for this unit.

#### Dependencies

- **.NET BCL**: `System.Text.Json` (`JsonDocument`), `FileStream` and `Path`.
- **ContentHashes**: `ToHex` converts the SHA-512 of a library into lowercase hexadecimal text (see *ContentHashes
  Design*).

#### Callers

- **FolderEngine**: reads each `*.deps.json` file of the folder that is described and uses the libraries, the
  dependencies and the file paths (see *FolderEngine Design*).

#### Design Decisions

- The reader accepts what the .NET runtime accepts, so an application that starts also reads.
- A library without a recognized hash keeps a null hash instead of failing: the hash is evidence, not a precondition.
