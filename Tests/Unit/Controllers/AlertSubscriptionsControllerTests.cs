using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.Alerts;
using SailNexus.DTOs.Alerts;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Alerts;
using SailNexus.Services;
using SailNexus.Services.Users;
using System.Text.Json;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

public class AlertSubscriptionsControllerTests : TestBase
{
    private readonly Mock<IAlertSubscriptionManager> _manager = new();
    private readonly Mock<IUserService> _userService = new();
    private readonly Mock<ISubscriptionEnforcementService> _enforcement = new();
    private readonly AlertSubscriptionsController _sut;

    public AlertSubscriptionsControllerTests()
    {
        // GetUserIdAsync calls _userService.GetUserIdAsync(aspNetUserId) — wire
        // it to a fixed numeric id regardless of input.
        _userService
            .Setup(s => s.GetUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(42);

        _sut = new AlertSubscriptionsController(
            _manager.Object,
            _userService.Object,
            _enforcement.Object,
            DbContext,
            CreateMockLogger<AlertSubscriptionsController>().Object);

        _sut.ControllerContext = MockHelpers.CreateControllerContext();
    }

    private static AlertSubscriptionDto MakeDto(int id = 1) => new()
    {
        Id = id,
        Kind = AlertSubscriptionKind.BoatWatch,
        Name = "Test alert",
    };

    // ── List ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task List_returns_Ok_with_manager_result()
    {
        _manager
            .Setup(m => m.ListAsync(42, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AlertSubscriptionDto> { MakeDto(1), MakeDto(2) });

        var result = await _sut.List(kind: null, cancellationToken: CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<AlertSubscriptionDto>>>(ok.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Equal(2, paged.Items.Count);
    }

    [Fact]
    public async Task List_passes_kind_filter_through_to_manager()
    {
        _manager
            .Setup(m => m.ListAsync(42, AlertSubscriptionKind.SavedSearchWatch, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AlertSubscriptionDto>());

        await _sut.List(AlertSubscriptionKind.SavedSearchWatch, cancellationToken: CancellationToken.None);

        _manager.Verify(m => m.ListAsync(42, AlertSubscriptionKind.SavedSearchWatch, It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Get ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_returns_NotFound_when_manager_returns_null()
    {
        _manager
            .Setup(m => m.GetAsync(42, 99, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AlertSubscriptionDto?)null);

        var result = await _sut.Get(99, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task Get_returns_Ok_when_manager_returns_dto()
    {
        _manager
            .Setup(m => m.GetAsync(42, 7, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeDto(7));

        var result = await _sut.Get(7, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var env = Assert.IsType<ApiResponse<AlertSubscriptionDto>>(ok.Value);
        Assert.True(env.Success);
        Assert.Equal(7, env.Data!.Id);
    }

    // ── Create ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_returns_CreatedAtAction_pointing_at_Get()
    {
        var created = MakeDto(11);
        _manager
            .Setup(m => m.CreateAsync(42, It.IsAny<CreateAlertSubscriptionRequest>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(created);

        var result = await _sut.Create(new CreateAlertSubscriptionRequest
        {
            Kind = AlertSubscriptionKind.BoatWatch,
        }, CancellationToken.None);

        var cra = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal("Get", cra.ActionName);
        var craEnv = Assert.IsType<ApiResponse<AlertSubscriptionDto>>(cra.Value);
        Assert.True(craEnv.Success);
        Assert.Equal(11, craEnv.Data!.Id);
        Assert.Equal(11, cra.RouteValues!["id"]);
    }

    [Fact]
    public async Task Create_returns_BadRequest_invalid_criteria_on_JsonException()
    {
        _manager
            .Setup(m => m.CreateAsync(It.IsAny<int>(), It.IsAny<CreateAlertSubscriptionRequest>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new JsonException("unexpected token"));

        var result = await _sut.Create(new CreateAlertSubscriptionRequest(), CancellationToken.None);

        var br = Assert.IsType<BadRequestObjectResult>(result.Result);
        var env = Assert.IsType<ApiResponse<AlertSubscriptionDto>>(br.Value);
        Assert.False(env.Success);
        Assert.Equal("VALIDATION_ERROR", env.Error!.Code);
        Assert.Contains("criteria", env.Error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Create_returns_402_pro_tier_required_on_pro_gate()
    {
        _manager
            .Setup(m => m.CreateAsync(It.IsAny<int>(), It.IsAny<CreateAlertSubscriptionRequest>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("pro_gate"));

        var result = await _sut.Create(new CreateAlertSubscriptionRequest
        {
            Kind = AlertSubscriptionKind.MarketWatch,
        }, CancellationToken.None);

        var status = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status402PaymentRequired, status.StatusCode);
        var env = Assert.IsType<ApiResponse<AlertSubscriptionDto>>(status.Value);
        Assert.False(env.Success);
        Assert.Equal("PRO_TIER_REQUIRED", env.Error!.Code);
        Assert.Contains("MarketWatch", env.Error.Message); // Echoes the requested kind
    }

    [Fact]
    public async Task Create_returns_409_Conflict_on_duplicate()
    {
        _manager
            .Setup(m => m.CreateAsync(It.IsAny<int>(), It.IsAny<CreateAlertSubscriptionRequest>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("duplicate"));

        var result = await _sut.Create(new CreateAlertSubscriptionRequest(), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var env = Assert.IsType<ApiResponse<AlertSubscriptionDto>>(conflict.Value);
        Assert.False(env.Success);
        Assert.Equal("CONFLICT", env.Error!.Code);
    }

    [Fact]
    public async Task Create_returns_BadRequest_on_invalid_kind_message()
    {
        _manager
            .Setup(m => m.CreateAsync(It.IsAny<int>(), It.IsAny<CreateAlertSubscriptionRequest>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("invalid_kind: unsupported"));

        var result = await _sut.Create(new CreateAlertSubscriptionRequest(), CancellationToken.None);

        var br = Assert.IsType<BadRequestObjectResult>(result.Result);
        var env = Assert.IsType<ApiResponse<AlertSubscriptionDto>>(br.Value);
        Assert.False(env.Success);
        Assert.Equal("VALIDATION_ERROR", env.Error!.Code);
        Assert.Contains("invalid_kind", env.Error.Message);
    }

    // ── Update ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Update_returns_NotFound_when_manager_returns_null()
    {
        _manager
            .Setup(m => m.UpdateAsync(42, 7, It.IsAny<UpdateAlertSubscriptionRequest>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AlertSubscriptionDto?)null);

        var result = await _sut.Update(7, new UpdateAlertSubscriptionRequest(), CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task Update_returns_Conflict_on_duplicate()
    {
        _manager
            .Setup(m => m.UpdateAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<UpdateAlertSubscriptionRequest>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("duplicate"));

        var result = await _sut.Update(7, new UpdateAlertSubscriptionRequest(), CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result.Result);
    }

    // ── Delete ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Delete_returns_NoContent_when_manager_reports_success()
    {
        _manager
            .Setup(m => m.DeleteAsync(42, 7, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.Delete(7, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task Delete_returns_NotFound_when_manager_reports_no_match()
    {
        _manager
            .Setup(m => m.DeleteAsync(42, 7, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _sut.Delete(7, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    // ── Pause / Resume ────────────────────────────────────────────────────

    [Fact]
    public async Task Pause_passes_until_through_to_manager()
    {
        var until = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        _manager
            .Setup(m => m.PauseAsync(42, 7, until, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeDto(7));

        await _sut.Pause(7, new PauseAlertSubscriptionRequest { Until = until }, CancellationToken.None);

        _manager.Verify(m => m.PauseAsync(42, 7, until, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Pause_with_null_request_passes_null_until_so_manager_default_kicks_in()
    {
        _manager
            .Setup(m => m.PauseAsync(42, 7, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeDto(7));

        await _sut.Pause(7, request: null, CancellationToken.None);

        _manager.Verify(m => m.PauseAsync(42, 7, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Resume_returns_NotFound_when_manager_returns_null()
    {
        _manager
            .Setup(m => m.ResumeAsync(42, 99, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AlertSubscriptionDto?)null);

        var result = await _sut.Resume(99, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }
}
