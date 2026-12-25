namespace Vairas.DocumentManagement.Rendering;

/// <summary>The table of training records in a journal or a report: one row for each record.</summary>
public static class EvidenceTable
{
    // Widths in twentieths of a point; together they fill the page between the margins.
    private const string TableWidthDxa = "9000";
    private const string TypeColumnWidth = "1200";
    private const string IntervalColumnWidth = "2200";
    private const string MinutesColumnWidth = "1000";
    private const string FactsColumnWidth = "4600";

    private const string BorderColor = "D9D9D9";
    private const string HeaderFill = "E8E8E8";
    private const string CellFill = "FFFFFF";
    private const uint BorderSize = 4;
    private const string TimeFormat = "yyyy-MM-dd HH:mm zzz";

    public static Table Create(EvidenceRow[] rows)
    {
        var table = new Table(
            new TableProperties(
                new TableWidth { Width = TableWidthDxa, Type = TableWidthUnitValues.Dxa },
                new TableBorders(
                    CreateBorder<TopBorder>(),
                    CreateBorder<LeftBorder>(),
                    CreateBorder<BottomBorder>(),
                    CreateBorder<RightBorder>(),
                    CreateBorder<InsideHorizontalBorder>(),
                    CreateBorder<InsideVerticalBorder>()
                )
            )
        );
        table.Append(
            new TableGrid(
                new GridColumn { Width = TypeColumnWidth },
                new GridColumn { Width = IntervalColumnWidth },
                new GridColumn { Width = MinutesColumnWidth },
                new GridColumn { Width = FactsColumnWidth }
            )
        );
        table.Append(
            new TableRow(
                new TableRowProperties(new TableHeader()),
                CreateCell("Type", TypeColumnWidth, header: true),
                CreateCell("Actual interval", IntervalColumnWidth, header: true),
                CreateCell("Credit minutes", MinutesColumnWidth, header: true),
                CreateCell("Observed facts", FactsColumnWidth, header: true)
            )
        );
        foreach (var row in rows)
        {
            table.Append(
                new TableRow(
                    new TableRowProperties(new CantSplit()),
                    CreateCell(row.Kind, TypeColumnWidth),
                    CreateCell(DescribeInterval(row), IntervalColumnWidth),
                    CreateCell(row.CreditedMinutes.ToString(CultureInfo.InvariantCulture), MinutesColumnWidth),
                    CreateCell(DescribeFacts(row), FactsColumnWidth)
                )
            );
        }

        return table;
    }

    private static TBorder CreateBorder<TBorder>()
        where TBorder : BorderType, new()
    {
        return new TBorder
        {
            Val = BorderValues.Single,
            Color = BorderColor,
            Size = BorderSize,
        };
    }

    private static TableCell CreateCell(string text, string width, bool header = false)
    {
        return new TableCell(
            new TableCellProperties(
                new TableCellWidth { Width = width, Type = TableWidthUnitValues.Dxa },
                new Shading { Val = ShadingPatternValues.Clear, Fill = header ? HeaderFill : CellFill }
            ),
            DocxText.CreateParagraph(text, header)
        );
    }

    /// <summary>An assessment has a moment, a lesson has a start and an end, anything else has neither.</summary>
    private static string DescribeInterval(EvidenceRow row)
    {
        if (row.AssessedAt is not null)
        {
            return $"Assessed {row.AssessedAt.Value.ToString(TimeFormat)}";
        }

        return row.ActualStart is null
            ? "Not applicable"
            : $"{row.ActualStart.Value.ToString(TimeFormat)}\n{row.ActualEnd?.ToString(TimeFormat)}";
    }

    /// <summary>Everything else that is known about a record, in one line; what is unknown is left out.</summary>
    private static string DescribeFacts(EvidenceRow row)
    {
        var origin =
            row.FactVersionId is null && row.SourceSnapshotId is null
                ? ""
                : $"record version {(row.FactVersionId?.ToString("D") ?? "-")}, lesson source {(row.SourceSnapshotId?.ToString("D") ?? "-")}";
        return string.Join(
            "; ",
            new[]
            {
                row.State,
                row.DistanceKm is null ? "" : $"{row.DistanceKm.Value.ToString(CultureInfo.InvariantCulture)} km",
                string.Join(", ", row.Topics),
                row.Outcome ?? "",
                row.Mark?.ToString(CultureInfo.InvariantCulture) ?? "",
                string.Join("; ", row.Confirmations),
                origin,
            }.Where(x => x.Length > 0)
        );
    }
}
