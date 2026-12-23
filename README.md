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

Download a package of the [latest release](https://github.com/aspose-cli/aspose-foss-cli/releases/latest):

- **An archive that needs no .NET**, for Windows x64 (`aspose-foss-<version>-win-x64.zip`), Linux x64
  or ARM64 with glibc, so not for Alpine (`aspose-foss-<version>-linux-x64.tar.gz`,
  `aspose-foss-<version>-linux-arm64.tar.gz`), and Apple Silicon macOS
  (`aspose-foss-<version>-osx-arm64.tar.gz`). Unpack it and put its folder `aspose-foss` on the
  `PATH`. For a newer version, delete the folder first. On macOS, if Gatekeeper blocks an archive
  downloaded from the web, clear its quarantine attribute first:
  `xattr -dr com.apple.quarantine aspose-foss`.
- **A .NET tool**, for a machine with the .NET 10 SDK. Put `Aspose.Foss.Cli.<version>.nupkg` in a
  folder of its own and install it from there:

  ```sh
  dotnet tool install --global --source <that folder> Aspose.Foss.Cli
  ```

  `--source` matters: the package is published only with the releases here, so a package of that
  name elsewhere is not ours. To replace a build of the same version, run
  `dotnet tool uninstall --global Aspose.Foss.Cli` first.

To make the packages yourself, use the .NET 10 SDK (10.0.300 or later) in a clone of this repository:
`dotnet run eng/pack.cs` writes all five to `artifacts`.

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

[SECURITY.md](https://github.com/aspose-cli/aspose-foss-cli/blob/master/SECURITY.md) says exactly how far these go, and what is not promised.

## Known defects and limits

Most of these are defects of the engines, and they go away only with a fixed engine. Where the CLI can
tell beforehand, it refuses with `FEATURE_UNSUPPORTED` and says why; the others happen without an
error. The Skill's product pages list them all, with what an agent does instead:
[PDF](https://github.com/aspose-cli/aspose-foss-cli/blob/master/src/Aspose.Foss.Cli.Pdf/Skill/pdf.md#limits),
[Slides](https://github.com/aspose-cli/aspose-foss-cli/blob/master/src/Aspose.Foss.Cli.Slides/Skill/slides.md#limits),
[Cells](https://github.com/aspose-cli/aspose-foss-cli/blob/master/src/Aspose.Foss.Cli.Cells/Skill/cells.md#limits).

Every product:

- **Platforms.** Windows x64, Linux x64 and ARM64, and macOS ARM64 (Apple Silicon) are tested;
  Intel macOS and Windows ARM64 are not.
- **Fonts.** The CLI brings none. Text without an embedded font is drawn with the system's fonts, so
  pixels and, in `cells convert`, page breaks can differ between Windows and Linux.
- **Chinese, Japanese and Korean** need an installed font with the characters. Without one they are
  drawn as boxes or not at all, and PDF `add_text` and `convert` from `.txt` store question marks in
  their place, without an error: look at the read-back.

PDF:

- A truncated or damaged file can open without an error, as pages without text. `render` a page whose
  `text` is empty to tell it from a scan.
- A drop-down or list takes only Western European (Latin-1) options. One whose selection is stored as
  an array reads with an empty `value` and exports in no format, though `read` and `search` show its
  `selectedValues`. Fields cannot be added or deleted.
- `extract --what form-fdf` takes only Latin-1 text. An XFA form cannot be filled and exports only as
  JSON.
- Attachments can be extracted, not added or deleted. Tables cannot be extracted.
- `validate` can find a file not compliant without saying why.
- Two rare page settings are ignored, in reading, rendering and placing alike: a rotation the page
  inherits from the page tree, and `UserUnit`. Other viewers show such a page, and what was placed on
  it, turned or larger.
- Redacting, deleting and `split` do not erase content from the file, and a rewrite breaks signatures:
  see [SECURITY.md](https://github.com/aspose-cli/aspose-foss-cli/blob/master/SECURITY.md).
- The alignments of `stamp_text` place the stamp within the page's full size counted from `0 0`, so
  on a page whose visible area (`rect`) is cropped or moved they can put it off the page. Give `x` and
  `y` there.
- A damaged form whose fields contain themselves makes the engine overflow its stack when it reads
  the fields: the process ends at once, without a JSON error. `render` and page reads (`read --kind
  page`, `read --at page/1`) still work on such a file.

Slides:

- Charts, SmartArt and the text of slide masters are out of reach: `read` and `search` do not show
  them, and they cannot be changed or deleted.
- Slides cannot be added, copied or reordered, nor their layout changed. The slide size cannot be read.
- Comments are neither read nor written: the engine puts them on the wrong slide, and a changed one
  makes a file that PowerPoint cannot open. An edit keeps the comments a file has.
- A new color or font on text made elsewhere is refused where PowerPoint would drop it. An accepted
  one can still fail to show, for example on a hyperlink or highlighted text: check it in PowerPoint.
- A deleted slide leaves its charts and their embedded workbooks in the file.
- A picture bullet cannot be set: the engine writes it without its picture, and PowerPoint cannot open
  the file.
- A presentation with a password cannot be opened; it is reported as `FILE_CORRUPT`.

Cells:

- An existing workbook can be read, searched and converted, not edited: saving it would lose what the
  engine does not model, such as pivot tables and macros.
- `cells create` refuses to save a workbook whose active sheet is hidden. If you hide it, set
  `workbook.activeSheet` to the name of a visible sheet in the same batch.
- Formulas are stored, not calculated. A formula without a cached value reads empty and is printed
  blank; a cell that shares the formula of another reads only its value.
- A new chart shows one series, titled "Chart 1", with the legend "Series1" and no category names.
- Not offered, because Excel cannot open or misreads what the engine writes: the shape `Cylinder`, the
  chart type `Contour` and the conditional format `TimePeriod`. A `CellValue` rule without an
  `operator` is refused for the same reason.
- No frozen panes, password on sheet protection, pivot tables, sorting or inserted rows; no `.xls`,
  `.xlsm` or `.csv` files. A workbook with a password cannot be opened; it is reported as
  `FILE_CORRUPT`.
- In `convert --to pdf`, content wider than its column is cut off, and a conditional format that compares
  text is not drawn (Excel shows it). A workbook from another program
  can lose its headers and footers, and fills that some libraries, such as openpyxl, write with a zero
  alpha. The text is drawn as outlines, so it cannot be searched or copied.

## Build and test

```sh
dotnet build -c Release
dotnet test -c Release --no-build
```

[AGENTS.md](https://github.com/aspose-cli/aspose-foss-cli/blob/master/AGENTS.md) holds the architecture and the rules for a change,
and [CONTRIBUTING.md](https://github.com/aspose-cli/aspose-foss-cli/blob/master/CONTRIBUTING.md) how to propose one.

## License

[MIT](https://github.com/aspose-cli/aspose-foss-cli/blob/master/LICENSE). The engines, `Aspose.Cells.FOSS`, `Aspose.PDF.FOSS` and `Aspose.Slides.FOSS`, are NuGet
packages under the same license.
