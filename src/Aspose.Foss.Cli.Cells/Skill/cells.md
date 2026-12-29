# Excel files: `aspose-foss cells`

This page holds what is special to `.xlsx` files. The rules for every product are in `SKILL.md`. The examples run from top to bottom in one directory. Save each JSON block under the name that the command after it gives to `--ops`.

## Commands

| Command | Does |
|---|---|
| `read`, `search` | Lists objects with their rows; finds text in the cells of a range |
| `create` | Makes a new workbook from an ops document |
| `convert` | Writes a workbook as PDF: every visible sheet, so give a sheet `"visibilityType": "Hidden"` when you create it to leave it out |

**There is no `edit`.** The CLI never changes an existing workbook. See Edit below.

## Objects

| Address | Object | Changes in `create` |
|---|---|---|
| `workbook` | The file: sheet count, active sheet, title | set |
| `sheet/Stock` | A sheet, by its exact name; add one with `{"add": "sheet", "in": "workbook", "args": {"name": "Stock"}}` | set, add |
| `sheet/Stock/cell/B2` | A cell: `value`, `formula`; `text` (as displayed) is read only | set |
| `sheet/Stock/cell/B2/style` | The format of a cell: font, fill, borders, `numberFormat` | set |
| `sheet/Stock/range/A1:C9` | A block of at most 10,000 cells | used by actions and `--at` |
| `sheet/Stock/row/1`, `sheet/Stock/column/A` | Height; width in characters | set |
| `sheet/Stock/pageSetup`, `sheet/Stock/protection` | Printing and PDF layout; sheet protection | set |
| `sheet/Stock/comment/B2`, and `hyperlink`, `validation` with an area such as `B2:B9` | Objects named by the cells they are on | add, set |
| `sheet/Stock/merge/A1:C1`, `sheet/Stock/conditionalFormatting/B2:B9` (and its `…/rule/1`) | Merged cells; conditional formats (`rule` takes `add, set`) | add |
| `sheet/Stock/table/1`, `…/chart/1`, `…/picture/1`, `…/shape/1` | Objects by position | add, set (not charts) |
| `name/Total` | A defined name | add, set |

Write cell references in capitals: `B2`, `A1:C9`. Put the address in quotes when the sheet name holds a space: `"sheet/My Data/cell/A1"`. The action `write_values` fills a block of cells, and `apply_style` formats one.

## Read and search

`stock.xlsx` has the sheet `Stock` with the headings Item, Qty and Price in `A1:C1`, and Pens and Ink in the rows below.

```sh
aspose-foss cells read stock.xlsx
aspose-foss cells search stock.xlsx --at sheet/Stock/range/A1:Z300 --pattern ".+" --regex --limit 500
aspose-foss cells read stock.xlsx --at sheet/Stock/range/A1:C3 --kind cell
aspose-foss cells search stock.xlsx --at sheet/Stock/range/A1:Z300 --pattern "pens"
```

- The first command gives the sheet names. **It lists no cells**: cells are read only through a range or an address.
- The second command lists every cell that shows something, and skips the empty ones. Use it to find out where the data is.
- **A search without a range does not look in cells.** It looks only in comments, links and names, and "no hits" then says nothing about the cells.
- **The size of a sheet cannot be read, and an empty edge of your range does not prove that nothing follows.** Go on to the right and below, such as `AA1:AZ300` and `A301:Z600`, and tell the user which ranges you looked at. A range holds at most 10,000 cells.
- `value` is the stored value, `text` is how it is displayed. A date reads as `2026-09-28T00:00:00`.
- **A formula without a stored result reads as empty**: no `value`, an empty `text`, and `search ".+"` skips it. Before you say a cell is empty, read the range with `--kind cell` and look at its `formula`. Nothing calculates it: work the result out from the cells it names when you need it. In a PDF the cell prints blank: tell the user.

## Create

A new workbook has one sheet, `Sheet1`. Rename it first, then add the other sheets in their order.

```json
{"ops": [
  {"set": "sheet/Sheet1", "props": {"name": "Sales"}},
  {"do": "write_values", "args": {"cell": "sheet/Sales/cell/A1", "values": [["Region", "Date", "Sales", "Checked"], ["North", 46293, 1200.5, "yes"], ["South", 46294, 840], ["Total"]]}},
  {"set": "sheet/Sales/cell/C4", "props": {"value": 2040.5, "formula": "SUM(C2:C3)"}},
  {"do": "apply_style", "args": {"range": "sheet/Sales/range/A1:D1", "style": {"font.isBold": true, "pattern": "Solid", "foregroundColor": "#D9E2F3"}}},
  {"do": "apply_style", "args": {"range": "sheet/Sales/range/B2:B3", "style": {"numberFormat": "yyyy-mm-dd"}}},
  {"do": "apply_style", "args": {"range": "sheet/Sales/range/C2:C4", "style": {"numberFormat": "#,##0.00"}}},
  {"set": "sheet/Sales/column/A", "props": {"width": 16}},
  {"set": "sheet/Sales/column/B", "props": {"width": 12}},
  {"set": "sheet/Sales/column/C", "props": {"width": 14}},
  {"add": "validation", "in": "sheet/Sales", "args": {"area": "C2:C3"}, "props": {"type": "Decimal", "operator": "GreaterOrEqual", "formula1": "0", "showError": true}},
  {"add": "validation", "in": "sheet/Sales", "args": {"area": "D2:D3"}, "props": {"type": "List", "formula1": "\"yes,no\"", "inCellDropDown": true, "showError": true}},
  {"add": "comment", "in": "sheet/Sales", "args": {"cell": "C4"}, "props": {"note": "North and South"}},
  {"add": "hyperlink", "in": "sheet/Sales", "args": {"area": "A4:A4", "address": "https://example.com/sales"}, "props": {"textToDisplay": "Total"}},
  {"add": "table", "in": "sheet/Sales", "args": {"area": "A1:D3", "hasHeaders": true}, "props": {"displayName": "SalesTable"}},
  {"add": "conditionalFormatting", "in": "sheet/Sales", "args": {"area": "C2:C3", "type": "CellValue", "operator": "LessThan", "formula1": "1000"}},
  {"set": "sheet/Sales/conditionalFormatting/C2:C3/rule/1", "props": {"style.pattern": "Solid", "style.foregroundColor": "#FFC7CE"}},
  {"add": "chart", "in": "sheet/Sales", "args": {"type": "Column", "data": "Sales!$C$2:$C$3", "area": "F2:L16"}},
  {"set": "sheet/Sales/pageSetup", "props": {"orientation": "Landscape", "fitToPagesWide": 1, "fitToPagesTall": 0}}
]}
```

```sh
aspose-foss cells create --ops sales.json --out sales.xlsx
aspose-foss cells read sales.xlsx --at sheet/Sales/range/A1:D4 --kind cell
```

- **The active sheet must be visible at the end of the batch.** If you hide it, choose a visible sheet in the same batch. For example, use `{"set":"workbook","props":{"activeSheet":"Sales"}}` to open on the visible Sales sheet. The CLI never switches sheets for you.
- **Formulas are stored, not calculated.** Work out the result yourself and write `value` before `formula` in the same `set`. The other way round, the formula is lost. With `formula` alone, the cell reads empty and prints blank.
- **A date is a number with a date format**: the days since 1899-12-30, so 2026-09-28 is 46293. The text `"2026-09-28"` stays text.
- `write_values` takes one array for each row. `null` skips a cell. Text stays text, also `"12"` and `"=A1"`.
- **Write an ID, a card or phone number, or any code that must keep every digit as text**, such as `"110101199003071234"`: Excel keeps 15 significant digits of a number. A whole number past 9007199254740992 is refused; written with a point or an exponent, it is rounded instead.
- **One `write_values`, and any range, holds at most 10,000 cells.** Split larger blocks by rows: for 1,200 rows of 20 columns, write rows 1 to 500 with the `cell` `A1`, rows 501 to 1000 with `A501` and the rest with `A1001`, and style `A1:T500`, `A501:T1000` and `A1001:T1200`.
- An `area` in `args` always has two corners: write one cell as `B2:B2` (a `merge` needs at least two cells, and keeps both corners in its address). For `hyperlink`, `validation` and `conditionalFormatting`, a single-cell area's address ends in `B2`; `table`, `picture`, `shape` and `chart` are numbered from `1`.
- **A hyperlink's `textToDisplay` does not fill an empty cell**: also write the cell's `value`, or the cell reads empty and prints blank in PDF.
- **`fitToPagesWide` alone also fits the sheet on one page in height**, however long it is. Add `"fitToPagesTall": 0`, as above, to let it run over as many pages as it needs.
- **A table with `"hasHeaders": true` needs a header row of text, written before the table is added and not changed after**: every cell filled and no two the same, case ignored. A number, a formula, a blank, a heading over 255 characters, a repeated heading, a header-only table (no data row) or a later change is refused. A table name and a defined name are Excel names (a letter first, then letters, digits, `_` or `.`; not like `A1`), and no table has the name of another table or of a defined name. Give every table its own `displayName`: the engine names a new table Table1 on each sheet.
- **A chart shows one series, with the title "Chart 1", the legend "Series1" (a bare color square in PDF) and no category names**, and none of them can be set. Write the title and the names in cells beside the chart. Its `data` must not hold `&` or `<`: chart the cells of a sheet whose name has neither, such as a sheet whose cells are formulas like `='R&D'!B2`.
- For many rows, generate the ops document with a script. Other files, such as `.csv`, you read yourself, in their own encoding: an export from a Chinese system is often GBK.

## Edit

**A workbook that you made with `create`:** keep its ops document, change it, and create the file again.

```sh
aspose-foss cells create --ops sales.json --out sales.xlsx --overwrite
```

**A workbook that someone else made** cannot be changed. Tell the user, and offer one of these:
- List the changes for the user to make in Excel: sheet, cell, new value.
- Read the data and create a new workbook under a new name. It holds only what you write into it; everything else of the original is missing. Never overwrite the original.

## Other commands

```sh
aspose-foss cells convert sales.xlsx --to pdf --out sales.pdf
aspose-foss pdf render sales.pdf --to png --out-dir sales-pages
```

**Look at every page picture before you hand the PDF over.** The second command draws one picture per page. Headers and footers set in `pageSetup` do not draw in the PDF, a workbook that someone else made can also lose its fills, and text can be cut off at the edge of its column. Tell the user what is missing or cut off.

## Limits

- **In the PDF, content wider than its column is cut off, and a formatted number loses its first digits.** Set a `width` for every column, or `wrapText` for text, before you convert. Widths do not adjust by themselves. A conditional format that compares text, such as a cell equal to `"未回款"`, is not drawn in the PDF, though Excel shows it: where the PDF must show it, set the fill itself.
- The PDF uses the fonts of this system, so the number of pages can differ between systems. On a system without a Chinese, Japanese or Korean font, such text is drawn as boxes: ask the user to install a font.
- An empty `formula` does not prove that the cell has no formula: a cell that shares the formula of another cell reads only its value.
- Rename a sheet before you write formulas that name it: they are not updated. Sheets cannot be deleted or reordered.
- A validation refuses wrong input only with `"showError": true`.
- For several rules on the same cells, add one `conditionalFormatting` and then `rule` to it. Two formats with the same first area are refused. A `CellValue` rule needs an `operator` (and `formula1`, plus `formula2` for `Between`/`NotBetween`). A cell takes one comment; links and validations must not overlap; tables must not overlap each other or merged cells, and a table header cell cannot hold a formula.
- **A workbook with a password is reported as `FILE_CORRUPT`.** Ask the user whether the file has a password; if it has, ask for a copy saved without one.
- Not possible: `.xls`, `.xlsm` and `.csv` files, files with a password, a password on sheet protection, pivot tables, frozen panes, sorting, inserting rows. Tell the user.
