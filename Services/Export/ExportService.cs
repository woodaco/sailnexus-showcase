using iTextSharp.text;
using iTextSharp.text.pdf;
using OfficeOpenXml;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using System.Text;

namespace SailNexus.Services.Export;

public class ExportService : IExportService
{
    private const int ExcelHeaderRow = 1;
    private const int ExcelFirstDataRow = 2;
    private const string TimestampFormat = "yyyy-MM-dd HH:mm:ss";
    private const string DateFormat = "yyyy-MM-dd";

    private const int PdfTitleFontSize = 16;
    private const int PdfHeaderFontSize = 10;
    private const int PdfDataFontSize = 8;
    private const int PdfColumnCount = 8;
    private const int PdfMaxRows = 100;
    private const float PdfTableWidthPercent = 100f;

    public async Task<byte[]> ExportBoatsAsync(List<BoatListing> boats, ExportFormat format)
    {
        return format switch
        {
            ExportFormat.Excel => await GenerateExcelExportAsync(boats),
            ExportFormat.Csv => await GenerateCsvExportAsync(boats),
            ExportFormat.Pdf => await GeneratePdfExportAsync(boats),
            ExportFormat.Json => throw new ArgumentException("JSON export should be handled at the controller level"),
            _ => throw new ArgumentException($"Unsupported export format: {format}")
        };
    }
    public Task<byte[]> GenerateExcelExportAsync(List<BoatListing> boats)
    {
        using var package = new ExcelPackage();
        var worksheet = package.Workbook.Worksheets.Add("Sailboat Listings");

        var headers = new[]
        {
            "ID", "Title", "Make", "Model", "Year", "Price", "Length Overall", "Beam", "Draft",
            "Displacement", "Hull Material", "Rig Type", "Condition", "Engine HP", "Fuel Capacity",
            "Water Capacity", "Berths", "Heads", "City", "State", "Country", "Source", "Source URL",
            "Blue Water Rating", "Last Updated"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            worksheet.Cells[ExcelHeaderRow, i + 1].Value = headers[i];
            worksheet.Cells[ExcelHeaderRow, i + 1].Style.Font.Bold = true;
        }

        for (int row = 0; row < boats.Count; row++)
        {
            var boat = boats[row];
            var excelRow = row + ExcelFirstDataRow;

            worksheet.Cells[excelRow, 1].Value = boat.Id;
            worksheet.Cells[excelRow, 2].Value = boat.Title;
            worksheet.Cells[excelRow, 3].Value = boat.Make;
            worksheet.Cells[excelRow, 4].Value = boat.Model;
            worksheet.Cells[excelRow, 5].Value = boat.Year;
            worksheet.Cells[excelRow, 6].Value = boat.Price;
            worksheet.Cells[excelRow, 7].Value = boat.LengthOverall;
            worksheet.Cells[excelRow, 8].Value = boat.Beam;
            worksheet.Cells[excelRow, 9].Value = boat.Draft;
            worksheet.Cells[excelRow, 10].Value = boat.Displacement;
            worksheet.Cells[excelRow, 11].Value = boat.HullMaterial;
            worksheet.Cells[excelRow, 12].Value = boat.RigType;
            worksheet.Cells[excelRow, 13].Value = boat.Condition;
            worksheet.Cells[excelRow, 14].Value = boat.EngineHorsepower;
            worksheet.Cells[excelRow, 15].Value = boat.FuelCapacity;
            worksheet.Cells[excelRow, 16].Value = boat.WaterCapacity;
            worksheet.Cells[excelRow, 17].Value = boat.Berths;
            worksheet.Cells[excelRow, 18].Value = boat.Heads;
            worksheet.Cells[excelRow, 19].Value = boat.City;
            worksheet.Cells[excelRow, 20].Value = boat.State;
            worksheet.Cells[excelRow, 21].Value = boat.Country;
            worksheet.Cells[excelRow, 22].Value = boat.Source;
            worksheet.Cells[excelRow, 23].Value = boat.SourceUrl;
            worksheet.Cells[excelRow, 24].Value = boat.BlueWaterRating;
            worksheet.Cells[excelRow, 25].Value = boat.LastUpdatedDate.ToString(TimestampFormat);
        }

        worksheet.Cells.AutoFitColumns();

        return Task.FromResult(package.GetAsByteArray());
    }

    public Task<byte[]> GenerateCsvExportAsync(List<BoatListing> boats)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Title,Make,Model,Year,Price,Length,City,State,Country,Source,URL");

        foreach (var boat in boats)
        {
            csv.AppendLine($"\"{boat.Title}\",\"{boat.Make}\",\"{boat.Model}\",{boat.Year},{boat.Price},{boat.LengthOverall},\"{boat.City}\",\"{boat.State}\",\"{boat.Country}\",\"{boat.Source}\",\"{boat.SourceUrl}\"");
        }

        return Task.FromResult(Encoding.UTF8.GetBytes(csv.ToString()));
    }

    public Task<byte[]> GeneratePdfExportAsync(List<BoatListing> boats)
    {
        using var memoryStream = new MemoryStream();
        var document = new Document(PageSize.A4.Rotate());
        PdfWriter.GetInstance(document, memoryStream);

        document.Open();

        var titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, PdfTitleFontSize);
        var title = new Paragraph($"Sailboat Listings Export - {DateTime.UtcNow.ToString(DateFormat)}", titleFont);
        title.Alignment = Element.ALIGN_CENTER;
        document.Add(title);
        document.Add(new Paragraph(" "));

        var table = new PdfPTable(PdfColumnCount);
        table.WidthPercentage = PdfTableWidthPercent;
        table.SetWidths(new float[] { 3f, 2f, 2f, 1f, 2f, 1.5f, 2f, 2f });

        var headerFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, PdfHeaderFontSize);
        var headers = new[] { "Title", "Make", "Model", "Year", "Price", "Length", "Location", "Source" };

        foreach (var header in headers)
        {
            var cell = new PdfPCell(new Phrase(header, headerFont));
            cell.BackgroundColor = BaseColor.LightGray;
            cell.HorizontalAlignment = Element.ALIGN_CENTER;
            table.AddCell(cell);
        }

        var dataFont = FontFactory.GetFont(FontFactory.HELVETICA, PdfDataFontSize);
        foreach (var boat in boats.Take(PdfMaxRows))
        {
            table.AddCell(new Phrase(boat.Title ?? "", dataFont));
            table.AddCell(new Phrase(boat.Make ?? "", dataFont));
            table.AddCell(new Phrase(boat.Model ?? "", dataFont));
            table.AddCell(new Phrase(boat.Year.ToString(), dataFont));
            table.AddCell(new Phrase($"${boat.Price:N0}", dataFont));
            table.AddCell(new Phrase($"{boat.LengthOverall:F1}'", dataFont));
            table.AddCell(new Phrase($"{boat.City}, {boat.State}", dataFont));
            table.AddCell(new Phrase(boat.Source ?? "", dataFont));
        }

        document.Add(table);

        document.Close();
        return Task.FromResult(memoryStream.ToArray());
    }

    public Task<byte[]> GenerateAuditCsvExportAsync(List<Models.Analytics.AdminAudit> auditLogs)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Timestamp,Action,EntityType,EntityId,UserId,UserEmail,IpAddress,NewValues");

        foreach (var log in auditLogs)
        {
            csv.AppendLine($"{log.Timestamp.ToString(TimestampFormat)},{log.Action},{log.EntityType},{log.EntityId},{log.UserId},{log.UserEmail},{log.IpAddress},\"{(log.NewValues ?? "").Replace("\"", "\"\"")}\"");
        }

        return Task.FromResult(Encoding.UTF8.GetBytes(csv.ToString()));
    }
}
