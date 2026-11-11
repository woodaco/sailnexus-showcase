using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Market report export impl (PDF / Excel / CSV). Split out of the old god
/// <c>MarketAnalysisManager.Report</c> partial (T-0688 Wave F slice).
/// </summary>
public sealed class MarketReportManager : IMarketReportManager
{
    // Internal DTO for market statistics used in report generation. Was a
    // file-scoped record on the old base partial; moved in here with the
    // single consumer.
    private sealed record MarketStatisticRow(string Category, int Count, decimal AvgPrice, decimal MinPrice, decimal MaxPrice, decimal AvgLength);

    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketReportManager> _logger;

    public MarketReportManager(
        SailboatNexusContext context,
        ILogger<MarketReportManager> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<byte[]> GenerateMarketReportAsync(MarketReportExportRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Generating market report in {Format} format", request.Format);

        // Get market statistics for the report
        var activeListings = await _context.BoatListings
            .AsNoTracking()
            .Where(b => b.IsActive && !b.IsDeleted)
            .ToListAsync(cancellationToken);

        var statistics = activeListings
            .Where(b => !string.IsNullOrEmpty(b.BoatType))
            .GroupBy(b => b.BoatType!)
            .Select(g => new MarketStatisticRow(
                g.Key,
                g.Count(),
                g.Average(b => b.Price),
                g.Min(b => b.Price),
                g.Max(b => b.Price),
                g.Any(b => b.LengthOverall.HasValue)
                    ? g.Where(b => b.LengthOverall.HasValue).Average(b => b.LengthOverall!.Value)
                    : 0m
            ))
            .OrderByDescending(s => s.Count)
            .ToList();

        switch (request.Format)
        {
            case ExportFormat.Pdf:
                return GeneratePdfReport(statistics, request);

            case ExportFormat.Excel:
                return GenerateExcelReport(statistics, request);

            case ExportFormat.Csv:
                return GenerateCsvReport(statistics, activeListings);

            default:
                throw new ArgumentException($"Unsupported format: {request.Format}. Supported: Pdf, Excel, Csv");
        }
    }

    private byte[] GeneratePdfReport(List<MarketStatisticRow> statistics, MarketReportExportRequest request)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(2, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(11));

                page.Header()
                    .Text("Sailboat Market Analysis Report")
                    .SemiBold().FontSize(20).FontColor(Colors.Blue.Darken3);

                page.Content()
                    .PaddingVertical(1, Unit.Centimetre)
                    .Column(col =>
                    {
                        col.Spacing(10);

                        col.Item().Text($"Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC")
                            .FontSize(10).FontColor(Colors.Grey.Darken1);

                        col.Item().Text("Market Statistics by Boat Type")
                            .SemiBold().FontSize(14);

                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(2);
                                columns.RelativeColumn();
                                columns.RelativeColumn();
                                columns.RelativeColumn();
                                columns.RelativeColumn();
                                columns.RelativeColumn();
                            });

                            table.Header(header =>
                            {
                                header.Cell().Element(CellStyle).Text("Category").SemiBold();
                                header.Cell().Element(CellStyle).Text("Count").SemiBold();
                                header.Cell().Element(CellStyle).Text("Avg Price").SemiBold();
                                header.Cell().Element(CellStyle).Text("Min Price").SemiBold();
                                header.Cell().Element(CellStyle).Text("Max Price").SemiBold();
                                header.Cell().Element(CellStyle).Text("Avg Length").SemiBold();

                                static IContainer CellStyle(IContainer c) =>
                                    c.DefaultTextStyle(x => x.FontSize(10))
                                        .PaddingVertical(5)
                                        .BorderBottom(1)
                                        .BorderColor(Colors.Black);
                            });

                            foreach (var stat in statistics)
                            {
                                table.Cell().Element(DataCellStyle).Text(stat.Category);
                                table.Cell().Element(DataCellStyle).Text(stat.Count.ToString());
                                table.Cell().Element(DataCellStyle).Text($"${stat.AvgPrice:N0}");
                                table.Cell().Element(DataCellStyle).Text($"${stat.MinPrice:N0}");
                                table.Cell().Element(DataCellStyle).Text($"${stat.MaxPrice:N0}");
                                table.Cell().Element(DataCellStyle).Text($"{stat.AvgLength:F1} ft");

                                static IContainer DataCellStyle(IContainer c) =>
                                    c.DefaultTextStyle(x => x.FontSize(9))
                                        .PaddingVertical(3)
                                        .BorderBottom(0.5f)
                                        .BorderColor(Colors.Grey.Lighten2);
                            }
                        });
                    });

                page.Footer()
                    .AlignCenter()
                    .Text(x =>
                    {
                        x.Span("SailNexus - ");
                        x.CurrentPageNumber();
                        x.Span(" / ");
                        x.TotalPages();
                    });
            });
        });

        using var stream = new MemoryStream();
        document.GeneratePdf(stream);
        _logger.LogInformation("Generated PDF market report");
        return stream.ToArray();
    }

    private byte[] GenerateExcelReport(List<MarketStatisticRow> statistics, MarketReportExportRequest request)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Market Analysis");

        // Title
        worksheet.Cell(1, 1).Value = "Sailboat Market Analysis Report";
        worksheet.Cell(1, 1).Style.Font.Bold = true;
        worksheet.Cell(1, 1).Style.Font.FontSize = 16;
        worksheet.Range(1, 1, 1, 6).Merge();

        // Generated date
        worksheet.Cell(2, 1).Value = $"Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC";
        worksheet.Cell(2, 1).Style.Font.Italic = true;
        worksheet.Range(2, 1, 2, 6).Merge();

        // Headers
        var headers = new[] { "Category", "Count", "Avg Price", "Min Price", "Max Price", "Avg Length" };
        for (int i = 0; i < headers.Length; i++)
        {
            worksheet.Cell(4, i + 1).Value = headers[i];
            worksheet.Cell(4, i + 1).Style.Font.Bold = true;
            worksheet.Cell(4, i + 1).Style.Fill.BackgroundColor = XLColor.LightBlue;
            worksheet.Cell(4, i + 1).Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        }

        // Data rows
        int row = 5;
        foreach (var stat in statistics)
        {
            worksheet.Cell(row, 1).Value = stat.Category;
            worksheet.Cell(row, 2).Value = stat.Count;
            worksheet.Cell(row, 3).Value = stat.AvgPrice;
            worksheet.Cell(row, 3).Style.NumberFormat.Format = "$#,##0";
            worksheet.Cell(row, 4).Value = stat.MinPrice;
            worksheet.Cell(row, 4).Style.NumberFormat.Format = "$#,##0";
            worksheet.Cell(row, 5).Value = stat.MaxPrice;
            worksheet.Cell(row, 5).Style.NumberFormat.Format = "$#,##0";
            worksheet.Cell(row, 6).Value = stat.AvgLength;
            worksheet.Cell(row, 6).Style.NumberFormat.Format = "0.0 \"ft\"";
            row++;
        }

        // Auto-fit columns
        worksheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        _logger.LogInformation("Generated Excel market report");
        return stream.ToArray();
    }

    private byte[] GenerateCsvReport(List<MarketStatisticRow> statistics, List<BoatListing> activeListings)
    {
        if (!activeListings.Any())
        {
            var emptyReport = "Category,Count,AvgPrice,MinPrice,MaxPrice,AvgLength\nNo Data,0,0,0,0,0\n";
            return System.Text.Encoding.UTF8.GetBytes(emptyReport);
        }

        var csv = new System.Text.StringBuilder();
        csv.AppendLine("Category,Count,AvgPrice,MinPrice,MaxPrice,AvgLength");

        foreach (var stat in statistics)
        {
            csv.AppendLine($"{stat.Category},{stat.Count},{stat.AvgPrice:F2},{stat.MinPrice:F2},{stat.MaxPrice:F2},{stat.AvgLength:F2}");
        }

        // Add summary row
        csv.AppendLine($"TOTAL,{activeListings.Count},{activeListings.Average(b => b.Price):F2},{activeListings.Min(b => b.Price):F2},{activeListings.Max(b => b.Price):F2},-");

        _logger.LogInformation("Generated CSV market report with {RowCount} categories", statistics.Count);

        return System.Text.Encoding.UTF8.GetBytes(csv.ToString());
    }
}
