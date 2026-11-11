using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Reqnroll;
using SailNexus.Constants;
using SailNexus.Tests.E2E.Helpers;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Wave0;

/// <summary>
/// The one scenario of T-0688-god-class-split-recommendation-manager that
/// spans HTTP and SignalR: IUserPreferencesManager.TrackUserInteractionAsync
/// persists the interaction and the controller then fans it out through
/// ISemanticBroadcaster to the user's <c>User_{id}</c> group on the
/// RecommendationHub. The scenario listens on that hub with the same JWT
/// the interaction is recorded with, so it proves both halves survived
/// the split.
/// </summary>
[Binding]
public sealed class RecommendationSplitSteps : IDisposable
{
    private const int InteractionListingId = 1;

    private readonly ScenarioContext _scenarioContext;
    private readonly E2EApiProbe _probe;
    private HubConnection? _hub;
    private readonly TaskCompletionSource<string> _interactionTracked = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public RecommendationSplitSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _probe = new E2EApiProbe(scenarioContext, featureContext);
    }

    [When(@"^I record an interaction on a boat listing$")]
    public async Task WhenIRecordAnInteractionOnABoatListing()
    {
        var token = await _probe.RequireBearerAsync();

        // Subscribe BEFORE posting: the broadcast goes out synchronously
        // inside the controller action, so a listener attached afterwards
        // would have missed it.
        var hubUrl = _probe.BaseUrl.TrimEnd('/') + SignalRMethods.HubPaths.Recommendation;
        _hub = new HubConnectionBuilder()
            .WithUrl(hubUrl, options => options.AccessTokenProvider = () => Task.FromResult<string?>(token))
            .Build();
        _hub.On<JsonElement>(SignalRMethods.Recommendation.InteractionTracked, payload => _interactionTracked.TrySetResult(payload.ToString()));
        await _hub.StartAsync();
        Assert.Equal(HubConnectionState.Connected, _hub.State);

        var response = await _probe.PostJsonAsync("api/recommendations/interaction", new
        {
            boatId = InteractionListingId,
            interactionType = "view",
        });
        Assert.True(response.StatusCode == 200, $"POST /api/recommendations/interaction: {response.Describe()}");
        _scenarioContext.Set(response, "RecommendationSplit.InteractionResponse");
    }

    [Then(@"^the interaction should persist and a SignalR notification should fire$")]
    public async Task ThenTheInteractionShouldPersistAndASignalRNotificationShouldFire()
    {
        var response = _scenarioContext.Get<ProbeResponse>("RecommendationSplit.InteractionResponse");
        Assert.True(response.EnvelopeOk, $"interaction was not accepted: {response.Describe()}");

        // Persisted + fanned out: the controller broadcasts only after
        // IUserPreferencesManager.TrackUserInteractionAsync returned, so the
        // hub message is evidence of both halves.
        var completed = await Task.WhenAny(_interactionTracked.Task, Task.Delay(TimeSpan.FromSeconds(15)));
        Assert.True(completed == _interactionTracked.Task,
            $"no {SignalRMethods.Recommendation.InteractionTracked} message reached the user's RecommendationHub group within 15 s");
    }

    public void Dispose()
    {
        // Reqnroll disposes IDisposable step classes at scenario end; the
        // hub connection must not outlive the scenario's identity.
        _hub?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _hub = null;
    }
}
