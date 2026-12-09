# Aspose FOSS CLI

`aspose-foss` reads, edits, converts and renders PDF files, PowerPoint presentations and Excel
workbooks on your own machine with the Aspose FOSS engines; its main caller is an AI agent. Over
calling an engine directly it gives one command language for every product, edits that are written
completely or not at all and read back from the saved file, and errors that say what is possible.

## What it can do

| Product | Files | Commands |
|---|---|---|
| `pdf` | `.pdf` | `read`, `search`, `create`, `edit`, `render` (PNG, JPEG), `merge`, `split`, `extract` (images, attachments, form data), `sign`, `validate` (PDF/A), `convert` (from PDF or `.txt` to PDF, PDF/A, HTML, Markdown, SVG, TIFF or text) |
| `slides` | `.pptx`, `.ppsx`, `.potx` | `read`, `search`, `create`, `edit`, `extract` (images), `convert` (between the three) |
| `cells` | `.xlsx` | `read`, `search`, `create`, `convert` (to PDF) |

Not there: Word documents, since the Words engine (26.4.0) cannot open an ordinary `.docx` on .NET 10;
and editing an existing workbook, since the Cells engine loses what it does not model, such as pivot
tables and macros, when it saves one.

`aspose-foss schema` lists every command; `aspose-foss schema pdf/ops` (`slides/ops`, `cells/ops`)
lists every object, what can be set on it and every operation. `--help` works at every level.

## Install

There is no published package yet. Make the packages with the .NET 10 SDK (10.0.300 or later), in a
clone of this repository:

```sh
dotnet run eng/pack.cs
```

They are in `artifacts`:

- **An archive that needs no .NET**, for Windows (`aspose-foss-<version>-win-x64.zip`) and for Linux
  with glibc, so not for Alpine (`aspose-foss-<version>-linux-x64.tar.gz`). Unpack it and put its folder `aspose-foss` on the `PATH`.
  For a newer version, delete the folder first.
- **A .NET tool**, for a machine with the .NET 10 SDK:

  ```sh
  dotnet tool install --global --source artifacts Aspose.Foss.Cli
  ```

  `--source` matters: nobody has published this name, so a package of that name elsewhere is not ours.
  To replace a build of the same version, run `dotnet tool uninstall --global Aspose.Foss.Cli` first.

A desktop Linux has what the CLI needs from the system. A server or a container can lack it:

- ICU (on Debian and Ubuntu `libicu` with a number, such as `libicu74`). Without it nothing runs.
- At least one font, such as `fonts-dejavu-core`. Without any, pages are drawn without their text.
- fontconfig and freetype (`libfontconfig1` brings both), for `cells convert`.

## Quick start

In an empty directory, save this as `create.json`:

```json
{"ops": [
  {"add": "page", "in": "document"},
  {"do": "add_text", "args": {"page": "page/1", "text": "Quarterly report", "x": 72, "y": 760}}
]}
```

Create a PDF with it and read what the PDF holds. Every object comes with its address, `at`:

```sh
aspose-foss pdf create --ops create.json --out report.pdf
aspose-foss pdf read report.pdf
```

To change something, name its address. Save this as `edit.json`:

```json
{"ops": [
  {"set": "document", "props": {"title": "Quarterly report"}},
  {"add": "bookmark", "in": "document", "args": {"title": "Start", "page": "page/1"}}
]}
```

```sh
aspose-foss pdf edit report.pdf --ops edit.json --out edited.pdf
aspose-foss pdf render edited.pdf --to png --out-dir pages
```

The edit answers with each object as the saved file now holds it (one line, wrapped here, with the
path shortened), and the last command draws the page into `pages/page-1.png`:

```
{"format":"pdf","encrypted":false,"ops":[
  {"at":"document","now":{"pageCount":1,"title":"Quarterly report","author":"","subject":"","keywords":"","creator":"Aspose.PDF.FOSS for .NET"}},
  {"at":"bookmark/1","now":{"title":"Start","page":1}}],
 "output":{"path":"…/edited.pdf","sizeBytes":960}}
```

## Give it to an agent

The CLI carries a Skill that teaches an agent to use it. Install it where your agent looks for
Skills, and have `aspose-foss` on the `PATH` the agent runs with:

```sh
aspose-foss skill install --dir .claude/skills
```

| Agent | In a project | For the user |
|---|---|---|
| Claude Code | `.claude/skills` | `~/.claude/skills` |
| Codex, and other agents that follow the open convention | `.agents/skills` | `~/.agents/skills` |
| OpenCode | `.opencode/skills` | `~/.config/opencode/skills` |

This writes the folder `aspose-foss` there. After an update of the CLI run it again with
`--overwrite`: it replaces the files it installs, even changed ones, and leaves others alone. The CLI
does not expand `~`; if your shell does not either, write the home directory out.

## What a caller can rely on

- **One answer.** Success is one line of JSON on stdout and exit code 0. Failure is one line of JSON on
  stderr with a stable `code`, and exit code 2 (usage), 3 (input file or password), 4 (operations and
  addresses), 5 (output), 6 (not supported, or failed in the engine) or 1 (internal error). Only
  `--help` and `--version` print plain text.
- **All or nothing.** Output appears only when everything worked; otherwise the target stays as it was.
  `skill install --overwrite` is the exception: it replaces its files one by one.
- **Read-back.** `create` and `edit` open the saved file again and report the objects from there. If
  the engine did not save one, that is an error and nothing is written.
- **No silent overwriting.** A file, the input included, is replaced only with `--overwrite`. The
  directory given to `--out-dir` must not exist yet.
- **No network.** Nothing a document refers to is fetched, neither an address nor a file.
- **Helpful refusals.** An unknown command, option, format or property is refused, and
  `details.available` lists those there are. What an engine cannot do is refused with the reason.

[SECURITY.md](SECURITY.md) says exactly how far these go, and what is not promised.

## Limits that come from the engines and the system

- **Platforms.** Windows and Linux on x64 are tested; macOS and ARM are not.
- **Fonts.** The CLI brings none. Text without an embedded font is drawn with the system's fonts, so
  pixels and, in `cells convert`, page breaks can differ between Windows and Linux.
- **Chinese, Japanese and Korean** need an installed font with the characters. Without one they are
  drawn as boxes or not at all, and PDF `add_text` and `convert` from `.txt` store question marks in
  their place, without an error: look at the read-back.
- **Two rare PDF page settings** are ignored, in reading, rendering and placing alike: a rotation the
  page inherits from the page tree, and `UserUnit`. Other viewers show such a page, and what was placed
  on it, turned or larger.

## Build and test

```sh
dotnet build -c Release
dotnet test -c Release --no-build
```

[AGENTS.md](AGENTS.md) holds the architecture and the rules for a change.

## License

[MIT](LICENSE). The engines, `Aspose.Cells.FOSS`, `Aspose.PDF.FOSS` and `Aspose.Slides.FOSS`, are NuGet
packages under the same license.
