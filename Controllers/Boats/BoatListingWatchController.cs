using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Boats;

namespace SailNexus.Controllers.Boats;

/// <summary>
/// Watchlist / rescrape control surface for an individual listing, plus the
/// PDF download (file binary, not envelope) that depends on the same
/// listing-with-price-history fetch path.
/// </summary>
[ApiController]
[Route("api/listings")]
public class BoatListingWatchController : ApiControllerBase
{
    // T-0688 Wave G: narrowed from IBoatListingsManager god-interface.
    private readonly IBoatListingDetailsManager _boatListingDetails;
    private readonly IBoatListingDealAnalysisManager _boatListingDealAnalysis;
    private readonly IWatchedBoatRescrapeManager _rescrapeManager;
    private readonly ILogger<BoatListingWatchController> _logger;

    public BoatListingWatchController(
        IBoatListingDetailsManager boatListingDetails,
        IBoatListingDealAnalysisManager boatListingDealAnalysis,
        IWatchedBoatRescrapeManager rescrapeManager,
        ILogger<BoatListingWatchController> logger)
    {
        _boatListingDetails = boatListingDetails;
        _boatListingDealAnalysis = boatListingDealAnalysis;
        _rescrapeManager = rescrapeManager;
        _logger = logger;
    }

    [HttpGet("{id:int}/watch-status")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<WatchScrapeStatusDto>>> GetWatchStatus(int id, CancellationToken ct = default)
    {
        var status = await _rescrapeManager.GetWatchStatusAsync(id);
        if (status == null)
            return NotFound(ApiResponse<WatchScrapeStatusDto>.NotFound($"Watch status not found for listing {id}."));
        return Ok(ApiResponse<WatchScrapeStatusDto>.Ok(status, "Watch status retrieved successfully"));
    }

    [HttpPost("{id:int}/force-rescrape")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<RescrapeResult>>> ForceRescrape(int id, CancellationToken ct = default)
    {
        var success = await _rescrapeManager.ForceRescrapeAsync(id);
        if (!success)
            return BadRequest(ApiResponse<RescrapeResult>.Fail("Force rescrape failed or rate-limited. Try again later.", "RESCRAPE_RATE_LIMITED"));
        return Ok(ApiResponse<RescrapeResult>.Ok(new RescrapeResult("Rescrape queued successfully."), "Rescrape queued successfully."));
    }

    [HttpGet("{id:int}/pdf")]
    [Authorize]
    public async Task<IActionResult> DownloadPdf(int id, CancellationToken ct = default)
    {
        try
        {
            var boat = await _boatListingDetails.GetBoatWithPriceHistoryAsync(id, ct: ct);

            if (boat == null)
            {
                return NotFound($"Boat listing {id} not found");
            }

            DealAnalysisResult? dealAnalysis = null;
            try
            {
                dealAnalysis = await _boatListingDealAnalysis.GetDealAnalysisAsync(id, ct);
            }
            catch (Exception ex) { _logger.LogDebug(ex, "Deal analysis not available for boat listing {BoatId}", id); }

            QuestPDF.Settings.License = LicenseType.Community;

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1.5f, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(10));

                    page.Header()
                        .BorderBottom(2)
                        .BorderColor(Colors.Blue.Darken2)
                        .PaddingBottom(10)
                        .Row(row =>
                        {
                            row.RelativeItem().Column(col =>
                            {
                                col.Item().Text($"{boat.Year} {boat.Make} {boat.Model}")
                                    .Bold().FontSize(22).FontColor(Colors.Blue.Darken3);
                                col.Item().Text($"Asking Price: ${boat.Price:N0}")
                                    .FontSize(16).FontColor(Colors.Green.Darken2);
                            });

                            if (dealAnalysis != null && dealAnalysis.DealScore > 0)
                            {
                                row.ConstantItem(80).AlignRight().AlignMiddle()
                                    .Border(2)
                                    .BorderColor(dealAnalysis.DealScore >= 7 ? Colors.Green.Darken1 : Colors.Orange.Medium)
                                    .Padding(10)
                                    .Column(col =>
                                    {
                                        col.Item().AlignCenter().Text("Deal Score").FontSize(8);
                                        col.Item().AlignCenter().Text($"{dealAnalysis.DealScore:F1}/10")
                                            .Bold().FontSize(16);
                                    });
                            }
                        });

                    page.Content()
                        .PaddingVertical(15)
                        .Column(col =>
                        {
                            col.Spacing(12);

                            col.Item().Text("Key Specifications").SemiBold().FontSize(14).FontColor(Colors.Blue.Darken2);
                            col.Item().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingBottom(8).Row(row =>
                            {
                                row.RelativeItem().Column(specs =>
                                {
                                    specs.Item().Text($"Year: {boat.Year}");
                                    specs.Item().Text($"Make: {boat.Make ?? "N/A"}");
                                    specs.Item().Text($"Model: {boat.Model ?? "N/A"}");
                                    specs.Item().Text($"LOA: {boat.LengthOverall?.ToString("F1") ?? "N/A"} ft");
                                });
                                row.RelativeItem().Column(specs =>
                                {
                                    specs.Item().Text($"Beam: {boat.Beam?.ToString("F1") ?? "N/A"} ft");
                                    specs.Item().Text($"Draft: {boat.Draft?.ToString("F1") ?? "N/A"} ft");
                                    specs.Item().Text($"Hull: {boat.HullMaterial ?? "N/A"}");
                                    specs.Item().Text($"Engine: {boat.EngineType ?? "N/A"}");
                                });
                                row.RelativeItem().Column(specs =>
                                {
                                    specs.Item().Text($"Make: {boat.EngineMake ?? "N/A"}");
                                    specs.Item().Text($"Hours: {boat.EngineHours?.ToString("N0") ?? "N/A"}");
                                    specs.Item().Text($"HP: {boat.EngineHorsepower?.ToString("N0") ?? "N/A"}");
                                    specs.Item().Text($"Displacement: {boat.Displacement?.ToString("N0") ?? "N/A"} lbs");
                                });
                            });

                            col.Item().Text("Location").SemiBold().FontSize(14).FontColor(Colors.Blue.Darken2);
                            col.Item().Text($"{boat.City ?? ""}, {boat.State ?? ""}, {boat.Country ?? ""}".Trim(' ', ','));

                            if (dealAnalysis != null)
                            {
                                col.Item().Text("Deal Analysis").SemiBold().FontSize(14).FontColor(Colors.Blue.Darken2);
                                col.Item().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingBottom(8).Column(analysis =>
                                {
                                    analysis.Item().Text($"Price per Foot: ${dealAnalysis.PricePerFoot:N0}");
                                    analysis.Item().Text($"Price vs Market: {(dealAnalysis.PriceVsMarket >= 0 ? "+" : "")}{dealAnalysis.PriceVsMarket:F1}%");

                                    if (!string.IsNullOrWhiteSpace(dealAnalysis.Analysis))
                                    {
                                        analysis.Item().PaddingTop(8).Text(dealAnalysis.Analysis)
                                            .FontSize(9).FontColor(Colors.Grey.Darken1);
                                    }
                                });
                            }

                            if (boat.PriceHistories?.Any() == true)
                            {
                                col.Item().Text("Price History").SemiBold().FontSize(14).FontColor(Colors.Blue.Darken2);
                                col.Item().Table(table =>
                                {
                                    table.ColumnsDefinition(columns =>
                                    {
                                        columns.RelativeColumn(2);
                                        columns.RelativeColumn();
                                        columns.RelativeColumn();
                                    });

                                    table.Header(header =>
                                    {
                                        header.Cell().Text("Date").SemiBold();
                                        header.Cell().Text("Price").SemiBold();
                                        header.Cell().Text("Change").SemiBold();
                                    });

                                    decimal? lastPrice = null;
                                    foreach (var history in boat.PriceHistories.OrderByDescending(p => p.RecordedDate))
                                    {
                                        table.Cell().Text(history.RecordedDate.ToString("MMM dd, yyyy"));
                                        table.Cell().Text($"${history.Price:N0}");

                                        if (lastPrice.HasValue)
                                        {
                                            var change = history.Price - lastPrice.Value;
                                            var changeText = change > 0 ? $"+${change:N0}" : $"-${Math.Abs(change):N0}";
                                            table.Cell().Text(changeText)
                                                .FontColor(change > 0 ? Colors.Red.Darken1 : Colors.Green.Darken1);
                                        }
                                        else
                                        {
                                            table.Cell().Text("-");
                                        }
                                        lastPrice = history.Price;
                                    }
                                });
                            }

                            if (!string.IsNullOrWhiteSpace(boat.BrokerName) || !string.IsNullOrWhiteSpace(boat.BrokerPhone))
                            {
                                col.Item().Text("Broker Information").SemiBold().FontSize(14).FontColor(Colors.Blue.Darken2);
                                col.Item().Column(broker =>
                                {
                                    if (!string.IsNullOrWhiteSpace(boat.BrokerName))
                                        broker.Item().Text($"Name: {boat.BrokerName}");
                                    if (!string.IsNullOrWhiteSpace(boat.BrokerPhone))
                                        broker.Item().Text($"Phone: {boat.BrokerPhone}");
                                    if (!string.IsNullOrWhiteSpace(boat.BrokerEmail))
                                        broker.Item().Text($"Email: {boat.BrokerEmail}");
                                });
                            }

                            if (!string.IsNullOrWhiteSpace(boat.SourceUrl))
                            {
                                col.Item().PaddingTop(10).Text($"Original Listing: {boat.SourceUrl}")
                                    .FontSize(8).FontColor(Colors.Grey.Darken1);
                            }
                        });

                    page.Footer()
                        .BorderTop(1)
                        .BorderColor(Colors.Grey.Lighten2)
                        .PaddingTop(5)
                        .Row(row =>
                        {
                            row.RelativeItem().Text($"Generated by SailNexus on {DateTime.UtcNow:MMMM dd, yyyy}")
                                .FontSize(8).FontColor(Colors.Grey.Medium);
                            row.ConstantItem(60).AlignRight().Text(text =>
                            {
                                text.DefaultTextStyle(x => x.FontSize(8));
                                text.Span("Page ");
                                text.CurrentPageNumber();
                            });
                        });
                });
            });

            using var stream = new MemoryStream();
            document.GeneratePdf(stream);

            var fileName = $"{boat.Year}-{boat.Make}-{boat.Model}-Report.pdf".Replace(" ", "-");
            _logger.LogInformation("Generated PDF report for boat {BoatId}", id);

            return File(stream.ToArray(), "application/pdf", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating PDF for boat {BoatId}", id);
            return StatusCode(500, new { error = "Unable to generate PDF report" });
        }
    }

    /// <summary>
    /// Result envelope for POST <c>/api/listings/{id}/force-rescrape</c> —
    /// replaces the legacy anonymous <c>{ message }</c> body so the response
    /// can ride the canonical <see cref="ApiResponse{T}"/> envelope (T-0677).
    /// </summary>
    public sealed record RescrapeResult(string Message);
}
