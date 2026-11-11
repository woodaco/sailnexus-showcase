using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class PushNotificationConfigurationMap : IEntityTypeConfiguration<PushNotificationConfiguration>
{
    public void Configure(EntityTypeBuilder<PushNotificationConfiguration> builder)
    {
        builder.ToTable("PushNotificationConfigurations");

        builder.HasKey(x => x.Id);

        // Keys are large base64url strings; raw VAPID keypairs are ~88 / ~44
        // chars but we pad for safety and future key-rotation metadata.
        builder.Property(x => x.VapidPublicKey).HasMaxLength(500);
        builder.Property(x => x.VapidPrivateKey).HasMaxLength(500);

        builder.Property(x => x.VapidSubject)
            .IsRequired()
            .HasMaxLength(200)
            .HasDefaultValue("mailto:admin@sailnexus.local");

        builder.Property(x => x.Enabled).HasDefaultValue(false);
    }
}
