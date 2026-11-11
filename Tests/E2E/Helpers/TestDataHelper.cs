using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Steps.Auth;

namespace SailNexus.Tests.E2E.Helpers;

/// <summary>
/// Helper class for managing test data during E2E tests. All operations
/// route through the backend's <c>/api/admin/test-fixtures/*</c> HTTP
/// surface — there is no direct EF or Identity access from the test
/// process. The fixture is external-stack-only.
/// </summary>
public class TestDataHelper
{
    private readonly TestFixturesClient _client;
    private readonly List<string> _createdUserIds = new();

    public TestDataHelper(E2ETestServerFixture serverFixture)
    {
        _client = new TestFixturesClient(serverFixture);
    }

    #region User Management

    /// <summary>
    /// Creates a test user with MFA enabled. Idempotent on email — reuses
    /// the existing identity if present and overwrites the MFA setup.
    /// </summary>
    public async Task<TestUser> CreateUserWithMfaEnabledAsync(string email, string password)
    {
        var resp = await _client.CreateMfaUserAsync(email, password);
        if (!_createdUserIds.Contains(resp.Id))
            _createdUserIds.Add(resp.Id);
        return new TestUser
        {
            Id = resp.Id,
            Email = resp.Email,
            Password = password,
            TotpSecret = resp.TotpSecret,
            RecoveryCodes = resp.RecoveryCodes.ToList(),
        };
    }

    public async Task<TestUser> CreateTestUserAsync(string email, string password)
    {
        var (id, _) = await _client.CreateBasicUserAsync(email, password);
        if (!_createdUserIds.Contains(id))
            _createdUserIds.Add(id);
        return new TestUser
        {
            Id = id,
            Email = email,
            Password = password,
        };
    }

    public Task<bool> UserExistsAsync(string email) => _client.UserExistsAsync(email);

    #endregion

    #region MFA Management

    public Task SetRemainingRecoveryCodesAsync(string userId, int count)
        => _client.SetRemainingRecoveryCodesAsync(userId, count);

    public Task MarkRecoveryCodeAsUsedAsync(string userId, string recoveryCode)
        => _client.MarkRecoveryCodeUsedAsync(userId, recoveryCode);

    public Task<string> GetValidRecoveryCodeAsync(string userId)
        => _client.IssueFreshRecoveryCodeAsync(userId);

    public Task<bool> IsRecoveryCodeValidAsync(string userId, string recoveryCode)
        => _client.CheckRecoveryCodeAsync(userId, recoveryCode);

    public Task<int> GetRemainingRecoveryCodesCountAsync(string userId)
        => _client.GetRecoveryCodeCountAsync(userId);

    /// <summary>
    /// Seeds <paramref name="count"/> trusted-device rows for the user
    /// directly via the test-fixtures endpoint. The rows are produced
    /// by the same code path the runtime uses (random tokens →
    /// SHA-256), so the resulting set behaves exactly like devices
    /// the user "remembered" through the UI.
    /// </summary>
    public Task CreateTrustedDevicesAsync(string userId, int count)
        => _client.CreateTrustedDevicesAsync(userId, count);

    public Task<string> EnableMfaForUserAsync(string userId)
        => _client.EnableMfaForUserAsync(userId);

    public Task DisableMfaForUserAsync(string userId)
        => _client.DisableMfaForUserAsync(userId);

    #endregion

    #region Cleanup

    public async Task CleanupAsync()
    {
        if (_createdUserIds.Count == 0) return;
        try
        {
            await _client.CleanupIdentityUsersAsync(_createdUserIds);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Cleanup failed: {ex.Message}");
        }
        _createdUserIds.Clear();
    }

    #endregion
}
