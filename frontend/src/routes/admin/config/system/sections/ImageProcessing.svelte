<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import * as Select from '$lib/components/ui/select';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import SubsectionHeader from '$lib/components/ui/subsection-header.svelte';
	import { Image } from '@lucide/svelte';
	import type { ImageProcessingConfiguration } from '$lib/types/imageProcessingConfiguration';

	interface Props {
		imageProcessingConfig: ImageProcessingConfiguration;
		savingImageProcessing: boolean;
		onSave: () => void;
		onReset: () => void;
	}

	let {
		imageProcessingConfig = $bindable(),
		savingImageProcessing,
		onSave,
		onReset
	}: Props = $props();
</script>

<ConfigSection
	id="image-processing"
	title="Image Processing"
	description="Storage, processing, and vision analysis settings"
	number={4}
	color="purple"
	icon={Image}
>
	{#snippet headerActions()}
		<Button variant="outline" onclick={onReset} disabled={savingImageProcessing} size="sm">
			Reset
		</Button>
		<Button onclick={onSave} disabled={savingImageProcessing} size="sm">
			{savingImageProcessing ? 'Saving...' : 'Save'}
		</Button>
	{/snippet}

	<div class="space-y-6">
		<SubsectionHeader title="Storage Configuration" color="purple" />
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Storage Type</Label>
				<Select.Root type="single" bind:value={imageProcessingConfig.storageType}>
					<Select.Trigger>
						<span>{imageProcessingConfig.storageType || 'Select storage type...'}</span>
					</Select.Trigger>
					<Select.Content>
						<Select.Item value="Local">Local File System</Select.Item>
						<Select.Item value="Azure">Azure Blob Storage</Select.Item>
						<Select.Item value="S3">Amazon S3</Select.Item>
						<Select.Item value="GCS">Google Cloud Storage</Select.Item>
					</Select.Content>
				</Select.Root>
				<p class="text-xs text-muted-foreground">Where to store uploaded and processed images</p>
			</div>
			<div class="space-y-2">
				<Label>CDN Base URL</Label>
				<Input bind:value={imageProcessingConfig.cdnBaseUrl} placeholder="https://cdn.example.com" />
				<p class="text-xs text-muted-foreground">Optional CDN URL for serving images</p>
			</div>
			{#if imageProcessingConfig.storageType === 'Local'}
				<div class="space-y-2">
					<Label>Local Image Path</Label>
					<Input bind:value={imageProcessingConfig.localImagePath} placeholder="wwwroot/images" />
				</div>
			{/if}
		</div>

		{#if imageProcessingConfig.storageType === 'Local'}
			<div class="grid grid-cols-3 gap-4">
				<div class="space-y-2">
					<Label>Local Image URL</Label>
					<Input bind:value={imageProcessingConfig.localImageUrl} placeholder="/images" />
				</div>
				<div class="space-y-2">
					<Label>Processed Image Path</Label>
					<Input bind:value={imageProcessingConfig.processedImagePath} placeholder="wwwroot/images/processed" />
				</div>
				<div class="space-y-2">
					<Label>Processed Image URL</Label>
					<Input bind:value={imageProcessingConfig.processedImageUrl} placeholder="/images/processed" />
				</div>
			</div>
		{/if}

		{#if imageProcessingConfig.storageType === 'Azure'}
			<SubsectionHeader title="Azure Blob Storage Configuration" color="purple" />
			<div class="grid grid-cols-2 gap-4">
				<div class="space-y-2">
					<Label>Connection String</Label>
					<Input
						type="password"
						bind:value={imageProcessingConfig.azureConnectionString}
						placeholder="DefaultEndpointsProtocol=https;AccountName=..."
					/>
					<p class="text-xs text-muted-foreground">Azure Storage account connection string</p>
				</div>
				<div class="space-y-2">
					<Label>Container Name</Label>
					<Input bind:value={imageProcessingConfig.azureContainerName} placeholder="images" />
					<p class="text-xs text-muted-foreground">Blob container for storing images</p>
				</div>
			</div>
		{/if}

		{#if imageProcessingConfig.storageType === 'S3'}
			<SubsectionHeader title="Amazon S3 Configuration" color="purple" />
			<div class="grid grid-cols-2 gap-4">
				<div class="space-y-2">
					<Label>Access Key ID</Label>
					<Input
						type="password"
						bind:value={imageProcessingConfig.awsAccessKeyId}
						placeholder="AKIAIOSFODNN7EXAMPLE"
					/>
					<p class="text-xs text-muted-foreground">AWS IAM Access Key ID</p>
				</div>
				<div class="space-y-2">
					<Label>Secret Access Key</Label>
					<Input
						type="password"
						bind:value={imageProcessingConfig.awsSecretAccessKey}
						placeholder="wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY"
					/>
					<p class="text-xs text-muted-foreground">AWS IAM Secret Access Key</p>
				</div>
			</div>
			<div class="grid grid-cols-2 gap-4">
				<div class="space-y-2">
					<Label>Region</Label>
					<Select.Root type="single" bind:value={imageProcessingConfig.awsRegion}>
						<Select.Trigger>
							<span>{imageProcessingConfig.awsRegion || 'Select region...'}</span>
						</Select.Trigger>
						<Select.Content>
							<Select.Item value="us-east-1">US East (N. Virginia)</Select.Item>
							<Select.Item value="us-east-2">US East (Ohio)</Select.Item>
							<Select.Item value="us-west-1">US West (N. California)</Select.Item>
							<Select.Item value="us-west-2">US West (Oregon)</Select.Item>
							<Select.Item value="eu-west-1">EU (Ireland)</Select.Item>
							<Select.Item value="eu-west-2">EU (London)</Select.Item>
							<Select.Item value="eu-central-1">EU (Frankfurt)</Select.Item>
							<Select.Item value="ap-northeast-1">Asia Pacific (Tokyo)</Select.Item>
							<Select.Item value="ap-southeast-1">Asia Pacific (Singapore)</Select.Item>
							<Select.Item value="ap-southeast-2">Asia Pacific (Sydney)</Select.Item>
						</Select.Content>
					</Select.Root>
					<p class="text-xs text-muted-foreground">AWS Region where bucket is located</p>
				</div>
				<div class="space-y-2">
					<Label>Bucket Name</Label>
					<Input bind:value={imageProcessingConfig.awsBucketName} placeholder="my-sailnexus-images" />
					<p class="text-xs text-muted-foreground">S3 bucket name for storing images</p>
				</div>
			</div>
		{/if}

		{#if imageProcessingConfig.storageType === 'GCS'}
			<SubsectionHeader title="Google Cloud Storage Configuration" color="purple" />
			<div class="grid grid-cols-2 gap-4">
				<div class="space-y-2">
					<Label>Project ID</Label>
					<Input bind:value={imageProcessingConfig.gcsProjectId} placeholder="my-gcp-project" />
					<p class="text-xs text-muted-foreground">Google Cloud Project ID</p>
				</div>
				<div class="space-y-2">
					<Label>Bucket Name</Label>
					<Input bind:value={imageProcessingConfig.gcsBucketName} placeholder="my-sailnexus-images" />
					<p class="text-xs text-muted-foreground">GCS bucket name for storing images</p>
				</div>
			</div>
			<div class="space-y-2">
				<Label>Service Account JSON</Label>
				<textarea
					class="flex min-h-[120px] w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 disabled:cursor-not-allowed disabled:opacity-50 font-mono"
					bind:value={imageProcessingConfig.gcsServiceAccountJson}
					placeholder="Paste service account JSON here..."
				></textarea>
				<p class="text-xs text-muted-foreground">Paste the full JSON content of your GCS service account key file</p>
			</div>
		{/if}

		<SubsectionHeader title="Upload and Processing" color="purple" />
		<div class="grid grid-cols-4 gap-4">
			<div class="space-y-2">
				<Label>Max Concurrent Uploads</Label>
				<Input type="number" bind:value={imageProcessingConfig.maxConcurrentUploads} />
			</div>
			<div class="space-y-2">
				<Label>Max Concurrent Processing</Label>
				<Input type="number" bind:value={imageProcessingConfig.maxConcurrentProcessing} />
			</div>
			<div class="space-y-2">
				<Label>Image Quality (%)</Label>
				<Input type="number" min="1" max="100" bind:value={imageProcessingConfig.imageQuality} />
			</div>
			<div class="space-y-2">
				<Label>Output Format</Label>
				<Select.Root type="single" bind:value={imageProcessingConfig.outputFormat}>
					<Select.Trigger>
						<span>{imageProcessingConfig.outputFormat || 'Select format...'}</span>
					</Select.Trigger>
					<Select.Content>
						<Select.Item value="WebP">WebP (Recommended)</Select.Item>
						<Select.Item value="Jpeg">JPEG</Select.Item>
						<Select.Item value="Png">PNG</Select.Item>
						<Select.Item value="Avif">AVIF</Select.Item>
					</Select.Content>
				</Select.Root>
			</div>
		</div>
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Watermark Text</Label>
				<Input bind:value={imageProcessingConfig.watermarkText} placeholder="Optional watermark" />
			</div>
			<div class="flex items-center justify-between">
				<div>
					<Label>Enable Auto Processing</Label>
					<p class="text-xs text-muted-foreground">Automatically process uploaded images</p>
				</div>
				<Switch bind:checked={imageProcessingConfig.enableAutoProcessing} />
			</div>
		</div>

		<SubsectionHeader title="Background Processing" color="purple" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Background Processing Interval (seconds)</Label>
				<Input type="number" bind:value={imageProcessingConfig.backgroundProcessingInterval} />
			</div>
			<div class="space-y-2">
				<Label>Background Batch Size</Label>
				<Input type="number" bind:value={imageProcessingConfig.backgroundBatchSize} />
			</div>
		</div>

		<SubsectionHeader title="Download Configuration" color="purple" />
		<div class="grid grid-cols-4 gap-4">
			<div class="space-y-2">
				<Label>Max Concurrent Downloads</Label>
				<Input type="number" bind:value={imageProcessingConfig.maxConcurrentDownloads} />
			</div>
			<div class="space-y-2">
				<Label>Max Image Size (bytes)</Label>
				<Input type="number" bind:value={imageProcessingConfig.maxImageSizeBytes} />
			</div>
			<div class="space-y-2">
				<Label>Image Download Timeout (s)</Label>
				<Input type="number" bind:value={imageProcessingConfig.imageDownloadTimeout} />
			</div>
			<div class="space-y-2">
				<Label>Image Download Retry Attempts</Label>
				<Input type="number" bind:value={imageProcessingConfig.imageDownloadRetryAttempts} />
			</div>
		</div>

		<SubsectionHeader title="Vision Analysis" color="purple" />
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Vision Analysis Model</Label>
				<Input bind:value={imageProcessingConfig.visionAnalysisModel} placeholder="Vision model name" />
			</div>
			<div class="space-y-2">
				<Label>Max Concurrent Vision Analysis</Label>
				<Input type="number" bind:value={imageProcessingConfig.maxConcurrentVisionAnalysis} />
			</div>
			<div class="space-y-2">
				<Label>Vision Analysis Timeout (s)</Label>
				<Input type="number" bind:value={imageProcessingConfig.visionAnalysisTimeout} />
			</div>
		</div>

		<SubsectionHeader title="Image Quality and Ordering" color="purple" />
		<div class="grid grid-cols-3 gap-4">
			<div class="flex items-center justify-between">
				<div>
					<Label>Auto Set Primary Image</Label>
					<p class="text-xs text-muted-foreground">Automatically select best primary image</p>
				</div>
				<Switch bind:checked={imageProcessingConfig.autoSetPrimaryImage} />
			</div>
			<div class="flex items-center justify-between">
				<div>
					<Label>Auto Reorder Images</Label>
					<p class="text-xs text-muted-foreground">Automatically reorder by quality</p>
				</div>
				<Switch bind:checked={imageProcessingConfig.autoReorderImages} />
			</div>
			<div class="space-y-2">
				<Label>Min Quality Score</Label>
				<!-- Backend MinQualityScore is an int validated 0–100 (default 30), not a 0–1 float — keep range/step in lockstep. -->
					<Input type="number" step="1" min="0" max="100" bind:value={imageProcessingConfig.minQualityScore} />
					<p class="text-xs text-muted-foreground">Minimum image quality (0–100) to keep during processing.</p>
			</div>
		</div>

		{#if imageProcessingConfig.updatedAt}
			<div class="text-xs text-muted-foreground">
				Last updated: {new Date(imageProcessingConfig.updatedAt).toLocaleString()}
			</div>
		{/if}
	</div>
</ConfigSection>
