<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import {
    User,
    Settings,
    Heart,
    BarChart3,
    LogOut,
    Crown,
    Bell,
    CreditCard,
    TrendingUp,
    TrendingDown,
    BookOpen
  } from '@lucide/svelte';
  import NotificationDropdown from './NotificationDropdown.svelte';
  import { authStore } from '../../stores/authStore.svelte';
  import { goto } from '$app/navigation';
  import { apiService } from '../../services/apiService';
  import { onMount } from 'svelte';
  
  // Real-time data states
  let userStats = $state({
    favoriteBoats: 0,
    totalSearches: 0, 
    priceAlerts: 0,
    unreadNotifications: 0
  });
  
  let loading = $state(true);
  let lastUpdate = $state<Date | null>(null);

  let menuOpen = $state(false);
  let menuButton: HTMLButtonElement;
  let menuPanel = $state<HTMLDivElement>();

  let buttonClasses = $derived.by(() => {
    const baseClasses = "inline-flex items-center justify-center whitespace-nowrap rounded-md text-sm font-medium ring-offset-background transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 disabled:pointer-events-none disabled:opacity-50 hover:bg-accent hover:text-accent-foreground h-9 w-9 p-0 cursor-pointer";
    const activeClasses = menuOpen ? "bg-accent text-accent-foreground" : "";
    return `${baseClasses} ${activeClasses}`.trim();
  });

  $effect(() => {
    function handleClickOutside(event: MouseEvent) {
      if (menuOpen && menuPanel && !menuPanel.contains(event.target as Node) && !menuButton.contains(event.target as Node)) {
        menuOpen = false;
      }
    }

    document.addEventListener('click', handleClickOutside);
    return () => document.removeEventListener('click', handleClickOutside);
  });

  function toggleMenu() {
    menuOpen = !menuOpen;
  }

  function handleLogout() {
    authStore.logout();
    menuOpen = false;
  }

  function navigateTo(route: string) {
    goto(route);
    menuOpen = false;
  }


  function getSubscriptionBadge(plan?: string): { Icon: typeof Crown | typeof User; color: string; label: string } {
    // Check if user has admin role - admins get special badge regardless of subscription
    const userRoles = authStore.user?.roles || [];
    const isAdmin = userRoles.includes('Admin') || userRoles.includes('SuperAdmin');

    if (isAdmin) {
      return { Icon: Crown, color: 'text-red-600', label: 'Admin' };
    }

    // Map subscription plans to badges (backend uses: free, basic, pro, enterprise, admin)
    switch (plan?.toLowerCase()) {
      case 'admin':
        return { Icon: Crown, color: 'text-red-600', label: 'Admin' };
      case 'enterprise':
        return { Icon: Crown, color: 'text-purple-600', label: 'Enterprise' };
      case 'pro':
        return { Icon: Crown, color: 'text-yellow-600', label: 'Pro' };
      case 'basic':
        return { Icon: Crown, color: 'text-blue-600', label: 'Basic' };
      default:
        return { Icon: User, color: 'text-aqua-600', label: 'Free' };
    }
  }

  // Helper to check if user should see upgrade prompt
  function shouldShowUpgradePrompt(): boolean {
    // Admins never see upgrade prompt
    if (authStore.isAdmin()) return false;
    // Check subscription plan - admin plan also means no upgrade needed
    const plan = authStore.user?.subscription?.plan?.toLowerCase();
    if (plan === 'admin') return false;
    // Only show for free tier users
    return !plan || plan === 'free';
  }

  // Helper to check if user has a paid subscription (not free, or is admin)
  function hasPaidSubscriptionOrAdmin(): boolean {
    if (authStore.isAdmin()) return true;
    const plan = authStore.user?.subscription?.plan?.toLowerCase();
    // admin plan also counts as paid/premium
    return !!plan && plan !== 'free';
  }

  let subscription = $derived(getSubscriptionBadge(authStore.user?.subscription?.plan));

  let userInitial = $derived.by(() => {
    const firstName = authStore.user?.firstName || '';
    const lastName = authStore.user?.lastName || '';
    if (!firstName && !lastName) return 'U';
    return firstName.trim().charAt(0).toUpperCase() || lastName.trim().charAt(0).toUpperCase() || 'U';
  });
  
  // Auto-refresh data every 30 seconds
  let refreshInterval: ReturnType<typeof setInterval>;
  
  onMount(() => {
    loadUserStats();
    refreshInterval = setInterval(loadUserStats, 30000);
    
    return () => {
      if (refreshInterval) clearInterval(refreshInterval);
    };
  });
  
  async function loadUserStats() {
    if (!authStore.isAuthenticated) return;
    
    try {
      // Fetch all user data in parallel
      const [favoritesResponse, alertsResponse, savedSearchesResponse] = await Promise.allSettled([
        apiService.getFavorites(1, 1),
        apiService.getAlertSubscriptions(),
        apiService.getSavedSearches()
      ]);

      // Update stats based on successful responses
      if (favoritesResponse.status === 'fulfilled' && favoritesResponse.value.success) {
        userStats.favoriteBoats = favoritesResponse.value.data?.totalCount || 0;
      }

      if (alertsResponse.status === 'fulfilled' && alertsResponse.value.success) {
        userStats.priceAlerts = alertsResponse.value.data?.totalCount ?? alertsResponse.value.data?.items?.length ?? 0;
      }

      if (savedSearchesResponse.status === 'fulfilled' && savedSearchesResponse.value.success) {
        userStats.totalSearches = savedSearchesResponse.value.data?.totalCount ?? savedSearchesResponse.value.data?.items?.length ?? 0;
      }
      
      lastUpdate = new Date();
    } catch (error) {
      logger.error('Failed to load user stats:', error);
    } finally {
      loading = false;
    }
  }
</script>

<div class="relative" data-testid="user-menu">
  <!-- Menu Button -->
  <button type="button"
    bind:this={menuButton}
    onclick={toggleMenu}
    class={buttonClasses}
    data-testid="header-user-menu-button"
    aria-label="User menu"
    aria-haspopup="menu"
    aria-expanded={menuOpen}
  >
    <!-- Avatar -->
    <div class="relative cursor-pointer" data-testid="user-avatar">
      {#if authStore.user?.avatar}
        <img
          src={authStore.user.avatar}
          alt="Profile"
          class="w-8 h-8 rounded-full object-cover cursor-pointer"
        />
      {:else}
        <div class="w-8 h-8 rounded-full bg-gradient-to-br from-cyan-500 to-ocean-600 dark:from-cyan-400 dark:to-ocean-500 flex items-center justify-center text-white text-sm font-bold cursor-pointer">
          {userInitial}
        </div>
      {/if}

      <!-- Subscription Badge - show for paid plans OR admins -->
      {#if hasPaidSubscriptionOrAdmin()}
        <div class="absolute -top-1 -right-1 w-3 h-3 rounded-full bg-card dark:bg-neutral-800 flex items-center justify-center shadow-sm cursor-pointer">
          <subscription.Icon class="w-2 h-2 {subscription.color}" />
        </div>
      {/if}
    </div>

    <!-- Remove desktop user info to make it a simple icon button -->
  </button>

  <!-- Dropdown Menu -->
  {#if menuOpen}
    <div 
      bind:this={menuPanel}
      class="absolute right-0 mt-2 w-80 bg-card dark:bg-neutral-950 border border-border shadow-lg rounded-lg py-2 z-[var(--z-dropdown)] animate-scale-in pointer-events-auto"
      data-testid="user-dropdown"
    >
      <!-- User Info Header -->
      <div class="px-4 py-3 border-b border-border">
        <div class="flex items-center space-x-3">
          {#if authStore.user?.avatar}
            <img
              src={authStore.user.avatar}
              alt="Profile"
              class="w-10 h-10 rounded-full object-cover"
            />
          {:else}
            <div class="w-10 h-10 rounded-full bg-gradient-to-br from-cyan-500 to-ocean-600 dark:from-cyan-400 dark:to-ocean-500 flex items-center justify-center text-white text-base font-bold">
              {userInitial}
            </div>
          {/if}

          <div class="flex-1">
            <h3 class="font-semibold text-foreground" data-testid="user-name">
              {authStore.user?.firstName} {authStore.user?.lastName}
            </h3>
            <p class="text-sm text-muted-foreground">{authStore.user?.email}</p>
            <div class="flex items-center space-x-1 mt-1">
              <subscription.Icon class="w-3 h-3 {subscription.color}" />
              <span class="text-xs {subscription.color} font-medium">{subscription.label} Plan</span>
            </div>
          </div>
        </div>

        <!-- Quick Stats -->
        <!-- Real-time Stats -->
        <div class="grid grid-cols-3 gap-2 mt-3 pt-3 border-t border-border">
          <div 
            class="text-center group cursor-pointer" 
            onclick={() => navigateTo('/app/favorites')}
            onkeydown={(e) => {
              if (e.key === 'Enter' || e.key === ' ') {
                e.preventDefault();
                navigateTo('/app/favorites');
              }
            }}
            role="button"
            tabindex="0"
            aria-label="View favorites"
          >
            <div class="flex items-center justify-center space-x-1">
              {#if loading}
                <div class="animate-pulse bg-muted rounded w-6 h-5"></div>
              {:else}
                <div class="text-lg font-bold text-red-500 group-hover:text-red-600 transition-colors">
                  {userStats.favoriteBoats}
                </div>
                {#if userStats.favoriteBoats > (authStore.user?.stats?.favoriteBoats || 0)}
                  <TrendingUp class="w-3 h-3 text-green-500" aria-hidden="true" />
                {:else if userStats.favoriteBoats < (authStore.user?.stats?.favoriteBoats || 0)}
                  <TrendingDown class="w-3 h-3 text-red-500" aria-hidden="true" />
                {/if}
              {/if}
            </div>
            <div class="text-xs text-muted-foreground group-hover:text-foreground transition-colors">Favorites</div>
          </div>
          
          <div 
            class="text-center group cursor-pointer" 
            onclick={() => navigateTo('/app/dashboard')}
            onkeydown={(e) => {
              if (e.key === 'Enter' || e.key === ' ') {
                e.preventDefault();
                navigateTo('/app/dashboard');
              }
            }}
            role="button"
            tabindex="0"
            aria-label="View dashboard"
          >
            <div class="flex items-center justify-center space-x-1">
              {#if loading}
                <div class="animate-pulse bg-muted rounded w-6 h-5"></div>
              {:else}
                <div class="text-lg font-bold text-blue-500 group-hover:text-blue-600 transition-colors">
                  {userStats.totalSearches}
                </div>
              {/if}
            </div>
            <div class="text-xs text-muted-foreground group-hover:text-foreground transition-colors">Searches</div>
          </div>
          
          <div 
            class="text-center group cursor-pointer" 
            onclick={() => navigateTo('/app/alerts')}
            onkeydown={(e) => {
              if (e.key === 'Enter' || e.key === ' ') {
                e.preventDefault();
                navigateTo('/app/alerts');
              }
            }}
            role="button"
            tabindex="0"
            aria-label="View alerts"
          >
            <div class="flex items-center justify-center space-x-1">
              {#if loading}
                <div class="animate-pulse bg-muted rounded w-6 h-5"></div>
              {:else}
                <div class="text-lg font-bold text-amber-500 group-hover:text-amber-600 transition-colors">
                  {userStats.priceAlerts}
                </div>
                {#if userStats.priceAlerts > (authStore.user?.stats?.priceAlerts || 0)}
                  <TrendingUp class="w-3 h-3 text-green-500" aria-hidden="true" />
                {:else if userStats.priceAlerts < (authStore.user?.stats?.priceAlerts || 0)}
                  <TrendingDown class="w-3 h-3 text-red-500" aria-hidden="true" />
                {/if}
              {/if}
            </div>
            <div class="text-xs text-muted-foreground group-hover:text-foreground transition-colors">Alerts</div>
          </div>
        </div>
        
        <!-- Last Updated Indicator -->
        {#if lastUpdate && !loading}
          <div class="text-center mt-2">
            <div class="text-xs text-muted-foreground">
              Updated {lastUpdate.toLocaleTimeString()}
            </div>
          </div>
        {/if}
      </div>

      <!-- Menu Items -->
      <div class="py-1">
        <!-- Dashboard -->
        <button type="button"
          onclick={() => navigateTo('/app/dashboard')}
          class="relative flex cursor-default select-none items-center rounded-sm px-2 py-1.5 text-sm outline-none transition-colors focus:bg-accent focus:text-accent-foreground data-[disabled]:pointer-events-none data-[disabled]:opacity-50 hover:bg-accent w-full"
        >
          <BarChart3 class="w-4 h-4 mr-2" />
          <span>Dashboard</span>
        </button>

        <!-- Favorites -->
        <button type="button"
          onclick={() => navigateTo('/app/favorites')}
          class="relative flex cursor-default select-none items-center rounded-sm px-2 py-1.5 text-sm outline-none transition-colors focus:bg-accent focus:text-accent-foreground data-[disabled]:pointer-events-none data-[disabled]:opacity-50 hover:bg-accent w-full"
        >
          <Heart class="w-4 h-4 mr-2 text-red-500" />
          <span>Favorites</span>
          {#if loading}
            <div class="ml-auto animate-pulse bg-muted rounded w-6 h-4"></div>
          {:else if userStats.favoriteBoats > 0}
            <span class="ml-auto text-xs bg-red-100 dark:bg-red-900/30 text-red-800 dark:text-red-200 px-1.5 py-0.5 rounded-full font-semibold">
              {userStats.favoriteBoats}
            </span>
          {/if}
        </button>

        <button type="button"
          onclick={() => navigateTo('/app/notifications')}
          class="relative flex cursor-default select-none items-center rounded-sm px-2 py-1.5 text-sm outline-none transition-colors focus:bg-accent focus:text-accent-foreground data-[disabled]:pointer-events-none data-[disabled]:opacity-50 hover:bg-accent w-full"
        >
          <Bell class="w-4 h-4 mr-2" />
          <span>Notifications</span>
          {#if loading}
            <div class="ml-auto animate-pulse bg-muted rounded w-4 h-4"></div>
          {:else if userStats.unreadNotifications > 0}
            <span class="ml-auto text-xs bg-blue-100 dark:bg-blue-900/30 text-blue-800 dark:text-blue-200 px-1.5 py-0.5 rounded-full font-semibold">
              {userStats.unreadNotifications}
            </span>
          {/if}
        </button>

        <!-- Subscription: show upgrade for free users (not admins), billing for paid users -->
        {#if shouldShowUpgradePrompt()}
          <button type="button"
            onclick={() => navigateTo('/pricing')}
            class="relative flex cursor-default select-none items-center rounded-sm px-2 py-1.5 text-sm outline-none transition-colors focus:bg-accent focus:text-accent-foreground data-[disabled]:pointer-events-none data-[disabled]:opacity-50 hover:bg-accent w-full"
          >
            <Crown class="w-4 h-4 mr-2 text-yellow-500" />
            <span>Upgrade to Pro</span>
          </button>
        {:else if hasPaidSubscriptionOrAdmin() && !authStore.isAdmin()}
          <!-- Billing - show for paid subscribers but not admins -->
          <button type="button"
            onclick={() => navigateTo('/app/billing')}
            class="relative flex cursor-default select-none items-center rounded-sm px-2 py-1.5 text-sm outline-none transition-colors focus:bg-accent focus:text-accent-foreground data-[disabled]:pointer-events-none data-[disabled]:opacity-50 hover:bg-accent w-full"
          >
            <CreditCard class="w-4 h-4 mr-2" />
            <span>Billing</span>
          </button>
        {/if}

        <!-- Sailing Atlas -->
        <button type="button"
          onclick={() => navigateTo('/app/atlas')}
          class="relative flex cursor-default select-none items-center rounded-sm px-2 py-1.5 text-sm outline-none transition-colors focus:bg-accent focus:text-accent-foreground data-[disabled]:pointer-events-none data-[disabled]:opacity-50 hover:bg-accent w-full"
          data-testid="menu-atlas"
        >
          <BookOpen class="w-4 h-4 mr-2" />
          <span>Sailing Atlas</span>
        </button>

        <!-- Settings -->
        <button type="button"
          onclick={() => navigateTo('/app/settings')}
          class="relative flex cursor-default select-none items-center rounded-sm px-2 py-1.5 text-sm outline-none transition-colors focus:bg-accent focus:text-accent-foreground data-[disabled]:pointer-events-none data-[disabled]:opacity-50 hover:bg-accent w-full"
          data-testid="menu-settings"
        >
          <Settings class="w-4 h-4 mr-2" />
          <span>Settings</span>
        </button>
      </div>

      <!-- Logout -->
      <div class="border-t border-border pt-1">
        <button type="button"
          onclick={handleLogout}
          class="relative flex cursor-default select-none items-center rounded-sm px-2 py-1.5 text-sm outline-none transition-colors focus:bg-accent focus:text-accent-foreground data-[disabled]:pointer-events-none data-[disabled]:opacity-50 hover:bg-accent w-full text-red-600 dark:text-red-400"
          data-testid="menu-logout"
        >
          <LogOut class="w-4 h-4 mr-2" />
          <span>Sign Out</span>
        </button>
      </div>
    </div>
  {/if}
</div>

<style>
  .animate-scale-in {
    animation: scaleIn 0.15s ease-out;
  }

  @keyframes scaleIn {
    from {
      transform: scale(0.95);
      opacity: 0;
    }
    to {
      transform: scale(1);
      opacity: 1;
    }
  }
</style>
