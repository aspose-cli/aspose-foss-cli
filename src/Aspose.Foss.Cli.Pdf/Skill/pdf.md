# PDF files: `aspose-foss pdf`

This page holds what is special to `.pdf` files. The rules for every product are in `SKILL.md`. The examples run from top to bottom in one directory. Save each JSON block under the name that the command after it gives to `--ops`.

## Commands

| Command | Does |
|---|---|
| `read`, `search` | Lists objects with their rows; finds text, with its page and rectangle |
| `create`, `edit` | Makes a new file; writes a changed copy of a file |
| `merge`, `split` | Joins files in the order given; writes one file for each `--pages` list. A part can hold other pages' content: before you hand some pages to someone, read Limits |
| `render` | One PNG or JPEG picture for each page, so that you can look at it; `--dpi` is 72 to 600, 150 when not given |
| `convert` | To `pdf`, `html`, `txt`, `tiff`, `pdfa-1b`, `pdfa-2b` or `pdfa-3b` with `--out`; to `md` or `svg` with `--out-dir`. Also a `.txt` file to `pdf` |
| `extract` | Page images, attachments or form data, as files |
| `sign`, `validate` | Adds a digital signature; checks a file against PDF/A, such as the output of a conversion, whose `log` lists only what was wrong before it |

## Objects

| Address | Object | Changes |
|---|---|---|
| `document` | The file: page count, title, author | set |
| `page/1` | A page: size, `rect`, `rotation`, `text` | set `rotation`, add, delete |
| `page/1/annotation/1` | A note, link or highlight | set, delete, add `link` |
| `field/applicant` | A form field by its full name, such as `field/person.name` | set `value`, `checked`, `readOnly` |
| `bookmark/1`, `bookmark/1/bookmark/1` | A bookmark, and one below it | set, add, delete |
| `signature/Signature1` | A digital signature | read only |
| `attachment/1` | An embedded file | read only; `extract` writes it |

Actions write on pages (`stamp_text`, `stamp_image`), append another file's pages (`insert_pages`), turn fields into page content (`flatten_form`), take content off a page (`redact_area`), and `encrypt` or `decrypt`. Every position is on the page as displayed, whatever its `rotation`, in points. A rectangle is `"left bottom right top"`. The `rect` of a page is the area that `render` shows, such as `0 0 595.28 841.89` for A4: read it, and keep every box inside it. **Its corner is not `0 0` on every page, so count from it**: 36 points from the left edge is left + 36. An alignment of `stamp_text` places the stamp within `width` and `height` counted from `0 0`: when `rect` is not `0 0 width height`, give `x` and `y` instead. Set `rotation` last in a batch, because it moves all positions.

## Read and search

`form.pdf` is a form of one page with the line "Application form", the text field `applicant`, the check box `approved` and the drop-down `city` (options Berlin and Paris).

```sh
aspose-foss pdf read form.pdf
aspose-foss pdf read form.pdf --kind field
aspose-foss pdf search form.pdf --pattern "application"
```

- The text of a page is its row `text`. The value of a field is not in it: read `field/…`.
- A page with an empty `text` is a scan, a blank page, or a page of a damaged file that was opened as a blank page. `render` it and look: when the picture is blank where the user expects content, tell the user that the file may be damaged before you merge, split or convert it.
- A `rect` is the box around a thing. Parts of its neighbors can lie in the same box: beside slanted text, in the next cell of a table, or in the lines of a long highlight. A hit in the `text` of a page has no `rect` when it runs over several lines, or is raised or lowered, such as a footnote mark. Search for the part on each line, or find the place in the rendered picture.

## Create

A new file has no pages: add them first. `logo.png` is any picture.

```json
{"ops": [
  {"add": "page", "in": "document"},
  {"add": "page", "in": "document"},
  {"do": "stamp_text", "args": {"page": "page/1", "text": "Annual report", "x": 72, "y": 760, "fontSize": 24}},
  {"do": "stamp_text", "args": {"page": "page/1", "text": "Account 4711", "x": 72, "y": 700, "fontSize": 12}},
  {"do": "stamp_text", "args": {"page": "page/2", "text": "- 2 -", "horizontalAlignment": "Center", "y": 20}},
  {"do": "stamp_image", "args": {"page": "page/1", "image": "logo.png", "x": 460, "y": 750}},
  {"add": "bookmark", "in": "document", "args": {"title": "Start", "page": "page/1"}},
  {"set": "document", "props": {"title": "Annual report"}}
]}
```

```sh
aspose-foss pdf create --ops report.json --out report.pdf
aspose-foss pdf render report.pdf --to png --pages "1-2" --out-dir report-pictures
aspose-foss pdf convert report.pdf --to txt --out report.txt
aspose-foss pdf convert report.txt --to pdf --out from-text.pdf
```

`stamp_text` does not wrap: a long line runs off the page. For running text, write a `.txt` file and convert it, like the last command; that wraps lines and adds pages. `add_text` has no font size or color, so use `stamp_text`.

## Edit

Fill a form. A check box takes `checked`; a drop-down or a radio group takes one of its options as `value`. To lock a filled form, `readOnly` keeps the fields, though any PDF editor can clear it; `flatten_form` turns them into page content for good. Say which one you did.

```json
{"ops": [{"set": "field/applicant", "props": {"value": "Li Lei"}},
  {"set": "field/approved", "props": {"checked": true}},
  {"set": "field/city", "props": {"value": "Paris"}}]}
```

```sh
aspose-foss pdf edit form.pdf --ops fill.json --out filled.pdf
```

Take content off a page (redact). A file with a form is refused, so flatten it first, in the same batch; the output has no form any more, so keep the original. The rectangle here is the `rect` of `field/applicant`. A field without `rect` has several controls: write a flattened copy and find each of them there. Then check the output:
- **Nothing else is gone.** Every letter whose middle is in the rectangle goes, also a neighbor's. The result has the page's `text` after the redaction: compare it with the `text` before. Also `render` the page before and after: outside the rectangle the two pictures must be the same, colors and drawings too. If more is missing or changed, start again from the input with a smaller rectangle, or stamp the lost text again. If that does not help, tell the user and do not hand the page out.
- **All that you meant is gone from every page.** Search for it: there must be no hit in the `text` of a page. A search cannot see drawn marks, such as a check box or a radio button, or the text in a scan: `render` the output and look.

```json
{"ops": [{"do": "flatten_form"}, {"do": "redact_area", "args": {"page": "page/1", "rect": "72 660 272 680"}}]}
```

```sh
aspose-foss pdf edit filled.pdf --ops redact.json --out redacted.pdf
aspose-foss pdf search redacted.pdf --pattern "Li Lei"
```

**A redacted file can still hold what you took off the page**, where no search and no rendered page shows it; even `extract --what images` can give a removed picture back. Its title, bookmarks and attachments keep their text too. When nobody may get it back, as with confidential data or a file for outsiders, make a new file from pictures of the redacted pages, and give out only that one. Each page is as wide and high as the `rect` of the old one and filled by its picture. Write the operations with a script when there are many pages. Tell the user that the text of the new file cannot be searched or copied.

```json
{"ops": [{"add": "page", "in": "document", "args": {"width": 612, "height": 792}},
  {"do": "stamp_image", "args": {"page": "page/1", "image": "redacted-pages/page-1.png", "x": 0, "y": 0, "width": 612, "height": 792}}]}
```

```sh
aspose-foss pdf render redacted.pdf --to png --dpi 200 --out-dir redacted-pages
aspose-foss pdf create --ops erased.json --out erased.pdf
```

Replace text on a page: search for it, redact the `rect` of the hit in white, stamp the new text there, and check the output as above. The old text can stay in the file. Here the same batch also sets a password to open the file, from the variable `PDF_PASSWORD`; set it yourself, as `SKILL.md` says under Passwords. **`encrypt` sets only a password to open**: whoever opens the file can change everything in it. To keep the values of a form from being changed, `flatten_form` as well.

```json
{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "72 700 145.38 713.2", "color": "#FFFFFF"}},
  {"do": "stamp_text", "args": {"page": "page/1", "text": "Account 5822", "x": 72, "y": 700, "fontSize": 12}},
  {"do": "encrypt", "args": {"passwordEnv": "PDF_PASSWORD"}}]}
```

```sh
aspose-foss pdf search report.pdf --pattern "Account 4711"
aspose-foss pdf edit report.pdf --ops replace.json --out locked.pdf
aspose-foss pdf read locked.pdf --password-env PDF_PASSWORD --kind page
```

## Other commands

Pages cannot be moved. To reorder them, split into parts and merge the parts in the new order. That loses the title, bookmarks and attachments, and makes several fields of one that is on several pages: ask the user first when the file has any. `signer.pfx` is a certificate with its key, and `PFX_PASSWORD` holds its password: set it yourself, as in Passwords. The `--rect` of `sign` takes whole numbers. Make it wide enough for the full certificate subject (200 points for a short name, 380 to 420 points for a full `CN=..., O=..., C=...` subject) and look at the rendered page: the text of the signature is cut off at the edge, not wrapped.

```sh
aspose-foss pdf merge report.pdf filled.pdf --out merged.pdf
aspose-foss pdf split merged.pdf --pages 3 --pages "1-2" --out-dir parts
aspose-foss pdf merge parts/part-1.pdf parts/part-2.pdf --out reordered.pdf
aspose-foss pdf extract filled.pdf --what form-json --out-dir form-data
aspose-foss pdf convert report.pdf --to pdfa-2b --out archive.pdf
aspose-foss pdf validate archive.pdf --profile pdfa-2b
aspose-foss pdf sign archive.pdf --certificate signer.pfx --certificate-password-env PFX_PASSWORD --rect "72 72 272 122" --out signed.pdf
aspose-foss pdf read signed.pdf --kind signature
```

## Limits

- **Deleting is not erasing either.** A deleted annotation, bookmark or page can stay in the file, and a part from `split` can hold the text and images of other pages. When that matters, make a new file from pictures, as for a redaction.
- **Only `sign` keeps signatures valid.** `edit`, `merge`, `split` and `convert --to pdf` write the file anew, and its signatures do not hold in the output (warning `SIGNATURES_INVALIDATED`). Ask the user before you change a signed file. Fill, redact and convert first, sign last. A signed file cannot be converted to PDF/A, even after `edit` or `merge` invalidates its signature: run `flatten_form` first to remove the signature field before converting. A file changed after signing still shows the box of the signature on the page, though the signature no longer holds: tell the user that it must be signed again.
- `valid` on a signature says that the signed content is unchanged. It does not say that the signer can be trusted.
- **Text the system has no font for is lost, with exit code 0.** This happens to Chinese, Japanese or Korean text on a Linux system without such a font, and to all text in a bare container without any font: pages are drawn blank. `add_text` and a converted `.txt` store `?`: read the page's `text`. A stamp or a filled field reads back correctly but is drawn blank: `render` the page and look. If text is missing, ask the user to install a font.
- A radio group, drop-down or list takes only Western European (Latin-1) text. For another option, such as a Chinese one, `flatten_field` the empty field and stamp the text where its `rect` was. The field is then gone: ask the user first. Fields cannot be added or deleted. For a field inside another field, use `flatten_form`, not `flatten_field`. `extract --what form-fdf` refuses non-Latin-1 text (such as Chinese), control characters or a no-break space; `form-xfdf` also refuses characters XML 1.0 forbids: use `form-xfdf` or `form-json` as listed, and tell the user which one you gave.
- A form that lists no fields can be an XFA form: `extract --what form-json` gives its data, unless all of it is in one stream, when no export writes a file; it cannot be filled. An XFA form exports only as `form-json`. A form with a list or drop-down whose selection is stored as an array exports in no format and shows an empty `value`, though `read` and `search` show its `selectedValues`: tell the user. A command that ends with no JSON at all can have met a damaged form whose fields contain themselves: `render` and `read --kind page` still work on such a file; tell the user.
- Links are the only annotations that can be added. Put `delete` and `redact_area` before the operations that add or change annotations of the same page: a batch that removes an annotation ahead of one it has already touched is refused.
- New and inserted pages go to the end. `split` drops the title, bookmarks and attachments, and `merge` keeps only those of its first file. Set the title and bookmarks again; attachments cannot be added. After deleting a page, delete the bookmarks that have lost their `page`.
- `merge` takes no password and writes an unencrypted file: write an open copy first, with `edit --password-env <name>` and the operations `{"ops": [{"do": "decrypt"}]}`. Parts from `split` keep the opening password (pass the user password when the file has both user and owner passwords). `convert` writes files without a password, except `--to pdf`. In `convert --to md`, two distinct images of the same size can be written as one shared file: check `resources/`, or use `extract --what images`.
- Not possible: Word, Excel or PowerPoint files in or out; HTML, Markdown or SVG in; text recognition in scans; table extraction (read the page's `text`); adding attachments; making a file smaller, except by building it anew from pictures of its pages, as for a redaction (check the size; its text can then not be searched or copied, so ask first). Tell the user.
