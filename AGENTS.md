# Aspose FOSS CLI repository guide

A local CLI on the Aspose FOSS engines for Cells, PDF and Slides. The executable is `aspose-foss`;
the caller is an AI agent. This guide holds what the code cannot tell you. Word documents are left
out until the Words engine can open a `.docx` on .NET 10; the project that adapted it is in the git
history, before the commit that removed `src/Aspose.Foss.Cli.Words`.

## What the tool is

Three promises, and nothing that mends or completes an engine:

1. **Read.** What a file holds, as the engine reads it.
2. **Write.** Only the change that was named. After the save the file is opened again and the
   changed place is read back.
3. **Convert and render.** The engine's own conversion and rendering.

**A declaration is the capability.** Every product states what it supports in the same way:
commands, formats, kinds and rows, adds, actions, the values of an option. Whatever is not
declared is refused, and the refusal names what was requested and what is available.

- A product only declares. It holds no "if unsupported, fail" code; `Core` and `Host` derive
  every refusal, the help and `schema` from the one declaration.
- The CLI writes the declaration; it never asks the engine what it supports.
- A row or argument that is written lists the members of its enumeration; only a row that is read
  lists all of the engine's members.
- Whatever enters a declaration has a test that passes on the real engine. What has no test
  does not enter.
- The CLI reaches a document only through the engine's public API. It parses no file format
  and reflects into no engine.

## Principles

1. **First principles.** Solve the constraint and the need that exist, in the most direct way.
2. **Architecture before code.** Say how the modules divide and decouple before writing: high
   cohesion, low coupling, dependencies in one direction, clear boundaries.
3. **Simple and readable.** One responsibility, short functions, flat flow with early returns,
   names that explain themselves, no dead code.
4. **No over-design, no over-defense.** No abstraction for a need that does not exist yet.
   Validate and handle errors only at a system boundary; code inside trusts its callers.

The system boundaries are four: the command line, the ops document, the file system, and an
exception thrown by an engine.

## Architecture

`Host` knows commands, `Core` knows tables, a product knows its engine.

| Project | Owns | May reference |
|---|---|---|
| `Aspose.Foss.Cli.Core` | The object-table model and algorithms; the types a command and a product describe themselves with; error codes. Performs no side effect: no file, console, command line or environment access | The BCL only |
| `Aspose.Foss.Cli.Host` | The command line and help, input checks, staging and publication, JSON output, the process boundary (exit codes, no network, a fixed culture), `schema`, Skills. Knows no table and no engine | `Core`, System.CommandLine |
| `Aspose.Foss.Cli.<Product>` | One engine: its table, how it opens and saves, its own commands, its Skill | `Core`, its own engine package, and a native library that engine needs on a platform |
| `Aspose.Foss.Cli` | `Program.cs`: the list of products | `Host`, the products |

- Project references enforce this. Do not add a reference the table does not list.
- A product assembly has one public type, `<Product>Product`, with one member, `Definition`.
  A test checks it.
- Products never reference each other.

Every product has the same shape. They differ in what they declare, never in structure:

```
Aspose.Foss.Cli.<Product>/
  <Product>Product.cs      the definition: the list of commands
  <Product>Documents.cs    open, create, save; engine exceptions
  <Product>Formats.cs      the formats this product uses
  Table/                   kinds and rows, locators, adds, actions
  Commands/                the commands only this product has
  Skill/                   this product's Skill
```

Where a change lands:

| Change | Touches |
|---|---|
| A row, an add or an action | One declaration in that product's `Table/` and one entry in its test data |
| A command of one product | One `CommandSpec` in that product's `Commands/` and one item in its `Definition` |
| A product | A new project, its package version, and one reference and one element in the executable |
| An engine upgrade | The package version and that one product project |
| The JSON envelope, exit codes, file safety, the command-line parser | `Host` only |
| The table language | `Core` only |

## Conventions

- Code, identifiers, comments and commit messages are in English. A comment says why, not what.
- A change reaches `master` only through a pull request. Its branch name, title and every commit
  subject follow [CONTRIBUTING.md](CONTRIBUTING.md#pull-requests), which a required check enforces.
- Package versions live in `Directory.Packages.props` only.
- A test guards one rule a caller cares about. Tests are written from the interface contract,
  not from the implementation.

## Build and test

```
dotnet build
dotnet test
```
