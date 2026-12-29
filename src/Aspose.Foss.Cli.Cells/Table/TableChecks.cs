using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>
/// Excel requires these conditions only in the saved workbook. Later operations in a batch can still satisfy them.
/// </summary>
internal static class TableChecks
{
    public static void Check(Workbook book)
    {
        // Excel keeps the names of tables and defined names, of any scope, in one namespace whatever the case;
        // the engine checks a table's name only against the tables of its own sheet.
        Dictionary<string, string> taken = new(StringComparer.OrdinalIgnoreCase);
        foreach (DefinedName defined in book.DefinedNames)
        {
            taken.TryAdd(defined.Name, $"the defined name {defined.Name}");
        }

        foreach (Worksheet sheet in book.Worksheets)
        {
            for (int index = 0; index < sheet.ListObjects.Count; index++)
            {
                ListObject table = sheet.ListObjects[index];
                string at = Locators.Address("sheet", sheet.Name, "table", Locators.Ordinal(index));
                if (!taken.TryAdd(table.DisplayName, $"table {table.DisplayName} on sheet {sheet.Name}"))
                {
                    throw Refusal($"table {table.DisplayName} on sheet {sheet.Name} has the name of {taken[table.DisplayName]}, whatever the case, and Excel "
                        + "would have to repair the file: tables and defined names share one set of names. Give the table another displayName.", at);
                }

                if (table.EndRow >= A1.Rows)
                {
                    throw Refusal($"table {table.DisplayName} on sheet {sheet.Name} reaches row {table.EndRow + 1}, past the last row of a sheet ({A1.Rows}): "
                        + "the engine would write a file Excel has to repair. Place the table higher on the sheet or leave showTotals off.", at);
                }

                Area area = Area.Of(table.StartRow, table.StartColumn, table.EndRow, table.EndColumn);
                int dataRows = table.EndRow - table.StartRow + 1 - (table.ShowHeaderRow ? 1 : 0) - (table.ShowTotals ? 1 : 0);
                if (table.ShowHeaderRow && dataRows < 1)
                {
                    throw Refusal($"table {table.DisplayName} on sheet {sheet.Name} ({area}) has a header row and no data row: "
                        + "Excel requires at least one data row below the header row. Include at least two rows in the table's area, or set hasHeaders to false.", at);
                }

                for (int otherIndex = 0; otherIndex < index; otherIndex++)
                {
                    ListObject other = sheet.ListObjects[otherIndex];
                    Area otherArea = Area.Of(other.StartRow, other.StartColumn, other.EndRow, other.EndColumn);
                    if (area.Overlaps(otherArea))
                    {
                        throw Refusal($"table {table.DisplayName} ({area}) overlaps table {other.DisplayName} ({otherArea}) on sheet {sheet.Name}: "
                            + "Excel allows no overlapping tables and would have to repair the file. Move one of the tables or leave showTotals off.", at);
                    }
                }

                foreach (CellArea merged in sheet.Cells.MergedCells)
                {
                    Area mergeArea = CellsTable.AreaOf(merged);
                    if (area.Overlaps(mergeArea))
                    {
                        throw Refusal($"table {table.DisplayName} ({area}) overlaps merged cells {mergeArea} on sheet {sheet.Name}: "
                            + "Excel allows no merged cells in a table and would have to repair the file.", at);
                    }
                }

                if (table.ShowHeaderRow)
                {
                    CheckHeaders(sheet, table, at);
                }
            }

            CheckComparisons(sheet);
        }

        Worksheet active = book.Worksheets[book.Worksheets.ActiveSheetIndex];
        if (active.VisibilityType != VisibilityType.Visible)
        {
            throw Refusal($"The active sheet '{active.Name}' is {active.VisibilityType}. Excel requires a visible active sheet. "
                + "Set its visibilityType to Visible or set workbook.activeSheet to the name of a visible sheet.",
                Locators.Address("sheet", active.Name));
        }
    }

    /// <summary>
    /// The engine writes incomplete conditional formatting rules (missing operator or required formulas) as malformed
    /// <c>&lt;cfRule&gt;</c> elements that Excel cannot open.
    /// </summary>
    private static void CheckComparisons(Worksheet sheet)
    {
        for (int index = 0; index < sheet.ConditionalFormattings.Count; index++)
        {
            FormatConditionCollection format = sheet.ConditionalFormattings[index];
            for (int rule = 0; rule < format.Count; rule++)
            {
                FormatCondition condition = format[rule];
                string? reason = condition switch
                {
                    { Type: FormatConditionType.CellValue, Operator: OperatorType.None } =>
                        "is a CellValue rule without a comparison, and Excel cannot open a file that holds one. Give the rule an operator, such as GreaterThan or Between.",
                    {
                        Type: FormatConditionType.CellValue or FormatConditionType.Expression or FormatConditionType.ContainsText
                            or FormatConditionType.NotContainsText or FormatConditionType.BeginsWith or FormatConditionType.EndsWith,
                        Formula1: null or "",
                    } => $"is a {condition.Type} rule without formula1, and Excel cannot open a file that holds one. Give the rule a non-empty formula1.",
                    { Type: FormatConditionType.CellValue, Operator: OperatorType.Between or OperatorType.NotBetween, Formula2: null or "" } =>
                        $"is a CellValue rule with operator {condition.Operator} and without formula2, and Excel cannot open a file that holds one. Give the rule a non-empty formula2.",
                    _ => null,
                };
                if (reason is not null)
                {
                    string place = CellsTable.FirstArea(format).Place;
                    string ordinal = Locators.Ordinal(rule);
                    throw Refusal(
                        $"rule {ordinal} of the conditional format on {place} of sheet {sheet.Name} {reason}",
                        Locators.Address("sheet", sheet.Name, "conditionalFormatting", place, "rule", ordinal));
                }
            }
        }
    }

    /// <summary>
    /// The engine names each column when the table is added: after the text of its header cell, or ColumnN when the
    /// cell holds none. Excel repairs a file in which a header cell differs from its column's name, holds a formula,
    /// or two names are alike but for case; and it reads a carriage return in a cell as a line feed, but not in a column's name.
    /// </summary>
    private static void CheckHeaders(Worksheet sheet, ListObject table, string at)
    {
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        for (int column = table.StartColumn; column <= table.EndColumn; column++)
        {
            Cell cell = sheet.Cells[table.StartRow, column];
            string name = table.ListColumns[column - table.StartColumn].Name;
            string? fault = cell.Formula.Length > 0
                ? $"holds the formula \"{cell.Formula}\", and Excel allows no formula in a table's header cell"
                : cell.Value switch
                {
                    null or "" => "is empty",
                    string text when text.Contains('\r') => "holds a carriage return, which Excel would read as a line feed in the cell but not in the column's name",
                    string { Length: > 255 } => "holds more than 255 characters, the most a column's name has",
                    string text when text != name => $"holds \"{text}\", but the engine named the column \"{name}\" when the table was added",
                    string text when !seen.Add(text) => $"holds \"{text}\", which another of its header cells holds too, whatever the case",
                    string => null,
                    object value => $"holds {value}, which is not text",
                };
            if (fault is not null)
            {
                throw Refusal($"table {table.DisplayName} on sheet {sheet.Name} has a header row, and its header cell {new A1(table.StartRow, column)} {fault}: "
                    + "the engine would write a file Excel has to repair. Before adding the table, write in each header cell a text without a carriage return "
                    + "that differs from the others in more than case, and leave the header row as it is afterwards.", at);
            }
        }
    }

    private static CliError Refusal(string message, string at) => new(ErrorCode.FEATURE_UNSUPPORTED, message, new JsonObject { ["at"] = at });
}
