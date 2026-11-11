<script lang="ts">
  import { onMount } from 'svelte';
  import { Users, Settings, TrendingUp, DollarSign, Activity, BarChart3 } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { Button } from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { apiService } from '$lib/services/apiService';
  import { AdminPage, AdminLoading, AdminError } from '$lib/components/admin/shell';

  interface SubscriptionStats {
    total: number;
    free: number;
    basic: number;
    pro: number;
    enterprise: number;
    monthlyRevenue: number;
    activeTrials: number;
    churnRate: number;
  }

  let stats = $state<SubscriptionStats>({
    total: 0,
    free: 0,
    basic: 0,
    pro: 0,
    enterprise: 0,
    monthlyRevenue: 0,
    activeTrials: 0,
    churnRate: 0
  });
  let loading = $state(true);
  let error = $state<string | null>(null);

  onMount(async () => {
    try {
      const response = await apiService.get<SubscriptionStats>('/api/admin/subscriptions/stats');
      if (response.success && response.data) {
        stats = response.data;
      }
    } catch (err) {
      error = err instanceof Error ? err.message : 'Failed to load statistics';
    } finally {
      loading = false;
    }
  });

  const formatCurrency = (amount: number) => {
    return new Intl.NumberFormat('en-US', {
      style: 'currency',
      currency: 'USD',
      maximumFractionDigits: 0
    }).format(amount);
  };
</script>

<svelte:head>
  <title>Subscription Management — SailNexus</title>
</svelte:head>

<AdminPage
  title="Subscriptions"
  description="Manage subscription plans and user subscriptions"
>
  {#if loading}
    <AdminLoading label="Loading subscription statistics…" />
  {:else if error}
    <AdminError message={error} />
  {:else}
    <!-- Statistics Overview -->
    <div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4 mb-8">
      <Card.Root>
        <Card.Content class="p-6">
          <div class="flex items-center justify-between">
            <div>
              <p class="text-sm text-muted-foreground">Total Users</p>
              <p class="text-2xl font-bold">{stats.total.toLocaleString()}</p>
            </div>
            <Users class="w-8 h-8 text-muted-foreground" />
          </div>
        </Card.Content>
      </Card.Root>

      <Card.Root>
        <Card.Content class="p-6">
          <div class="flex items-center justify-between">
            <div>
              <p class="text-sm text-muted-foreground">Monthly Revenue</p>
              <p class="text-2xl font-bold">{formatCurrency(stats.monthlyRevenue)}</p>
            </div>
            <DollarSign class="w-8 h-8 text-green-500" />
          </div>
        </Card.Content>
      </Card.Root>

      <Card.Root>
        <Card.Content class="p-6">
          <div class="flex items-center justify-between">
            <div>
              <p class="text-sm text-muted-foreground">Active Trials</p>
              <p class="text-2xl font-bold">{stats.activeTrials}</p>
            </div>
            <Activity class="w-8 h-8 text-blue-500" />
          </div>
        </Card.Content>
      </Card.Root>

      <Card.Root>
        <Card.Content class="p-6">
          <div class="flex items-center justify-between">
            <div>
              <p class="text-sm text-muted-foreground">Churn Rate</p>
              <p class="text-2xl font-bold">{stats.churnRate.toFixed(1)}%</p>
            </div>
            <TrendingUp class="w-8 h-8 text-orange-500" />
          </div>
        </Card.Content>
      </Card.Root>
    </div>

    <!-- Subscription Distribution -->
    <Card.Root class="mb-8">
      <Card.Header>
        <Card.Title class="flex items-center gap-2">
          <BarChart3 class="w-5 h-5" />
          Subscription Distribution
        </Card.Title>
      </Card.Header>
      <Card.Content>
        <div class="grid grid-cols-2 md:grid-cols-4 gap-4">
          <div class="p-4 bg-muted rounded-lg text-center">
            <Badge variant="secondary" class="mb-2">Free</Badge>
            <p class="text-2xl font-bold">{stats.free}</p>
            <p class="text-sm text-muted-foreground">
              {stats.total > 0 ? ((stats.free / stats.total) * 100).toFixed(1) : 0}%
            </p>
          </div>
          <div class="p-4 bg-blue-50 dark:bg-blue-950/30 rounded-lg text-center">
            <Badge class="bg-blue-500 mb-2">Basic</Badge>
            <p class="text-2xl font-bold">{stats.basic}</p>
            <p class="text-sm text-muted-foreground">
              {stats.total > 0 ? ((stats.basic / stats.total) * 100).toFixed(1) : 0}%
            </p>
          </div>
          <div class="p-4 bg-purple-50 dark:bg-purple-950/30 rounded-lg text-center">
            <Badge class="bg-purple-500 mb-2">Pro</Badge>
            <p class="text-2xl font-bold">{stats.pro}</p>
            <p class="text-sm text-muted-foreground">
              {stats.total > 0 ? ((stats.pro / stats.total) * 100).toFixed(1) : 0}%
            </p>
          </div>
          <div class="p-4 bg-amber-50 dark:bg-amber-950/30 rounded-lg text-center">
            <Badge class="bg-amber-500 mb-2">Enterprise</Badge>
            <p class="text-2xl font-bold">{stats.enterprise}</p>
            <p class="text-sm text-muted-foreground">
              {stats.total > 0 ? ((stats.enterprise / stats.total) * 100).toFixed(1) : 0}%
            </p>
          </div>
        </div>
      </Card.Content>
    </Card.Root>

    <!-- Management Links -->
    <div class="grid grid-cols-1 md:grid-cols-2 gap-6">
      <Card.Root>
        <Card.Header>
          <Card.Title class="flex items-center gap-2">
            <Settings class="w-5 h-5" />
            Subscription Plans
          </Card.Title>
          <Card.Description>Configure subscription plan limits, features, and pricing</Card.Description>
        </Card.Header>
        <Card.Content>
          <Button href="/admin/subscriptions/plans" class="w-full">
            Manage Plans
          </Button>
        </Card.Content>
      </Card.Root>

      <Card.Root>
        <Card.Header>
          <Card.Title class="flex items-center gap-2">
            <Users class="w-5 h-5" />
            User Subscriptions
          </Card.Title>
          <Card.Description>View and manage individual user subscription status</Card.Description>
        </Card.Header>
        <Card.Content>
          <Button href="/admin/subscriptions/users" class="w-full">
            Manage Users
          </Button>
        </Card.Content>
      </Card.Root>
    </div>
  {/if}
</AdminPage>
