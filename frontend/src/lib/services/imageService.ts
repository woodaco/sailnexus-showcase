import { config } from '../config';
import { apiService } from './apiService';

interface ProcessedImageSizes {
    thumbnail?: string;
    small?: string;
    medium?: string;
    large?: string;
    original?: string;
}

interface ListingImage {
    id: number;
    url: string;
    altText?: string;
    width?: number;
    height?: number;
    sizeInBytes?: number;
    isPrimary: boolean;
    displayOrder: number;
    lastUpdatedDate: string;
    processedSizes?: ProcessedImageSizes;
}

interface ListingImagesResponse {
    listingId: number;
    images: ListingImage[];
    totalImages: number;
}

interface ImageProcessingStatus {
    listingId: number;
    totalImages: number;
    downloadedImages: number;
    processedImages: number;
    isFullyProcessed: boolean;
    processingProgress: number;
}

interface ImageOptimizationOptions {
    width?: number;
    height?: number;
    quality?: number;
    format?: 'webp' | 'jpeg' | 'png';
    fit?: 'cover' | 'contain' | 'fill';
    background?: string;
}

class ImageService {
    private readonly apiBaseUrl: string;
    private readonly cache = new Map<string, { data: unknown; timestamp: number }>();
    private readonly cacheTimeout = 5 * 60 * 1000; // 5 minutes

    constructor() {
        this.apiBaseUrl = config.imageServiceUrl;
    }

    // Auth + CSRF handled by apiService.request() — no raw fetch needed.

    /**
     * Get all images for a specific listing
     */
    async getListingImages(listingId: number): Promise<ListingImagesResponse> {
        const cacheKey = `listing_images_${listingId}`;
        const cached = this.getCached<ListingImagesResponse>(cacheKey);
        
        if (cached) {
            return cached;
        }

        try {
            const response = await apiService.get<ListingImagesResponse>(
                `${this.apiBaseUrl}/api/images/listing/${listingId}`
            );

            if (!response.success) {
                throw new Error(`Failed to fetch images`);
            }

            const data = response.data as ListingImagesResponse;
            this.setCached(cacheKey, data);
            return data;
        } catch (error) {
            // Error fetching listing images - returning empty response
            return {
                listingId,
                images: [],
                totalImages: 0
            };
        }
    }

    /**
     * Get image processing status for a listing
     */
    async getImageProcessingStatus(listingId: number): Promise<ImageProcessingStatus> {
        try {
            const response = await apiService.get<ImageProcessingStatus>(
                `${this.apiBaseUrl}/api/images/listing/${listingId}/status`
            );

            if (!response.success) {
                throw new Error(`Failed to fetch processing status`);
            }

            return response.data as ImageProcessingStatus;
        } catch (error) {
            // Error fetching image processing status - returning default
            return {
                listingId,
                totalImages: 0,
                downloadedImages: 0,
                processedImages: 0,
                isFullyProcessed: false,
                processingProgress: 0
            };
        }
    }

    /**
     * Trigger image processing for a listing
     */
    async processListingImages(listingId: number): Promise<boolean> {
        try {
            const response = await apiService.post<void>(
                `${this.apiBaseUrl}/api/images/listing/${listingId}/process`
            );

            if (!response.success) {
                throw new Error(`Failed to process images`);
            }

            this.clearCacheForListing(listingId);
            return true;
        } catch (error) {
            // Error processing listing images
            return false;
        }
    }

    /**
     * Get the best image URL for a given size and device
     */
    getBestImageUrl(
        image: ListingImage, 
        targetSize: 'thumbnail' | 'small' | 'medium' | 'large' | 'original' = 'medium',
        fallbackToOriginal = true
    ): string {
        const { processedSizes } = image;
        
        if (!processedSizes) {
            return image.url;
        }

        // Try to get the requested size
        let imageUrl = processedSizes[targetSize];
        
        // If not available and fallbackToOriginal is true, try larger sizes
        if (!imageUrl && fallbackToOriginal) {
            const sizePriority = ['original', 'large', 'medium', 'small', 'thumbnail'];
            const targetIndex = sizePriority.indexOf(targetSize);
            
            // Try larger sizes first
            for (let i = targetIndex - 1; i >= 0; i--) {
                const size = sizePriority[i] as keyof ProcessedImageSizes;
                if (processedSizes[size]) {
                    imageUrl = processedSizes[size];
                    break;
                }
            }
            
            // If still not found, try smaller sizes
            if (!imageUrl) {
                for (let i = targetIndex + 1; i < sizePriority.length; i++) {
                    const size = sizePriority[i] as keyof ProcessedImageSizes;
                    if (processedSizes[size]) {
                        imageUrl = processedSizes[size];
                        break;
                    }
                }
            }
        }
        
        return imageUrl || image.url;
    }

    /**
     * Get responsive image srcset
     */
    getResponsiveSrcSet(image: ListingImage): string {
        const { processedSizes } = image;
        
        if (!processedSizes) {
            return '';
        }

        const srcsetEntries: string[] = [];
        
        if (processedSizes.thumbnail) {
            srcsetEntries.push(`${processedSizes.thumbnail} 150w`);
        }
        if (processedSizes.small) {
            srcsetEntries.push(`${processedSizes.small} 300w`);
        }
        if (processedSizes.medium) {
            srcsetEntries.push(`${processedSizes.medium} 600w`);
        }
        if (processedSizes.large) {
            srcsetEntries.push(`${processedSizes.large} 1200w`);
        }
        if (processedSizes.original) {
            srcsetEntries.push(`${processedSizes.original} 1920w`);
        }
        
        return srcsetEntries.join(', ');
    }

    /**
     * Get image size recommendations based on viewport
     */
    getSizesAttribute(
        useCase: 'gallery' | 'thumbnail' | 'hero' | 'card' = 'card'
    ): string {
        switch (useCase) {
            case 'gallery':
                return '(max-width: 768px) 100vw, (max-width: 1200px) 50vw, 33vw';
            case 'thumbnail':
                return '(max-width: 768px) 80px, 120px';
            case 'hero':
                return '100vw';
            case 'card':
            default:
                return '(max-width: 768px) 100vw, (max-width: 1200px) 50vw, 25vw';
        }
    }

    /**
     * Preload critical images
     */
    preloadImage(url: string, priority = false): Promise<void> {
        return new Promise((resolve, reject) => {
            const img = new Image();
            
            img.onload = () => resolve();
            img.onerror = () => reject(new Error(`Failed to preload image: ${url}`));
            
            if (priority && 'fetchPriority' in img) {
                (img as HTMLImageElement & { fetchPriority: string }).fetchPriority = 'high';
            }
            
            img.src = url;
        });
    }

    /**
     * Preload all images for a listing
     */
    async preloadListingImages(
        listingId: number, 
        priorityCount = 3
    ): Promise<void> {
        try {
            const imagesData = await this.getListingImages(listingId);
            const sortedImages = this.sortImagesByPriority(imagesData.images);
            
            // Preload priority images
            const priorityImages = sortedImages.slice(0, priorityCount);
            const priorityPromises = priorityImages.map(image => {
                const url = this.getBestImageUrl(image, 'medium');
                return this.preloadImage(url, true);
            });
            
            await Promise.allSettled(priorityPromises);
            
            // Preload remaining images with lower priority
            const remainingImages = sortedImages.slice(priorityCount);
            const remainingPromises = remainingImages.map(image => {
                const url = this.getBestImageUrl(image, 'small');
                return this.preloadImage(url, false);
            });
            
            // Don't wait for these to complete
            Promise.allSettled(remainingPromises);
            
        } catch (error) {
            // Error preloading listing images
        }
    }

    /**
     * Sort images by priority (primary first, then by display order)
     */
    sortImagesByPriority(images: ListingImage[]): ListingImage[] {
        return [...images].sort((a, b) => {
            if (a.isPrimary && !b.isPrimary) return -1;
            if (!a.isPrimary && b.isPrimary) return 1;
            return a.displayOrder - b.displayOrder;
        });
    }

    /**
     * Generate placeholder image URL
     */
    getPlaceholderUrl(
        width = 400, 
        height = 300, 
        text = 'Loading...',
        backgroundColor = '#f3f4f6',
        textColor = '#9ca3af'
    ): string {
        const svg = `
            <svg width="${width}" height="${height}" xmlns="http://www.w3.org/2000/svg">
                <rect width="100%" height="100%" fill="${backgroundColor}"/>
                <text x="50%" y="50%" text-anchor="middle" dy="0.3em" fill="${textColor}" font-family="system-ui" font-size="14">
                    ${text}
                </text>
            </svg>
        `;
        return `data:image/svg+xml;base64,${btoa(svg)}`;
    }

    /**
     * Check if an image URL is valid
     */
    async validateImageUrl(url: string): Promise<boolean> {
        try {
            const response = await fetch(url, { method: 'HEAD' });
            return response.ok && (response.headers.get('content-type')?.startsWith('image/') ?? false);
        } catch {
            return false;
        }
    }

    /**
     * Get image metadata (dimensions, file size, etc.)
     */
    async getImageMetadata(url: string): Promise<{
        width: number;
        height: number;
        aspectRatio: number;
        size?: number;
    } | null> {
        return new Promise((resolve) => {
            const img = new Image();
            
            img.onload = () => {
                resolve({
                    width: img.naturalWidth,
                    height: img.naturalHeight,
                    aspectRatio: img.naturalWidth / img.naturalHeight
                });
            };
            
            img.onerror = () => resolve(null);
            img.src = url;
        });
    }

    /**
     * Cache management
     */
    private getCached<T>(key: string): T | null {
        const cached = this.cache.get(key);
        if (!cached) return null;
        
        const { data, timestamp } = cached;
        if (Date.now() - timestamp > this.cacheTimeout) {
            this.cache.delete(key);
            return null;
        }
        
        return data as T;
    }

    private setCached<T>(key: string, data: T): void {
        this.cache.set(key, {
            data,
            timestamp: Date.now()
        });
    }

    private clearCacheForListing(listingId: number): void {
        const keysToDelete = Array.from(this.cache.keys())
            .filter(key => key.includes(`listing_${listingId}`) || key.includes(`${listingId}`));
        
        keysToDelete.forEach(key => this.cache.delete(key));
    }

    /**
     * Clear all cache
     */
    clearCache(): void {
        this.cache.clear();
    }

    /**
     * Get cache stats
     */
    getCacheStats(): { size: number; keys: string[] } {
        return {
            size: this.cache.size,
            keys: Array.from(this.cache.keys())
        };
    }
}

// Export singleton instance
export const imageService = new ImageService();

// Export types
export type {
    ListingImage,
    ProcessedImageSizes,
    ListingImagesResponse,
    ImageProcessingStatus,
    ImageOptimizationOptions
};