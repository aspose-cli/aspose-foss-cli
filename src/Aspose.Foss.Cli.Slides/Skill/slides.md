# PowerPoint files: `aspose-foss slides`

This page holds what is special to `.pptx`, `.ppsx` (show) and `.potx` (template) files. The rules for every product are in `SKILL.md`. The examples run from top to bottom in one directory. Save each JSON block under the name that the command after it gives to `--ops`.

## Commands

| Command | Does |
|---|---|
| `read`, `search` | Lists objects with their rows; finds text in shapes, tables and notes |
| `create`, `edit` | Makes a new presentation with one blank slide; writes a changed copy of a presentation |
| `convert` | Writes the presentation as `pptx`, `ppsx` or `potx`; there is no PDF and no picture of a slide |
| `extract` | Writes the pictures as files |

## Objects

| Address | Object | Changes |
|---|---|---|
| `presentation` | The file: slide count, title, author | set |
| `slide/1` | A slide, by position | set `name`, `hidden`; delete |
| `slide/1/shape/2` | A shape, text box, picture or table. **`2` is an id, not a position** | set, add, delete, move (stacking order) |
| `slide/1/shape/2/paragraph/1` | A paragraph: alignment, level, bullet | set, add at the end |
| `slide/1/shape/2/paragraph/1/run/1` | A piece of text in one format: font, size, color, `text` | set |
| `slide/2/shape/3/row/1`, `…/column/1` | A row or column of a table | set, add at the end, delete |
| `slide/2/shape/3/cell/1/2` | A table cell: row 1, column 2. It holds paragraphs and runs too | set |
| `slide/1/notes` | The speaker notes | set, add, delete |
| `section/1` | A named group of slides | set, add, delete |
| `image/1` | A picture stored in the file | read only; `extract` writes it |

Adds that make a shape: `textBox` (it reads back as an `autoShape` with text), `shape` (a rectangle), `autoShape`, `pictureFrame`, `table`. The action `merge_cells` merges table cells. `x` and `y` are points from the top left corner of the slide.

## Read and search

`deck.pptx` has three slides. Each has one shape, `shape/2`, with the text "Quarterly report", "Results" and "Next steps".

```sh
aspose-foss slides read deck.pptx --kind slide --kind shape
aspose-foss slides read deck.pptx --at slide/1
aspose-foss slides search deck.pptx --pattern "results"
```

- Start with the first command: a full read also lists every paragraph, run and cell.
- `text` of a shape, cell or notes holds one paragraph per line (`\n`). A table has no `text`: read its cells with `--at <address of the table> --kind cell`.
- **Charts, SmartArt diagrams and the shapes inside a group are invisible**: `read` does not list them and `search` does not find their text. An edit keeps them. A gap in the shape ids of a slide, such as `shape/2` and then `shape/5`, can be one (though PowerPoint also skips ids on its own, such as when adding a picture). Text on the slide master or a layout, such as a company name in the footer of every slide, is not read, found or changed either. So a search without hits does not prove that the text is missing: do not tell the user that it is absent. Say that you found it nowhere you can read, and name the slides with such gaps, whose charts or diagrams you cannot see.

## Create

A new presentation has one blank slide, 720 points wide and 540 high. For more slides, edit a presentation that has them.

```json
{"ops": [
  {"add": "textBox", "in": "slide/1", "args": {"x": 60, "y": 200, "width": 600, "height": 80, "text": "Welcome"}},
  {"add": "autoShape", "in": "slide/1", "args": {"shapeType": "Ellipse", "x": 310, "y": 320, "width": 100, "height": 100}, "props": {"fill.color": "#1F3864", "alternativeText": "Blue circle"}},
  {"set": "presentation", "props": {"title": "Welcome"}}
]}
```

```sh
aspose-foss slides create --ops welcome.json --out welcome.pptx
```

## Edit

**Change words and keep their format: set `text` of the run.** Setting `text` of a shape, cell or notes replaces all of it, and its alignment, font, size and color are lost. After that, format the new paragraphs and runs in the same batch.

```json
{"ops": [
  {"set": "slide/1/shape/2/paragraph/1/run/1", "props": {"text": "Annual report"}},
  {"set": "slide/3/shape/2", "props": {"text": "Next steps\nHire two people"}},
  {"set": "slide/3/shape/2/paragraph/1/run/1", "props": {"fontHeight": 28, "fontBold": true}},
  {"set": "slide/3/shape/2/paragraph/2", "props": {"alignment": "Left", "bullet.type": "Symbol", "bullet.char": "•"}},
  {"add": "table", "in": "slide/2", "args": {"x": 36, "y": 120, "columnWidths": [200, 120], "rowHeights": [30, 30]}}
]}
```

```sh
aspose-foss slides edit deck.pptx --ops text.json --out text.pptx
```

The result gives the id of a new shape in `at`: here the table is `slide/2/shape/3`. Use that address in the next edit. Add rows first, then fill the cells. Notes must be added before they are set. `logo.png` is any picture.

```json
{"ops": [
  {"add": "row", "in": "slide/2/shape/3"},
  {"set": "slide/2/shape/3/cell/1/1", "props": {"text": "Region", "fill.color": "#D9E2F3"}},
  {"set": "slide/2/shape/3/cell/1/2", "props": {"text": "Sales", "fill.color": "#D9E2F3"}},
  {"set": "slide/2/shape/3/cell/2/1", "props": {"text": "North"}},
  {"set": "slide/2/shape/3/cell/2/2", "props": {"text": "120"}},
  {"do": "merge_cells", "args": {"from": "slide/2/shape/3/cell/3/1", "to": "slide/2/shape/3/cell/3/2"}},
  {"add": "pictureFrame", "in": "slide/1", "args": {"image": "logo.png", "x": 600, "y": 450, "width": 60, "height": 40}},
  {"add": "notes", "in": "slide/1"},
  {"set": "slide/1/notes", "props": {"text": "Thank the team"}}
]}
```

```sh
aspose-foss slides edit text.pptx --ops table.json --out final.pptx
aspose-foss slides read final.pptx --at slide/2/shape/3 --kind cell
```

Delete slides from the back, so that the numbers of the others still hold.

```json
{"ops": [{"delete": "slide/3"}, {"delete": "slide/2"}]}
```

```sh
aspose-foss slides edit final.pptx --ops shorten.json --out short.pptx
```

## Other commands

```sh
aspose-foss slides extract final.pptx --what images --out-dir pictures
aspose-foss slides convert final.pptx --to ppsx --out final.ppsx
```

## Limits

- **Slides cannot be added, copied or reordered, and their layout cannot be changed.** Start from a presentation that has enough slides, change their content and delete the ones left over. **A template without slides** is of no use as it is: ask the user to open it in PowerPoint, add one slide of each layout they need, and save it as `.pptx`. Then edit that file.
- **You cannot look at the result.** There is no picture and no PDF output. Compare `x`, `y`, `width` and `height` of the shapes so that they do not overlap. **The slide size cannot be read**: infer it from the right and bottom edges of the shapes already there, and keep within them. Tell the user to check the positions in PowerPoint.
- **Deleting is not erasing.** A picture stays in the file after its frame or its slide is deleted, and `extract` still writes it. A deleted slide also leaves its charts and their embedded workbooks in the file. The CLI cannot remove them. When they are confidential, tell the user: opening and saving the file once in PowerPoint removes the charts and workbooks.
- A placeholder can take its place from the layout. When setting `x`, `y`, `width` or `height` gives `ENGINE_ERROR`, leave it there, or delete it and add a `textBox` where you want the text. When all four read 0, set all four in one operation or none.
- `fill.color` and `line.color` are missing when the color comes from the theme. Setting `null` removes the fill or line; on a run, that makes the text invisible.
- In one run, `latinFont` sets the font of Latin letters and digits, `eastAsianFont` that of Chinese, Japanese and Korean. `fontHeight` and the fonts are missing when the text takes them from its layout, so the size shown cannot be read: when asked to make text larger, say which size you set.
- **A run's color and fonts**: on a run you added, set in one op `fill.color`, then `latinFont`, then `eastAsianFont`. On other text, try the change: one that PowerPoint would drop is refused with `FEATURE_UNSUPPORTED`, and the message says whether another order helps; when it does not, tell the user to make that change in PowerPoint. A change accepted on text made elsewhere can still fail to show in PowerPoint, for example on a hyperlink, a highlight, a styled underline or right-to-left text: tell the user to check it there.
- **Only whole runs can be formatted.** A run cannot be split and none can be added, so a word inside a longer run cannot get a format of its own: tell the user. Do not put a line break into the `text` of a run. To add a line, use the add `paragraph`. To remove one, set the whole `text` of the shape again: paragraphs and runs cannot be deleted.
- On a paragraph, `spaceBefore` and `spaceAfter` use positive values for percent of line height and negative values for points.
- If editing `slide/<n>/notes` fails with `ENGINE_ERROR` because the notes page has no text body placeholder, delete `slide/<n>/notes`, add `notes` again, and set its `text` (other notes placeholders on that page are lost).
- New table rows and columns go to the end. A row or column that a merged cell crosses cannot be deleted, none can be added after a merged last one, and a merge cannot overlap an earlier merge. So add and delete rows and columns first, and merge last.
- The first section starts at `slide/1`, and each new one starts after all others. When deleting a slide is refused because of a section, delete the sections first, then the slide, and add the sections again.
- When a section is empty, slides and sections cannot be changed. Ask the user to remove the empty section in PowerPoint.
- `edit` writes the format of its input. To go from a template or show to a presentation, use `convert`; do not rename the file.
- **A presentation with a password is reported as `FILE_CORRUPT`.** Ask the user whether the file has a password; if it has, ask for a copy saved without one.
- Not possible: comments, picture bullets, `.ppt` and `.odp` files, files with a password, links, animations, transitions and backgrounds. Tell the user.
- **Comments are neither read nor written**: in presentations made by PowerPoint the engine puts them on the wrong slide, and changing one makes a file that PowerPoint cannot open. Tell the user to read or change comments in PowerPoint. An edit keeps the comments a file has.
