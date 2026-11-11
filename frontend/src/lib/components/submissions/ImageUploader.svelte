<script lang="ts">
  import { Upload, X, Star, GripVertical, Image, Loader2, AlertCircle } from '@lucide/svelte';
  import * as Button from '$lib/components/ui/button';
  import { cn } from '$lib/utils';
  import { fade, scale } from 'svelte/transition';
  import { flip } from 'svelte/animate';

  interface UploadedImage {
    id: string;
    file?: File;
    url: string;
    isPrimary: boolean;
    isUploading: boolean;
    error?: string;
  }

  interface Props {
    images: UploadedImage[];
    onimageschange: (images: UploadedImage[]) => void;
    maxImages?: number;
    maxFileSizeMB?: number;
    acceptedTypes?: string[];
    disabled?: boolean;
  }

  let {
    images = [],
    onimageschange,
    maxImages = 20,
    maxFileSizeMB = 10,
    acceptedTypes = ['image/jpeg', 'image/png', 'image/webp'],
    disabled = false
  }: Props = $props();

  // State
  let isDragging = $state(false);
  let dragCounter = $state(0);
  let fileInputRef = $state<HTMLInputElement | null>(null);

  // Derived
  let canAddMore = $derived(images.length < maxImages && !disabled);
  let hasImages = $derived(images.length > 0);

  // Drag state tracking
  let draggedIndex = $state<number | null>(null);
  let dragOverIndex = $state<number | null>(null);

  // Functions
  function generateId(): string {
    return `img_${Date.now()}_${Math.random().toString(36).substr(2, 9)}`;
  }

  function validateFile(file: File): string | null {
    if (!acceptedTypes.includes(file.type)) {
      return `Invalid file type. Accepted: ${acceptedTypes.map(t => t.split('/')[1]).join(', ')}`;
    }
    if (file.size > maxFileSizeMB * 1024 * 1024) {
      return `File too large. Maximum size: ${maxFileSizeMB}MB`;
    }
    return null;
  }

  function handleFiles(files: FileList | null) {
    if (!files || !canAddMore) return;

    const remainingSlots = maxImages - images.length;
    const filesToProcess = Array.from(files).slice(0, remainingSlots);

    const newImages: UploadedImage[] = filesToProcess.map(file => {
      const error = validateFile(file);
      return {
        id: generateId(),
        file,
        url: URL.createObjectURL(file),
        isPrimary: images.length === 0 && filesToProcess.indexOf(file) === 0, // First image is primary
        isUploading: false,
        error: error || undefined
      };
    });

    onimageschange([...images, ...newImages]);
  }

  function handleDrop(e: DragEvent) {
    e.preventDefault();
    isDragging = false;
    dragCounter = 0;
    handleFiles(e.dataTransfer?.files || null);
  }

  function handleDragEnter(e: DragEvent) {
    e.preventDefault();
    dragCounter++;
    isDragging = true;
  }

  function handleDragLeave(e: DragEvent) {
    e.preventDefault();
    dragCounter--;
    if (dragCounter === 0) {
      isDragging = false;
    }
  }

  function handleDragOver(e: DragEvent) {
    e.preventDefault();
  }

  function handleFileInputChange(e: Event) {
    const input = e.target as HTMLInputElement;
    handleFiles(input.files);
    input.value = ''; // Reset to allow selecting same file again
  }

  function openFileDialog() {
    fileInputRef?.click();
  }

  function removeImage(id: string) {
    const imageToRemove = images.find(img => img.id === id);
    if (imageToRemove?.url && imageToRemove.file) {
      URL.revokeObjectURL(imageToRemove.url);
    }

    const newImages = images.filter(img => img.id !== id);

    // If we removed the primary image, make the first remaining image primary
    if (imageToRemove?.isPrimary && newImages.length > 0) {
      newImages[0].isPrimary = true;
    }

    onimageschange(newImages);
  }

  function setPrimary(id: string) {
    const newImages = images.map(img => ({
      ...img,
      isPrimary: img.id === id
    }));
    onimageschange(newImages);
  }

  // Drag and drop reordering
  function handleImageDragStart(e: DragEvent, index: number) {
    draggedIndex = index;
    if (e.dataTransfer) {
      e.dataTransfer.effectAllowed = 'move';
    }
  }

  function handleImageDragOver(e: DragEvent, index: number) {
    e.preventDefault();
    if (draggedIndex !== null && draggedIndex !== index) {
      dragOverIndex = index;
    }
  }

  function handleImageDragEnd() {
    if (draggedIndex !== null && dragOverIndex !== null && draggedIndex !== dragOverIndex) {
      const newImages = [...images];
      const [movedImage] = newImages.splice(draggedIndex, 1);
      newImages.splice(dragOverIndex, 0, movedImage);
      onimageschange(newImages);
    }
    draggedIndex = null;
    dragOverIndex = null;
  }

  function handleImageDragLeave() {
    dragOverIndex = null;
  }
</script>

<div class="space-y-4">
  <!-- Drop Zone -->
  {#if canAddMore}
    <div
      role="button"
      tabindex="0"
      ondrop={handleDrop}
      ondragenter={handleDragEnter}
      ondragleave={handleDragLeave}
      ondragover={handleDragOver}
      onclick={openFileDialog}
      onkeydown={(e) => e.key === 'Enter' && openFileDialog()}
      class={cn(
        "relative border-2 border-dashed rounded-xl p-8 text-center cursor-pointer transition-all",
        "hover:border-primary hover:bg-primary/5",
        isDragging && "border-primary bg-primary/10 scale-[1.02]",
        disabled && "opacity-50 cursor-not-allowed hover:border-border hover:bg-transparent"
      )}
    >
      <input
        bind:this={fileInputRef}
        type="file"
        multiple
        accept={acceptedTypes.join(',')}
        onchange={handleFileInputChange}
        class="hidden"
        {disabled}
      />

      <div class="flex flex-col items-center gap-3">
        <div class={cn(
          "p-4 rounded-full transition-colors",
          isDragging ? "bg-primary/20" : "bg-muted"
        )}>
          <Upload class={cn(
            "w-8 h-8 transition-colors",
            isDragging ? "text-primary" : "text-muted-foreground"
          )} />
        </div>

        <div class="space-y-1">
          <p class="font-medium text-foreground">
            {isDragging ? 'Drop images here' : 'Drag & drop images'}
          </p>
          <p class="text-sm text-muted-foreground">
            or click to browse
          </p>
        </div>

        <div class="flex flex-wrap gap-2 justify-center text-xs text-muted-foreground">
          <span>JPEG, PNG, WebP</span>
          <span class="hidden sm:inline">|</span>
          <span>Max {maxFileSizeMB}MB each</span>
          <span class="hidden sm:inline">|</span>
          <span>Up to {maxImages} images</span>
        </div>
      </div>
    </div>
  {/if}

  <!-- Images Grid -->
  {#if hasImages}
    <div class="space-y-2">
      <div class="flex items-center justify-between">
        <span class="text-sm font-medium text-foreground">
          {images.length} / {maxImages} images
        </span>
        <span class="text-xs text-muted-foreground">
          Drag to reorder. Star = primary image.
        </span>
      </div>

      <div class="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 gap-3">
        {#each images as image, index (image.id)}
          <div
            animate:flip={{ duration: 200 }}
            draggable={!disabled}
            ondragstart={(e) => handleImageDragStart(e, index)}
            ondragover={(e) => handleImageDragOver(e, index)}
            ondragend={handleImageDragEnd}
            ondragleave={handleImageDragLeave}
            role="listitem"
            class={cn(
              "group relative aspect-square rounded-lg overflow-hidden border-2 transition-all",
              "bg-muted",
              image.isPrimary && "ring-2 ring-primary ring-offset-2",
              image.error && "border-destructive",
              draggedIndex === index && "opacity-50",
              dragOverIndex === index && "border-primary scale-105",
              !disabled && "cursor-grab active:cursor-grabbing"
            )}
            transition:scale={{ duration: 200 }}
          >
            <!-- Image Preview -->
            <img
              src={image.url}
              alt="Upload preview"
              class="w-full h-full object-cover"
            />

            <!-- Overlay with actions -->
            <div class={cn(
              "absolute inset-0 bg-black/50 opacity-0 group-hover:opacity-100 transition-opacity",
              "flex items-center justify-center gap-2"
            )}>
              {#if !image.isPrimary}
                <Button.Root
                  variant="ghost"
                  size="icon"
                  onclick={() => setPrimary(image.id)}
                  disabled={disabled}
                  class="h-8 w-8 bg-white/20 hover:bg-white/40 text-white"
                  title="Set as primary"
                >
                  <Star class="w-4 h-4" />
                </Button.Root>
              {/if}
              <Button.Root
                variant="ghost"
                size="icon"
                onclick={() => removeImage(image.id)}
                disabled={disabled}
                class="h-8 w-8 bg-white/20 hover:bg-destructive hover:text-white text-white"
                title="Remove image"
              >
                <X class="w-4 h-4" />
              </Button.Root>
            </div>

            <!-- Primary Badge -->
            {#if image.isPrimary}
              <div class="absolute top-2 left-2 px-2 py-1 bg-primary text-primary-foreground text-xs font-medium rounded-md flex items-center gap-1">
                <Star class="w-3 h-3 fill-current" />
                Primary
              </div>
            {/if}

            <!-- Upload Progress -->
            {#if image.isUploading}
              <div class="absolute inset-0 bg-black/70 flex items-center justify-center">
                <Loader2 class="w-8 h-8 text-white animate-spin" />
              </div>
            {/if}

            <!-- Error Indicator -->
            {#if image.error}
              <div class="absolute inset-0 bg-destructive/80 flex flex-col items-center justify-center p-2 text-center">
                <AlertCircle class="w-6 h-6 text-white mb-1" />
                <span class="text-xs text-white line-clamp-2">{image.error}</span>
              </div>
            {/if}

            <!-- Drag Handle -->
            {#if !disabled}
              <div class="absolute bottom-2 right-2 p-1 bg-black/30 rounded opacity-0 group-hover:opacity-100 transition-opacity">
                <GripVertical class="w-4 h-4 text-white" />
              </div>
            {/if}
          </div>
        {/each}

        <!-- Add More Button (inline) -->
        {#if canAddMore && hasImages}
          <button
            type="button"
            onclick={openFileDialog}
            disabled={disabled}
            class={cn(
              "aspect-square rounded-lg border-2 border-dashed flex flex-col items-center justify-center gap-2",
              "text-muted-foreground hover:text-primary hover:border-primary hover:bg-primary/5 transition-colors",
              disabled && "opacity-50 cursor-not-allowed"
            )}
          >
            <Upload class="w-6 h-6" />
            <span class="text-xs">Add More</span>
          </button>
        {/if}
      </div>
    </div>
  {/if}

  <!-- Empty State -->
  {#if !hasImages && !canAddMore}
    <div class="text-center py-8 text-muted-foreground">
      <Image class="w-12 h-12 mx-auto mb-2 opacity-50" />
      <p class="text-sm">No images added</p>
    </div>
  {/if}
</div>
