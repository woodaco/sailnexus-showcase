<script lang="ts">
  import { onMount } from 'svelte';
  import {
    Users,
    Search,
    RefreshCw,
    Edit2,
    Crown,
    Zap,
    Rocket,
    AlertCircle,
    Loader2
  } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { Button } from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { Input } from '$lib/components/ui/input';
  import { Label } from '$lib/components/ui/label';
  import * as Dialog from '$lib/components/ui/dialog';
  import * as Table from '$lib/components/ui/table';
  import * as Select from '$lib/components/ui/select';
  import { apiService } from '$lib/services/apiService';
  import { notifications } from '$lib/stores/toastStore.svelte';
  import { AdminPage, AdminLoading } from '$lib/components/admin/shell';

  interface UserSubscription {
    userId: string;
    email: string;
    displayName: string;
    planId: string;
    status: string;
    startDate: string;
    endDate?: string;
    /** S12: 'stripe' (paid), 'admin_grant' (complimentary), or null (Free, no row). */
    source?: string | null;
    favoritesUsed: number;
    alertsUsed: number;
    savedSearchesUsed: number;
  }

  let users = $state<UserSubscription[]>([]);
  let filteredUsers = $state<UserSubscription[]>([]);
  let loading = $state(true);
  let searchQuery = $state('');
  let filterPlan = $state('all');
  let filterStatus = $state('all');
  let editingUser = $state<UserSubscription | null>(null);
  let showEditDialog = $state(false);
  let saving = $state(false);
  let newPlanId = $state('');

  onMount(async () => {
    await loadUsers();
  });

  async function loadUsers() {
    loading = true;
    try {
      const result = await apiService.getPaged<UserSubscription>(
        '/api/admin/subscriptions/users',
        { pageSize: 500 }
      );
      users = result.items ?? [];
      applyFilters();
    } catch (err) {
      notifications.add({
        type: 'error',
        title: 'Error',
        message: 'Failed to load user subscriptions',
        duration: 5000
      });
    } finally {
      loading = false;
    }
  }

  function applyFilters() {
    filteredUsers = users.filter(user => {
      const matchesSearch = !searchQuery ||
        user.email.toLowerCase().includes(searchQuery.toLowerCase()) ||
        user.displayName.toLowerCase().includes(searchQuery.toLowerCase());
      const matchesPlan = filterPlan === 'all' || user.planId === filterPlan;
      const matchesStatus = filterStatus === 'all' || user.status === filterStatus;
      return matchesSearch && matchesPlan && matchesStatus;
    });
  }

  $effect(() => {
    applyFilters();
  });

  function handleEdit(user: UserSubscription) {
    editingUser = { ...user };
    newPlanId = user.planId;
    showEditDialog = true;
  }

  async function handleUpdatePlan() {
    if (!editingUser || !newPlanId) return;

    saving = true;
    try {
      const response = await apiService.put(`/api/admin/subscriptions/users/${editingUser.userId}/plan`, {
        planId: newPlanId
      });
      if (response.success) {
        notifications.add({
          type: 'success',
          title: 'Success',
          message: response.message || `User plan updated to ${newPlanId}`,
          duration: 3000
        });
        showEditDialog = false;
        await loadUsers();
      } else {
        notifications.add({
          type: 'error',
          title: 'Error',
          message: response.error || 'Failed to update user plan',
          duration: 5000
        });
      }
    } catch (err) {
      notifications.add({
        type: 'error',
        title: 'Error',
        message: 'Failed to update user plan',
        duration: 5000
      });
    } finally {
      saving = false;
    }
  }

  function getPlanBadge(planId: string) {
    switch (planId) {
      case 'basic':
        return { class: 'bg-blue-500', icon: Crown };
      case 'pro':
        return { class: 'bg-purple-500', icon: Zap };
      case 'enterprise':
        return { class: 'bg-amber-500', icon: Rocket };
      default:
        return { class: 'bg-gray-500', icon: null };
    }
  }

  function getStatusBadge(status: string) {
    switch (status) {
      case 'active':
        return 'bg-green-500';
      case 'trialing':
        return 'bg-blue-500';
      case 'canceled':
        return 'bg-red-500';
      case 'past_due':
        return 'bg-orange-500';
      default:
        return 'bg-gray-500';
    }
  }

  const formatDate = (date: string) => {
    return new Date(date).toLocaleDateString('en-US', {
      year: 'numeric',
      month: 'short',
      day: 'numeric'
    });
  };
</script>

<svelte:head>
  <title>User Subscriptions — SailNexus</title>
</svelte:head>

<AdminPage
  title="User subscriptions"
  description="View and manage user subscription status"
  breadcrumbs={[{ label: 'Subscriptions', href: '/admin/subscriptions' }, { label: 'Users' }]}
>
  {#snippet actions()}
    <Button onclick={loadUsers} variant="outline" disabled={loading}>
      <RefreshCw class="w-4 h-4 sm:mr-2 {loading ? 'animate-spin' : ''}" />
      <span class="hidden sm:inline">Refresh</span>
    </Button>
    <Button href="/admin/subscriptions" variant="outline">Back</Button>
  {/snippet}

  <!-- Filters -->
  <Card.Root class="mb-6">
    <Card.Content class="p-4">
      <div class="flex flex-wrap gap-4 items-end">
        <div class="flex-1 min-w-[200px]">
          <Label for="search">Search</Label>
          <div class="relative">
            <Search class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground" />
            <Input
              id="search"
              placeholder="Search by email or name..."
              bind:value={searchQuery}
              class="pl-10"
            />
          </div>
        </div>
        <div class="w-[150px]">
          <Label for="filterPlan">Plan</Label>
          <Select.Root type="single" bind:value={filterPlan}>
            <Select.Trigger>
              <span>{filterPlan === 'all' ? 'All Plans' : filterPlan}</span>
            </Select.Trigger>
            <Select.Content>
              <Select.Item value="all">All Plans</Select.Item>
              <Select.Item value="free">Free</Select.Item>
              <Select.Item value="basic">Basic</Select.Item>
              <Select.Item value="pro">Pro</Select.Item>
              <Select.Item value="enterprise">Enterprise</Select.Item>
            </Select.Content>
          </Select.Root>
        </div>
        <div class="w-[150px]">
          <Label for="filterStatus">Status</Label>
          <Select.Root type="single" bind:value={filterStatus}>
            <Select.Trigger>
              <span>{filterStatus === 'all' ? 'All Statuses' : filterStatus}</span>
            </Select.Trigger>
            <Select.Content>
              <Select.Item value="all">All Statuses</Select.Item>
              <Select.Item value="active">Active</Select.Item>
              <Select.Item value="trialing">Trialing</Select.Item>
              <Select.Item value="canceled">Canceled</Select.Item>
              <Select.Item value="past_due">Past Due</Select.Item>
            </Select.Content>
          </Select.Root>
        </div>
      </div>
    </Card.Content>
  </Card.Root>

  <!-- Users Table -->
  {#if loading}
    <AdminLoading label="Loading user subscriptions…" />
  {:else if filteredUsers.length === 0}
    <Card.Root>
      <Card.Content class="p-12 text-center">
        <AlertCircle class="w-12 h-12 mx-auto mb-4 text-muted-foreground" />
        <p class="text-muted-foreground">No users found matching your filters</p>
      </Card.Content>
    </Card.Root>
  {:else}
    <Card.Root>
      <Table.Root>
        <Table.Header>
          <Table.Row>
            <Table.Head>User</Table.Head>
            <Table.Head>Plan</Table.Head>
            <Table.Head>Status</Table.Head>
            <Table.Head>Start Date</Table.Head>
            <Table.Head>Usage</Table.Head>
            <Table.Head class="text-right">Actions</Table.Head>
          </Table.Row>
        </Table.Header>
        <Table.Body>
          {#each filteredUsers as user}
            {@const planBadge = getPlanBadge(user.planId)}
            <Table.Row>
              <Table.Cell>
                <div>
                  <p class="font-medium">{user.displayName}</p>
                  <p class="text-sm text-muted-foreground">{user.email}</p>
                </div>
              </Table.Cell>
              <Table.Cell>
                <Badge class={planBadge.class}>
                  {#if planBadge.icon}
                    {@const PlanIcon = planBadge.icon}
                    <PlanIcon class="w-3 h-3 mr-1" />
                  {/if}
                  {user.planId}
                </Badge>
                {#if user.source === 'admin_grant'}
                  <Badge variant="outline" class="ml-1" data-testid="complimentary-badge">Complimentary</Badge>
                {/if}
              </Table.Cell>
              <Table.Cell>
                <Badge class={getStatusBadge(user.status)}>
                  {user.status}
                </Badge>
              </Table.Cell>
              <Table.Cell>
                {formatDate(user.startDate)}
              </Table.Cell>
              <Table.Cell>
                <div class="text-sm space-y-1">
                  <div>Favorites: {user.favoritesUsed}</div>
                  <div>Alerts: {user.alertsUsed}</div>
                  <div>Searches: {user.savedSearchesUsed}</div>
                </div>
              </Table.Cell>
              <Table.Cell class="text-right">
                <Button onclick={() => handleEdit(user)} size="sm" variant="outline">
                  <Edit2 class="w-4 h-4" />
                </Button>
              </Table.Cell>
            </Table.Row>
          {/each}
        </Table.Body>
      </Table.Root>
    </Card.Root>
  {/if}
</AdminPage>

<!-- Edit User Plan Dialog -->
<Dialog.Root bind:open={showEditDialog}>
  <Dialog.Content>
    <Dialog.Header>
      <Dialog.Title>Change User Plan</Dialog.Title>
      <Dialog.Description>
        Grant, change or end a complimentary plan for {editingUser?.displayName}. Nothing is billed, and the change is recorded in the audit log.
      </Dialog.Description>
    </Dialog.Header>

    {#if editingUser}
      <div class="py-4 space-y-4">
        <div>
          <p class="text-sm text-muted-foreground">Email</p>
          <p class="font-medium">{editingUser.email}</p>
        </div>
        <div>
          <p class="text-sm text-muted-foreground mb-2">Current Plan</p>
          <Badge class={getPlanBadge(editingUser.planId).class}>
            {editingUser.planId}
          </Badge>
        </div>
        {#if editingUser.source === 'stripe' && ['active', 'trialing', 'past_due', 'unpaid'].includes(editingUser.status)}
          <p class="text-sm rounded-md border border-amber-500/50 bg-amber-500/10 p-3" data-testid="paid-subscription-note">
            This user pays through Stripe. A complimentary plan cannot replace a paid subscription:
            change or cancel it in the Stripe dashboard first.
          </p>
        {/if}
        <div class="space-y-2">
          <Label for="newPlan">New Plan</Label>
          <Select.Root type="single" bind:value={newPlanId}>
            <Select.Trigger>
              <span>{newPlanId || 'Select a plan'}</span>
            </Select.Trigger>
            <Select.Content>
              <Select.Item value="free">Free (ends a complimentary plan)</Select.Item>
              <Select.Item value="basic">Basic</Select.Item>
              <Select.Item value="pro">Pro</Select.Item>
              <Select.Item value="enterprise">Enterprise</Select.Item>
            </Select.Content>
          </Select.Root>
        </div>
      </div>
    {/if}

    <Dialog.Footer>
      <Button variant="outline" onclick={() => showEditDialog = false}>Cancel</Button>
      <Button onclick={handleUpdatePlan} disabled={saving || newPlanId === editingUser?.planId}>
        {#if saving}
          <Loader2 class="mr-2 h-4 w-4 animate-spin" />
        {/if}
        Update Plan
      </Button>
    </Dialog.Footer>
  </Dialog.Content>
</Dialog.Root>
