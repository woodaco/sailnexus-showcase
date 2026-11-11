using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class AuthenticationConfigurationMap : IEntityTypeConfiguration<AuthenticationConfiguration>
{
    public void Configure(EntityTypeBuilder<AuthenticationConfiguration> builder)
    {
        builder.ToTable("AuthenticationConfigurations");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        // JWT Token Settings
        builder.Property(e => e.AccessTokenExpirationMinutes).HasDefaultValue(30);
        builder.Property(e => e.RefreshTokenExpirationDays).HasDefaultValue(7);
        builder.Property(e => e.RememberMeTokenExpirationDays).HasDefaultValue(30);
        builder.Property(e => e.TokenClockSkewMinutes).HasDefaultValue(5);
        builder.Property(e => e.TokenTimeWindowHours).HasDefaultValue(1);
        builder.Property(e => e.ExtendedTokenWindowHours).HasDefaultValue(24);

        // MFA Settings
        builder.Property(e => e.TotpStepSeconds).HasDefaultValue(30);
        builder.Property(e => e.TotpDigits).HasDefaultValue(6);
        builder.Property(e => e.RecoveryCodeCount).HasDefaultValue(10);
        builder.Property(e => e.MaxMfaFailedAttempts).HasDefaultValue(5);
        builder.Property(e => e.MfaLockoutMinutes).HasDefaultValue(15);
        builder.Property(e => e.MfaCodeValidityMinutes).HasDefaultValue(5);
        builder.Property(e => e.MaxMfaVerificationAttempts).HasDefaultValue(3);

        // Account Lockout
        builder.Property(e => e.DefaultLockoutMinutes).HasDefaultValue(30);
        builder.Property(e => e.MaxFailedAccessAttempts).HasDefaultValue(5);
        builder.Property(e => e.LoginHistoryRetentionHours).HasDefaultValue(720);

        // Security Monitoring
        builder.Property(e => e.SuspiciousActivityWindowMinutes).HasDefaultValue(1);
        builder.Property(e => e.FailedAttemptWindowMinutes).HasDefaultValue(15);
        builder.Property(e => e.IpRateLimitWindowMinutes).HasDefaultValue(5);
        builder.Property(e => e.SecurityDashboardLookbackHours).HasDefaultValue(1);
        builder.Property(e => e.SecurityEventAggregationHours).HasDefaultValue(1);
        builder.Property(e => e.MaxReasonableTravelSpeedKmh).HasDefaultValue(1200.0);

        // Rate Limiting
        builder.Property(e => e.MaxRateLimitViolations).HasDefaultValue(5);
        builder.Property(e => e.DefaultRequestsPerMinute).HasDefaultValue(1000);

        // Audit Fields
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}
