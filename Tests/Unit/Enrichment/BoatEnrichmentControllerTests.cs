#nullable enable
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Controllers.Boats;
using SailNexus.DTOs.Enrichment;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Enrichment;
using SailNexus.Services;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment;

public class BoatEnrichmentControllerTests
{
    private static BoatEnrichmentController Ctrl(
        IBoatEnrichmentManager mgr, int userId = 42)
    {
        var userService = new Mock<IUserService>();
        userService
            .Setup(s => s.GetUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(userId);
        var c = new BoatEnrichmentController(mgr, userService.Object, Mock.Of<ILogger<BoatEnrichmentController>>());
        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) }, "Test");
        c.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) },
        };
        return c;
    }

    private static BoatEnrichmentJobDto SampleDto(int id = 1) => new(
        Id: id, Scope: EnrichmentScope.SingleBoat, BoatId: null, BoatListingId: null,
        Make: "Catalina", Model: "27", Year: 1985, ParentJobId: null,
        Status: EnrichmentStatus.Queued, Priority: EnrichmentPriority.Normal,
        CurrentStage: null, Moderation: null, ModeratedByUserId: null,
        ModerationNotes: null, CreatedUtc: DateTime.UtcNow, StartedUtc: null, CompletedUtc: null,
        AttemptCount: 0, MaxAttempts: 3, FailureReason: null, IsRetryable: true,
        SelectedMatchId: null, CorrelationId: null, MatchCount: 0);

    [Fact]
    public async Task Start_Success_Returns201()
    {
        var mgr = new Mock<IBoatEnrichmentManager>();
        mgr.Setup(m => m.StartAsync(It.IsAny<StartEnrichmentRunRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(SampleDto());
        var result = await Ctrl(mgr.Object).Start(
            new StartEnrichmentRunRequest(EnrichmentScope.SingleBoat, "Catalina", "27", null, null, null),
            CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
    }

    [Fact]
    public async Task Start_InvalidArgument_Returns400()
    {
        var mgr = new Mock<IBoatEnrichmentManager>();
        mgr.Setup(m => m.StartAsync(It.IsAny<StartEnrichmentRunRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("bad input"));

        var result = await Ctrl(mgr.Object).Start(
            new StartEnrichmentRunRequest(EnrichmentScope.SingleBoat, null, null, null, null, null),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task Start_DuplicateActive_Returns409()
    {
        var mgr = new Mock<IBoatEnrichmentManager>();
        mgr.Setup(m => m.StartAsync(It.IsAny<StartEnrichmentRunRequest>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("enrichment job 5 is already active"));

        var result = await Ctrl(mgr.Object).Start(
            new StartEnrichmentRunRequest(EnrichmentScope.SingleBoat, "Catalina", "27", null, null, null),
            CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result.Result);
    }

    [Fact]
    public async Task Get_Missing_Returns404()
    {
        var mgr = new Mock<IBoatEnrichmentManager>();
        mgr.Setup(m => m.GetAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync((BoatEnrichmentJobDto?)null);

        var result = await Ctrl(mgr.Object).Get(99, CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task Get_Present_Returns200()
    {
        var mgr = new Mock<IBoatEnrichmentManager>();
        mgr.Setup(m => m.GetAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(SampleDto());
        var result = await Ctrl(mgr.Object).Get(1, CancellationToken.None);
        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task Approve_MissingJob_Returns404()
    {
        var mgr = new Mock<IBoatEnrichmentManager>();
        mgr.Setup(m => m.ApproveAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("missing"));

        var result = await Ctrl(mgr.Object).Approve(1, new ApproveEnrichmentMatchRequest(5, null), CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task Approve_Conflict_Returns409()
    {
        var mgr = new Mock<IBoatEnrichmentManager>();
        mgr.Setup(m => m.ApproveAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("not awaiting moderation"));

        var result = await Ctrl(mgr.Object).Approve(1, new ApproveEnrichmentMatchRequest(5, null), CancellationToken.None);
        Assert.IsType<ConflictObjectResult>(result.Result);
    }

    [Fact]
    public async Task Retry_Conflict_Returns409()
    {
        var mgr = new Mock<IBoatEnrichmentManager>();
        mgr.Setup(m => m.RetryAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("not retryable"));

        var result = await Ctrl(mgr.Object).Retry(1, CancellationToken.None);
        Assert.IsType<ConflictObjectResult>(result.Result);
    }

}
