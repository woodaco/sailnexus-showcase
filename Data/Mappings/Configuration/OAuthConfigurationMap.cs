using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class OAuthConfigurationMap : IEntityTypeConfiguration<OAuthConfiguration>
{
    public void Configure(EntityTypeBuilder<OAuthConfiguration> builder)
    {
        builder.ToTable("OAuthConfigurations");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.GoogleClientId).HasMaxLength(256);
        builder.Property(e => e.GoogleClientSecretEncrypted).HasMaxLength(2048);
        builder.Property(e => e.GoogleEnabled).HasDefaultValue(false);

        builder.Property(e => e.AppleClientId).HasMaxLength(256);
        builder.Property(e => e.AppleTeamId).HasMaxLength(32);
        builder.Property(e => e.AppleKeyId).HasMaxLength(32);
        builder.Property(e => e.ApplePrivateKeyEncrypted).HasMaxLength(8192);
        builder.Property(e => e.AppleEnabled).HasDefaultValue(false);

        builder.Property(e => e.CallbackBaseUrl).HasMaxLength(512).HasDefaultValue(string.Empty);
        builder.Property(e => e.FrontendCallbackPath).HasMaxLength(256).HasDefaultValue("/auth/oauth/callback");

        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}
