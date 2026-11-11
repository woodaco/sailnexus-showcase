export type ImageStorageType = 'Local' | 'Azure' | 'S3' | 'GCS';

export type ImageOutputFormat = 'WebP' | 'Jpeg' | 'Png' | 'Avif';

export interface ImageProcessingConfiguration {
  id: number;

  // Storage Configuration
  storageType: string;
  localImagePath: string;
  localImageUrl: string;
  processedImagePath: string;
  processedImageUrl: string;
  cdnBaseUrl: string;

  // Azure Blob Storage Configuration
  azureConnectionString?: string;
  azureContainerName?: string;

  // Amazon S3 Configuration
  awsAccessKeyId?: string;
  awsSecretAccessKey?: string;
  awsRegion: string;
  awsBucketName?: string;

  // Google Cloud Storage Configuration
  gcsProjectId?: string;
  gcsBucketName?: string;
  gcsServiceAccountJson?: string;

  // Upload Configuration
  maxConcurrentUploads: number;
  maxImageSizeBytes: number;

  // Processing Configuration
  maxConcurrentProcessing: number;
  imageQuality: number;
  outputFormat: string;
  watermarkText: string;
  enableAutoProcessing: boolean;

  // Background Processing Configuration
  backgroundProcessingInterval: number;
  backgroundBatchSize: number;

  // Download Configuration
  maxConcurrentDownloads: number;
  imageDownloadTimeout: number;
  imageDownloadRetryAttempts: number;

  // Vision Analysis Configuration
  visionAnalysisModel: string;
  maxConcurrentVisionAnalysis: number;
  visionAnalysisTimeout: number;

  // Image Quality and Ordering
  autoSetPrimaryImage: boolean;
  autoReorderImages: boolean;
  minQualityScore: number;

  // Audit Fields
  createdAt?: string;
  updatedAt?: string;
  updatedBy?: string;
}

export interface UpdateImageProcessingConfigurationRequest {
  // Storage Configuration
  storageType?: string;
  localImagePath?: string;
  localImageUrl?: string;
  processedImagePath?: string;
  processedImageUrl?: string;
  cdnBaseUrl?: string;

  // Azure Blob Storage Configuration
  azureConnectionString?: string;
  azureContainerName?: string;

  // Amazon S3 Configuration
  awsAccessKeyId?: string;
  awsSecretAccessKey?: string;
  awsRegion?: string;
  awsBucketName?: string;

  // Google Cloud Storage Configuration
  gcsProjectId?: string;
  gcsBucketName?: string;
  gcsServiceAccountJson?: string;

  // Upload Configuration
  maxConcurrentUploads?: number;
  maxImageSizeBytes?: number;

  // Processing Configuration
  maxConcurrentProcessing?: number;
  imageQuality?: number;
  outputFormat?: string;
  watermarkText?: string;
  enableAutoProcessing?: boolean;

  // Background Processing Configuration
  backgroundProcessingInterval?: number;
  backgroundBatchSize?: number;

  // Download Configuration
  maxConcurrentDownloads?: number;
  imageDownloadTimeout?: number;
  imageDownloadRetryAttempts?: number;

  // Vision Analysis Configuration
  visionAnalysisModel?: string;
  maxConcurrentVisionAnalysis?: number;
  visionAnalysisTimeout?: number;

  // Image Quality and Ordering
  autoSetPrimaryImage?: boolean;
  autoReorderImages?: boolean;
  minQualityScore?: number;
}
