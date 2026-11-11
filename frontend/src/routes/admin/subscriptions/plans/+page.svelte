<script lang="ts">
  import { onMount } from 'svelte';
  import { Settings, Edit2, Check, X, DollarSign, Crown, Zap, Rocket, Loader2 } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { Button } from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { Input } from '$lib/components/ui/input';
  import { Label } from '$lib/components/ui/label';
  import * as Dialog from '$lib/components/ui/dialog';
  import * as Table from '$lib/components/ui/table';
  import { Switch } from '$lib/components/ui/switch';
  import { apiService } from '$lib/services/apiService';
  import { notifications } from '$lib/stores/toastStore.svelte';
  import { AdminPage, AdminLoading } from '$lib/components/admin/shell';
  import type { SubscriptionPlan } from '$lib/types/subscription';

  let plans = $state<SubscriptionPlan[]>([]);
  let loading = $state(true);
  let saving = $state(false);
  let editingPlan = $state<SubscriptionPlan | null>(null);
  let showEditDialog = $state(false);

  onMount(async () => {
    await loadPlans();
  });

  async function loadPlans() {
    loading = true;
    try {
      const response = await apiService.get<SubscriptionPlan[]>('/api/admin/subscriptions/plans');
      if (response.success && response.data) {
        plans = response.data;
      }
    } catch (err) {
      notifications.add({
        type: 'error',
        title: 'Error',
        message: 'Failed to load subscription plans',
        duration: 5000
      });
    } finally {
      loading = false;
    }
  }

  function handleEdit(plan: SubscriptionPlan) {
    editingPlan = { ...plan };
    showEditDialog = true;
  }

  async function handleSave() {
    if (!editingPlan) return;

    saving = true;
    try {
      const response = await apiService.put(`/api/admin/subscriptions/plans/${editingPlan.id}`, editingPlan);
      if (response.success) {
        notifications.add({
          type: 'success',
          title: 'Success',
          message: 'Plan updated successfully',
          duration: 3000
        });
        showEditDialog = false;
        await loadPlans();
      } else {
        notifications.add({
          type: 'error',
          title: 'Error',
          message: response.error || 'Failed to update plan',
          duration: 5000
        });
      }
    } catch (err) {
      notifications.add({
        type: 'error',
        title: 'Error',
        message: 'Failed to update plan',
        duration: 5000
      });
    } finally {
      saving = false;
    }
  }

  function getPlanIcon(planId: string) {
    switch (planId) {
      case 'basic': return Crown;
      case 'pro': return Zap;
      case 'enterprise': return Rocket;
      default: return DollarSign;
    }
  }

  function getPlanColor(planId: string) {
    switch (planId) {
      case 'basic': return 'bg-blue-500';
      case 'pro': return 'bg-purple-500';
      case 'enterprise': return 'bg-amber-500';
      default: return 'bg-gray-500';
    }
  }

  const formatCurrency = (amount: number) => {
    return new Intl.NumberFormat('en-US', {
      style: 'currency',
      currency: 'USD',
      maximumFractionDigits: 0
    }).format(amount);
  };

  const formatLimit = (limit: number) => {
    return limit === -1 ? 'Unlimited' : limit.toString();
  };
</script>

<svelte:head>
  <title>Manage Plans — SailNexus</title>
</svelte:head>

<AdminPage
  title="Subscription plans"
  description="Configure plan limits, features, and pricing"
  breadcrumbs={[{ label: 'Subscriptions', href: '/admin/subscriptions' }, { label: 'Plans' }]}
>
  {#snippet actions()}
    <Button href="/admin/subscriptions" variant="outline">Back to overview</Button>
  {/snippet}

  {#if loading}
    <AdminLoading label="Loading plans…" />
  {:else}
    <div class="grid grid-cols-1 lg:grid-cols-2 xl:grid-cols-4 gap-6">
      {#each plans as plan}
        {@const IconComponent = getPlanIcon(plan.id)}
        <Card.Root class="relative">
          {#if plan.isPopular}
            <div class="absolute -top-3 left-1/2 -translate-x-1/2">
              <Badge class="bg-gradient-to-r from-purple-500 to-indigo-500">Popular</Badge>
            </div>
          {/if}
          <Card.Header class="text-center">
            <div class="w-12 h-12 mx-auto mb-4 rounded-full {getPlanColor(plan.id)} flex items-center justify-center">
              <IconComponent class="w-6 h-6 text-white" />
            </div>
            <Card.Title class="text-xl">{plan.name}</Card.Title>
            <div class="text-3xl font-bold">
              {formatCurrency(plan.price)}
              <span class="text-sm font-normal text-muted-foreground">/{plan.interval}</span>
            </div>
          </Card.Header>
          <Card.Content class="space-y-4">
            <div class="space-y-2 text-sm">
              <div class="flex justify-between">
                <span class="text-muted-foreground">Favorites</span>
                <span class="font-medium">{formatLimit(plan.maxFavorites)}</span>
              </div>
              <div class="flex justify-between">
                <span class="text-muted-foreground">Alerts</span>
                <span class="font-medium">{formatLimit(plan.maxAlerts)}</span>
              </div>
              <div class="flex justify-between">
                <span class="text-muted-foreground">Saved Searches</span>
                <span class="font-medium">{formatLimit(plan.maxSavedSearches)}</span>
              </div>
            </div>

            <div class="border-t pt-4 space-y-2">
              <div class="flex items-center gap-2">
                {#if plan.canUseAI}
                  <Check class="w-4 h-4 text-green-500" />
                {:else}
                  <X class="w-4 h-4 text-red-500" />
                {/if}
                <span class="text-sm">AI Features</span>
              </div>
              <div class="flex items-center gap-2">
                {#if plan.canUseSMS}
                  <Check class="w-4 h-4 text-green-500" />
                {:else}
                  <X class="w-4 h-4 text-red-500" />
                {/if}
                <span class="text-sm">SMS Notifications</span>
              </div>
              <div class="flex items-center gap-2">
                {#if plan.canExportCSV}
                  <Check class="w-4 h-4 text-green-500" />
                {:else}
                  <X class="w-4 h-4 text-red-500" />
                {/if}
                <span class="text-sm">CSV Export</span>
              </div>
              <div class="flex items-center gap-2">
                {#if plan.canExportExcelPdf}
                  <Check class="w-4 h-4 text-green-500" />
                {:else}
                  <X class="w-4 h-4 text-red-500" />
                {/if}
                <span class="text-sm">Excel/PDF Export</span>
              </div>
              <div class="flex items-center gap-2">
                {#if plan.canCreateScrapers}
                  <Check class="w-4 h-4 text-green-500" />
                {:else}
                  <X class="w-4 h-4 text-red-500" />
                {/if}
                <span class="text-sm">Custom Scrapers</span>
              </div>
              <div class="flex items-center gap-2">
                {#if plan.canAccessAPI}
                  <Check class="w-4 h-4 text-green-500" />
                {:else}
                  <X class="w-4 h-4 text-red-500" />
                {/if}
                <span class="text-sm">API Access</span>
              </div>
            </div>

            <Button onclick={() => handleEdit(plan)} class="w-full" variant="outline">
              <Edit2 class="w-4 h-4 mr-2" />
              Edit Plan
            </Button>
          </Card.Content>
        </Card.Root>
      {/each}
    </div>
  {/if}
</AdminPage>

<!-- Edit Plan Dialog -->
<Dialog.Root bind:open={showEditDialog}>
  <Dialog.Content class="max-w-2xl max-h-[90vh] overflow-y-auto">
    <Dialog.Header>
      <Dialog.Title>Edit Plan: {editingPlan?.name}</Dialog.Title>
      <Dialog.Description>Update plan limits and features</Dialog.Description>
    </Dialog.Header>

    {#if editingPlan}
      <div class="grid gap-6 py-4">
        <!-- Basic Info -->
        <div class="grid grid-cols-2 gap-4">
          <div class="space-y-2">
            <Label for="price">Price ($)</Label>
            <Input id="price" type="number" bind:value={editingPlan.price} />
          </div>
          <div class="space-y-2">
            <Label for="interval">Billing Interval</Label>
            <Input id="interval" bind:value={editingPlan.interval} />
          </div>
        </div>

        <!-- Limits -->
        <div class="space-y-4">
          <h4 class="font-medium">Limits</h4>
          <div class="grid grid-cols-3 gap-4">
            <div class="space-y-2">
              <Label for="maxFavorites">Max Favorites (-1 = unlimited)</Label>
              <Input id="maxFavorites" type="number" bind:value={editingPlan.maxFavorites} />
            </div>
            <div class="space-y-2">
              <Label for="maxAlerts">Max Alerts (-1 = unlimited)</Label>
              <Input id="maxAlerts" type="number" bind:value={editingPlan.maxAlerts} />
            </div>
            <div class="space-y-2">
              <Label for="maxSavedSearches">Max Saved Searches (-1 = unlimited)</Label>
              <Input id="maxSavedSearches" type="number" bind:value={editingPlan.maxSavedSearches} />
            </div>
          </div>
        </div>

        <!-- Feature Flags -->
        <div class="space-y-4">
          <h4 class="font-medium">Features</h4>
          <div class="grid grid-cols-2 gap-4">
            <div class="flex items-center justify-between">
              <Label for="canUseAI">AI Features</Label>
              <Switch id="canUseAI" bind:checked={editingPlan.canUseAI} />
            </div>
            <div class="flex items-center justify-between">
              <Label for="canUseSMS">SMS Notifications</Label>
              <Switch id="canUseSMS" bind:checked={editingPlan.canUseSMS} />
            </div>
            <div class="flex items-center justify-between">
              <Label for="canExportCSV">CSV Export</Label>
              <Switch id="canExportCSV" bind:checked={editingPlan.canExportCSV} />
            </div>
            <div class="flex items-center justify-between">
              <Label for="canExportExcelPdf">Excel/PDF Export</Label>
              <Switch id="canExportExcelPdf" bind:checked={editingPlan.canExportExcelPdf} />
            </div>
            <div class="flex items-center justify-between">
              <Label for="canCreateScrapers">Custom Scrapers</Label>
              <Switch id="canCreateScrapers" bind:checked={editingPlan.canCreateScrapers} />
            </div>
            <div class="flex items-center justify-between">
              <Label for="canAccessAPI">API Access</Label>
              <Switch id="canAccessAPI" bind:checked={editingPlan.canAccessAPI} />
            </div>
          </div>
        </div>

        <!-- Options -->
        <div class="space-y-4">
          <h4 class="font-medium">Options</h4>
          <div class="grid grid-cols-2 gap-4">
            <div class="flex items-center justify-between">
              <Label for="isPopular">Mark as Popular</Label>
              <Switch id="isPopular" bind:checked={editingPlan.isPopular} />
            </div>
            <div class="space-y-2">
              <Label for="trialPeriodDays">Trial Period (days)</Label>
              <Input id="trialPeriodDays" type="number" bind:value={editingPlan.trialPeriodDays} />
            </div>
          </div>
        </div>
      </div>
    {/if}

    <Dialog.Footer>
      <Button variant="outline" onclick={() => showEditDialog = false}>Cancel</Button>
      <Button onclick={handleSave} disabled={saving}>
        {#if saving}
          <Loader2 class="mr-2 h-4 w-4 animate-spin" />
        {/if}
        Save Changes
      </Button>
    </Dialog.Footer>
  </Dialog.Content>
</Dialog.Root>
