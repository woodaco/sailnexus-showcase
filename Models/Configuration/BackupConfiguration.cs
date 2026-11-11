namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for backup services
/// </summary>
public class BackupConfiguration
{
    public bool UseCompression { get; set; } = true;
    public bool UseEncryption { get; set; } = false;
    public string? EncryptionKey { get; set; }
    public int MaxConcurrentBackups { get; set; } = 1;
    public int MaxRetries { get; set; } = 3;
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromMinutes(5);

    public RetentionPolicyConfiguration? RetentionPolicy { get; set; }
    public LocalStorageConfiguration? LocalStorage { get; set; }
    public AzureStorageConfiguration? AzureStorage { get; set; }
    public S3StorageConfiguration? S3Storage { get; set; }
    public BackupNotificationConfiguration? Notifications { get; set; }
}

public class RetentionPolicyConfiguration
{
    public int RetentionDays { get; set; } = 30;
    public int MaxBackups { get; set; } = 100;
    public bool DeleteOldest { get; set; } = true;
    public bool PreserveLandmarkBackups { get; set; } = true;
    public List<string> LandmarkPatterns { get; set; } = new() { "monthly_*", "yearly_*" };
}

public class LocalStorageConfiguration
{
    public bool Enabled { get; set; } = true;
    public string BackupPath { get; set; } = "./backups";
    public int? RetentionDays { get; set; } = 30;
    public long? MaxSizeBytes { get; set; }
    public bool CreateDirectory { get; set; } = true;
    public string? FilePermissions { get; set; }
}

public class AzureStorageConfiguration
{
    public bool Enabled { get; set; } = false;
    public string? ConnectionString { get; set; }
    public string? ContainerName { get; set; } = "backups";
    public string? StorageAccountName { get; set; }
    public string? StorageAccountKey { get; set; }
    public string? BlobPrefix { get; set; } = "sailboat-backups/";
    public AzureTier Tier { get; set; } = AzureTier.Hot;
    public bool UseEncryption { get; set; } = true;
    public int RetentionDays { get; set; } = 90;
}

public class S3StorageConfiguration
{
    public bool Enabled { get; set; } = false;
    public string? AccessKey { get; set; }
    public string? SecretKey { get; set; }
    public string? BucketName { get; set; }
    public string? Region { get; set; } = "us-east-1";
    public string? KeyPrefix { get; set; } = "sailboat-backups/";
    public S3StorageClass StorageClass { get; set; } = S3StorageClass.Standard;
    public bool UseServerSideEncryption { get; set; } = true;
    public string? KmsKeyId { get; set; }
    public int RetentionDays { get; set; } = 90;
}

public class BackupNotificationConfiguration
{
    public bool Enabled { get; set; } = true;
    public bool NotifyOnSuccess { get; set; } = false;
    public bool NotifyOnFailure { get; set; } = true;
    public bool NotifyOnCleanup { get; set; } = false;
    public string? SlackWebhook { get; set; }
    public string? EmailRecipients { get; set; }
    public string? TeamsWebhook { get; set; }
}

public enum AzureTier
{
    Hot,
    Cool,
    Archive
}

public enum S3StorageClass
{
    Standard,
    StandardIA,
    OneZoneIA,
    Glacier,
    GlacierDeepArchive,
    IntelligentTiering
}
