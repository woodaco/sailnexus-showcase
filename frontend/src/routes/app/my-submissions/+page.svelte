<script lang="ts">
  import { onMount } from 'svelte';
  import { page } from '$app/stores';
  import { goto, replaceState } from '$app/navigation';
  import {
    Ship, Plus, Clock, CheckCircle, XCircle, Eye, Edit, Trash2,
    Loader2, AlertCircle, Award, TrendingUp, FileText, RefreshCw
  } from '@lucide/svelte';
  import * as AlertDialog from '$lib/components/ui/alert-dialog';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import * as Tabs from '$lib/components/ui/tabs';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { apiService } from '$lib/services/apiService';
  import type { BoatListing, Boat } from '$lib/types/boat';
  import type { UserSubmissionSummaryDto } from '$lib/services/apiService';

  // State
  let activeTab = $state<'listings' | 'models'>('listings');
  let isLoading = $state(false);
  let error = $state<string | null>(null);
  let summary = $state<UserSubmissionSummaryDto | null>(null);
  let listings = $state<BoatListing[]>([]);
  let models = $state<Boat[]>([]);
  let listingPage = $state(1);
  let modelPage = $state(1);
  let listingTotalPages = $state(1);
  let modelTotalPages = $state(1);
  let showSuccessMessage = $state(false);
  let successType = $state<'listing' | 'model' | null>(null);

  // AlertDialog state for delete confirmations
  let showDeleteDialog = $state(false);
  let pendingDeleteId = $state<number | null>(null);
  let pendingDeleteType = $state<'listing' | 'model'>('listing');

  // Check for success message
  onMount(() => {
    const urlParams = new URLSearchParams(window.location.search);
    const success = urlParams.get('success');
    if (success === 'listing' || success === 'model') {
      showSuccessMessage = true;
      successType = success;
      // Clear URL params
      replaceState('/app/my-submissions', {});
      // Hide message after 5 seconds
      setTimeout(() => {
        showSuccessMessage = false;
      }, 5000);
    }

    loadData();
  });

  async function loadData() {
    isLoading = true;
    error = null;

    try {
      const summaryResponse = await apiService.getSubmissionSummary();
      if (summaryResponse.success && summaryResponse.data) {
        summary = summaryResponse.data;
      }

      await Promise.all([loadListings(), loadModels()]);
    } catch (err) {
      error = err instanceof Error ? err.message : 'Failed to load submissions';
    } finally {
      isLoading = false;
    }
  }

  async function loadListings() {
    const response = await apiService.getMyListings(listingPage, 10);
    if (response.success && response.data) {
      const data = response.data;
      listings = data.items || [];
      listingTotalPages = data.totalPages || 1;
    }
  }

  async function loadModels() {
    const response = await apiService.getMyBoatModels(modelPage, 10);
    if (response.success && response.data) {
      const data = response.data;
      models = data.items || [];
      modelTotalPages = data.totalPages || 1;
    }
  }

  function deleteListing(id: number) {
    pendingDeleteId = id;
    pendingDeleteType = 'listing';
    showDeleteDialog = true;
  }

  function deleteModel(id: number) {
    pendingDeleteId = id;
    pendingDeleteType = 'model';
    showDeleteDialog = true;
  }

  async function confirmDelete() {
    if (pendingDeleteId === null) return;
    const id = pendingDeleteId;
    const type = pendingDeleteType;
    showDeleteDialog = false;
    pendingDeleteId = null;

    try {
      if (type === 'listing') {
        const response = await apiService.deleteMyListing(id);
        if (response.success) {
          listings = listings.filter(l => l.id !== id);
          if (summary) {
            summary.totalListings--;
          }
        }
      } else {
        const response = await apiService.deleteMyBoatModel(id);
        if (response.success) {
          models = models.filter(m => m.id !== id);
          if (summary) {
            summary.totalBoatModels--;
          }
        }
      }
    } catch (err) {
      error = err instanceof Error ? err.message : `Failed to delete ${type}`;
    }
  }

  function getStatusBadge(status: string) {
    switch (status?.toLowerCase()) {
      case 'approved':
        return { variant: 'default' as const, icon: CheckCircle, class: 'bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-400' };
      case 'pending':
        return { variant: 'secondary' as const, icon: Clock, class: 'bg-yellow-100 text-yellow-800 dark:bg-yellow-900/30 dark:text-yellow-400' };
      case 'rejected':
        return { variant: 'destructive' as const, icon: XCircle, class: 'bg-red-100 text-red-800 dark:bg-red-900/30 dark:text-red-400' };
      default:
        return { variant: 'secondary' as const, icon: Clock, class: '' };
    }
  }
</script>

<svelte:head>
  <title>My Submissions — SailNexus</title>
</svelte:head>

<div class="min-h-screen bg-gradient-to-b from-background to-muted/20">
  <div class="container-content py-8">
    <!-- Header -->
    <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 mb-8">
      <div>
        <h1 class="text-2xl font-bold">My Submissions</h1>
        <p class="text-muted-foreground">Manage your boat listings and model contributions</p>
      </div>
      <div class="flex gap-3">
        <Button.Root variant="outline" onclick={() => goto('/app/submit-model')} class="gap-2">
          <Plus class="w-4 h-4" />
          Add Boat Model
        </Button.Root>
        <Button.Root onclick={() => goto('/app/submit-listing')} class="gap-2">
          <Plus class="w-4 h-4" />
          List a Boat
        </Button.Root>
      </div>
    </div>

    <!-- Success Message -->
    {#if showSuccessMessage}
      <Card.Root class="mb-6 border-green-200 dark:border-green-800 bg-green-50/50 dark:bg-green-950/20">
        <Card.Content class="p-4 flex items-center gap-3">
          <CheckCircle class="w-5 h-5 text-green-600 dark:text-green-400" />
          <span class="font-medium text-green-800 dark:text-green-200">
            {#if successType === 'listing'}
              Your boat listing has been submitted successfully!
            {:else}
              Your boat model has been submitted successfully!
            {/if}
          </span>
        </Card.Content>
      </Card.Root>
    {/if}

    <!-- Summary Cards -->
    {#if summary}
      <div class="grid grid-cols-2 sm:grid-cols-4 gap-4 mb-8">
        <Card.Root>
          <Card.Content class="p-4 flex items-center gap-3">
            <div class="p-2 bg-blue-100 dark:bg-blue-900/30 rounded-lg">
              <FileText class="w-5 h-5 text-blue-600 dark:text-blue-400" />
            </div>
            <div>
              <div class="text-2xl font-bold">{summary.totalListings}</div>
              <div class="text-xs text-muted-foreground">Total Listings</div>
            </div>
          </Card.Content>
        </Card.Root>

        <Card.Root>
          <Card.Content class="p-4 flex items-center gap-3">
            <div class="p-2 bg-green-100 dark:bg-green-900/30 rounded-lg">
              <CheckCircle class="w-5 h-5 text-green-600 dark:text-green-400" />
            </div>
            <div>
              <div class="text-2xl font-bold">{summary.approvedListings}</div>
              <div class="text-xs text-muted-foreground">Approved</div>
            </div>
          </Card.Content>
        </Card.Root>

        <Card.Root>
          <Card.Content class="p-4 flex items-center gap-3">
            <div class="p-2 bg-purple-100 dark:bg-purple-900/30 rounded-lg">
              <Ship class="w-5 h-5 text-purple-600 dark:text-purple-400" />
            </div>
            <div>
              <div class="text-2xl font-bold">{summary.totalBoatModels}</div>
              <div class="text-xs text-muted-foreground">Boat Models</div>
            </div>
          </Card.Content>
        </Card.Root>

        <Card.Root>
          <Card.Content class="p-4 flex items-center gap-3">
            <div class="p-2 bg-amber-100 dark:bg-amber-900/30 rounded-lg">
              <Award class="w-5 h-5 text-amber-600 dark:text-amber-400" />
            </div>
            <div>
              <div class="text-lg font-bold">
                {#if summary.isVerifiedSubmitter}
                  Verified
                {:else}
                  {summary.approvalsUntilTrusted} more
                {/if}
              </div>
              <div class="text-xs text-muted-foreground">
                {summary.isVerifiedSubmitter ? 'Trusted Status' : 'Until Trusted'}
              </div>
            </div>
          </Card.Content>
        </Card.Root>
      </div>
    {/if}

    <!-- Tabs -->
    <Tabs.Root value={activeTab} onValueChange={(v) => activeTab = v as typeof activeTab}>
      <Tabs.List class="mb-6">
        <Tabs.Trigger value="listings" class="gap-2">
          <FileText class="w-4 h-4" />
          Listings
          {#if summary?.pendingListings}
            <Badge variant="secondary" class="ml-1">{summary.pendingListings}</Badge>
          {/if}
        </Tabs.Trigger>
        <Tabs.Trigger value="models" class="gap-2">
          <Ship class="w-4 h-4" />
          Boat Models
        </Tabs.Trigger>
      </Tabs.List>

      <!-- Listings Tab -->
      <Tabs.Content value="listings">
        {#if isLoading}
          <div class="flex items-center justify-center py-12">
            <Loader2 class="w-8 h-8 text-primary animate-spin" />
          </div>
        {:else if error}
          <Card.Root class="border-destructive/20">
            <Card.Content class="p-6 text-center">
              <AlertCircle class="w-12 h-12 mx-auto mb-4 text-destructive" />
              <p class="text-destructive">{error}</p>
              <Button.Root variant="outline" onclick={loadData} class="mt-4">
                Try Again
              </Button.Root>
            </Card.Content>
          </Card.Root>
        {:else if listings.length === 0}
          <Card.Root>
            <Card.Content class="p-12 text-center">
              <Ship class="w-16 h-16 mx-auto mb-4 text-muted-foreground/50" />
              <h3 class="text-lg font-semibold mb-2">No Listings Yet</h3>
              <p class="text-muted-foreground mb-6">
                You haven't listed any boats for sale yet.
              </p>
              <Button.Root onclick={() => goto('/app/submit-listing')} class="gap-2">
                <Plus class="w-4 h-4" />
                List Your First Boat
              </Button.Root>
            </Card.Content>
          </Card.Root>
        {:else}
          <div class="space-y-4">
            {#each listings as listing (listing.id)}
              {@const statusInfo = getStatusBadge(listing.submissionStatus || 'Approved')}
              {@const StatusIcon = statusInfo.icon}
              <Card.Root class="hover:shadow-md transition-shadow">
                <Card.Content class="p-4">
                  <div class="flex items-start gap-4">
                    <!-- Thumbnail -->
                    <div class="w-24 h-24 flex-shrink-0 rounded-lg overflow-hidden bg-muted">
                      {#if listing.mainImageUrl}
                        <img
                          src={listing.mainImageUrl}
                          alt={listing.title}
                          class="w-full h-full object-cover"
                        />
                      {:else}
                        <div class="w-full h-full flex items-center justify-center">
                          <Ship class="w-8 h-8 text-muted-foreground/50" />
                        </div>
                      {/if}
                    </div>

                    <!-- Details -->
                    <div class="flex-1 min-w-0">
                      <div class="flex items-start justify-between gap-2">
                        <div>
                          <h3 class="font-semibold truncate">{listing.title}</h3>
                          <p class="text-sm text-muted-foreground">
                            {listing.year} {listing.make} {listing.model}
                          </p>
                        </div>
                        <Badge class={statusInfo.class}>
                          <StatusIcon class="w-3 h-3 mr-1" />
                          {listing.submissionStatus || 'Approved'}
                        </Badge>
                      </div>

                      <div class="flex items-center gap-4 mt-2 text-sm text-muted-foreground">
                        <span class="font-semibold text-foreground">
                          ${listing.price?.toLocaleString()}
                        </span>
                        <span>{listing.city}, {listing.state}</span>
                      </div>

                      <!-- Rejection Notes -->
                      {#if listing.submissionStatus?.toLowerCase() === 'rejected' && (listing.moderationNotes || (listing as { ModerationNotes?: string }).ModerationNotes)}
                        <div class="mt-2 p-2.5 rounded-md bg-destructive/10 border border-destructive/20">
                          <p class="text-xs font-medium text-destructive mb-0.5">Rejection Reason:</p>
                          <p class="text-sm text-destructive/90">{listing.moderationNotes || (listing as { ModerationNotes?: string }).ModerationNotes}</p>
                        </div>
                      {/if}

                      <!-- Actions -->
                      <div class="flex items-center gap-2 mt-3">
                        <Button.Root
                          variant="ghost"
                          size="sm"
                          onclick={() => goto(`/app/boat-listings/${listing.id}`)}
                          class="gap-1"
                        >
                          <Eye class="w-4 h-4" />
                          View
                        </Button.Root>
                        {#if listing.submissionStatus === 'Pending'}
                          <Button.Root
                            variant="ghost"
                            size="sm"
                            onclick={() => goto(`/app/submit-listing?edit=${listing.id}`)}
                            class="gap-1"
                          >
                            <Edit class="w-4 h-4" />
                            Edit
                          </Button.Root>
                        {/if}
                        {#if listing.submissionStatus?.toLowerCase() === 'rejected'}
                          <Button.Root
                            variant="ghost"
                            size="sm"
                            onclick={() => goto(`/app/submit-listing?edit=${listing.id}`)}
                            class="gap-1 text-primary"
                          >
                            <RefreshCw class="w-4 h-4" />
                            Edit & Resubmit
                          </Button.Root>
                        {/if}
                        <Button.Root
                          variant="ghost"
                          size="sm"
                          onclick={() => deleteListing(listing.id)}
                          class="gap-1 text-destructive hover:text-destructive"
                        >
                          <Trash2 class="w-4 h-4" />
                          Delete
                        </Button.Root>
                      </div>
                    </div>
                  </div>
                </Card.Content>
              </Card.Root>
            {/each}

            <!-- Pagination -->
            {#if listingTotalPages > 1}
              <div class="flex justify-center gap-2 pt-4">
                <Button.Root
                  variant="outline"
                  size="sm"
                  disabled={listingPage <= 1}
                  onclick={() => { listingPage--; loadListings(); }}
                >
                  Previous
                </Button.Root>
                <span class="px-4 py-2 text-sm text-muted-foreground">
                  Page {listingPage} of {listingTotalPages}
                </span>
                <Button.Root
                  variant="outline"
                  size="sm"
                  disabled={listingPage >= listingTotalPages}
                  onclick={() => { listingPage++; loadListings(); }}
                >
                  Next
                </Button.Root>
              </div>
            {/if}
          </div>
        {/if}
      </Tabs.Content>

      <!-- Models Tab -->
      <Tabs.Content value="models">
        {#if isLoading}
          <div class="flex items-center justify-center py-12">
            <Loader2 class="w-8 h-8 text-primary animate-spin" />
          </div>
        {:else if error}
          <Card.Root class="border-destructive/20">
            <Card.Content class="p-6 text-center">
              <AlertCircle class="w-12 h-12 mx-auto mb-4 text-destructive" />
              <p class="text-destructive">{error}</p>
              <Button.Root variant="outline" onclick={loadData} class="mt-4">
                Try Again
              </Button.Root>
            </Card.Content>
          </Card.Root>
        {:else if models.length === 0}
          <Card.Root>
            <Card.Content class="p-12 text-center">
              <Ship class="w-16 h-16 mx-auto mb-4 text-muted-foreground/50" />
              <h3 class="text-lg font-semibold mb-2">No Boat Models Yet</h3>
              <p class="text-muted-foreground mb-6">
                Help the community by contributing boat model specifications.
              </p>
              <Button.Root onclick={() => goto('/app/submit-model')} class="gap-2">
                <Plus class="w-4 h-4" />
                Add a Boat Model
              </Button.Root>
            </Card.Content>
          </Card.Root>
        {:else}
          <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
            {#each models as model (model.id)}
              {@const statusInfo = getStatusBadge(model.submissionStatus || 'Approved')}
              {@const StatusIcon = statusInfo.icon}
              <Card.Root class="hover:shadow-md transition-shadow">
                <Card.Content class="p-4">
                  <div class="flex items-start justify-between gap-2 mb-2">
                    <div>
                      <h3 class="font-semibold">{model.make} {model.model}</h3>
                      <p class="text-sm text-muted-foreground">
                        {#if model.yearIntroduced}
                          {model.yearIntroduced}{model.yearDiscontinued ? `-${model.yearDiscontinued}` : '+'}
                        {/if}
                      </p>
                    </div>
                    <Badge class={statusInfo.class}>
                      <StatusIcon class="w-3 h-3 mr-1" />
                      {model.submissionStatus || 'Approved'}
                    </Badge>
                  </div>

                  <div class="flex flex-wrap gap-2 text-sm text-muted-foreground">
                    {#if model.lengthOverall}
                      <span>{model.lengthOverall}'</span>
                    {/if}
                    {#if model.riggingTypeDetailed}
                      <span>{model.riggingTypeDetailed}</span>
                    {/if}
                    {#if model.designer}
                      <span>by {model.designer}</span>
                    {/if}
                  </div>

                  <!-- Rejection Notes -->
                  {#if model.submissionStatus?.toLowerCase() === 'rejected' && (model.moderationNotes || (model as { ModerationNotes?: string }).ModerationNotes)}
                    <div class="mt-2 p-2.5 rounded-md bg-destructive/10 border border-destructive/20">
                      <p class="text-xs font-medium text-destructive mb-0.5">Rejection Reason:</p>
                      <p class="text-sm text-destructive/90">{model.moderationNotes || (model as { ModerationNotes?: string }).ModerationNotes}</p>
                    </div>
                  {/if}

                  <div class="flex items-center gap-2 mt-3">
                    <Button.Root
                      variant="ghost"
                      size="sm"
                      onclick={() => goto(`/app/boats/${model.id}`)}
                      class="gap-1"
                    >
                      <Eye class="w-4 h-4" />
                      View
                    </Button.Root>
                    {#if model.submissionStatus?.toLowerCase() === 'pending'}
                      <Button.Root
                        variant="ghost"
                        size="sm"
                        onclick={() => goto(`/app/submit-model?edit=${model.id}`)}
                        class="gap-1"
                      >
                        <Edit class="w-4 h-4" />
                        Edit
                      </Button.Root>
                    {/if}
                    {#if model.submissionStatus?.toLowerCase() === 'rejected'}
                      <Button.Root
                        variant="ghost"
                        size="sm"
                        onclick={() => goto(`/app/submit-model?edit=${model.id}`)}
                        class="gap-1 text-primary"
                      >
                        <RefreshCw class="w-4 h-4" />
                        Edit & Resubmit
                      </Button.Root>
                    {/if}
                    {#if model.submissionStatus?.toLowerCase() === 'pending' || model.submissionStatus?.toLowerCase() === 'rejected'}
                      <Button.Root
                        variant="ghost"
                        size="sm"
                        onclick={() => deleteModel(model.id)}
                        class="gap-1 text-destructive hover:text-destructive"
                      >
                        <Trash2 class="w-4 h-4" />
                        Delete
                      </Button.Root>
                    {/if}
                  </div>
                </Card.Content>
              </Card.Root>
            {/each}
          </div>

          <!-- Pagination -->
          {#if modelTotalPages > 1}
            <div class="flex justify-center gap-2 pt-4">
              <Button.Root
                variant="outline"
                size="sm"
                disabled={modelPage <= 1}
                onclick={() => { modelPage--; loadModels(); }}
              >
                Previous
              </Button.Root>
              <span class="px-4 py-2 text-sm text-muted-foreground">
                Page {modelPage} of {modelTotalPages}
              </span>
              <Button.Root
                variant="outline"
                size="sm"
                disabled={modelPage >= modelTotalPages}
                onclick={() => { modelPage++; loadModels(); }}
              >
                Next
              </Button.Root>
            </div>
          {/if}
        {/if}
      </Tabs.Content>
    </Tabs.Root>

    <!-- Trust Status Info -->
    {#if summary && !summary.isVerifiedSubmitter}
      <Card.Root class="mt-8 border-primary/20 bg-primary/5">
        <Card.Content class="p-4">
          <div class="flex items-start gap-3">
            <TrendingUp class="w-5 h-5 text-primary flex-shrink-0 mt-0.5" />
            <div>
              <h4 class="font-medium">Become a Trusted Submitter</h4>
              <p class="text-sm text-muted-foreground mt-1">
                After {summary.approvalsUntilTrusted} more approved submissions, your future listings
                and boat models will be automatically published without moderation.
              </p>
            </div>
          </div>
        </Card.Content>
      </Card.Root>
    {/if}
  </div>
</div>

<AlertDialog.Root bind:open={showDeleteDialog}>
  <AlertDialog.Content>
    <AlertDialog.Header>
      <AlertDialog.Title>Delete {pendingDeleteType === 'listing' ? 'listing' : 'boat model'}?</AlertDialog.Title>
      <AlertDialog.Description>This action cannot be undone. The {pendingDeleteType === 'listing' ? 'listing' : 'boat model'} will be permanently removed.</AlertDialog.Description>
    </AlertDialog.Header>
    <AlertDialog.Footer>
      <AlertDialog.Cancel>Cancel</AlertDialog.Cancel>
      <AlertDialog.Action onclick={confirmDelete} class="bg-destructive text-destructive-foreground hover:bg-destructive/90">Delete</AlertDialog.Action>
    </AlertDialog.Footer>
  </AlertDialog.Content>
</AlertDialog.Root>
