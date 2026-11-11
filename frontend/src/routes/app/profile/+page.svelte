<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { profileStore } from '$lib/stores/profileStore.svelte';
  import { authService } from '$lib/services/authService';
  import { apiService } from '$lib/services/apiService';
  import { notifications } from '$lib/stores/toastStore.svelte';
  import { showConfirm } from '$lib/stores/confirmDialog.svelte';
  import {
    User,
    Save,
    Camera,
    Activity,
    Shield,
    ShieldCheck,
    ShieldX,
    Link2,
    ExternalLink
  } from '@lucide/svelte';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
  import Card from '$lib/components/ui/Card.svelte';
  import Button from '$lib/components/ui/Button.svelte';
  import Input from '$lib/components/ui/Input.svelte';
  import Select from '$lib/components/ui/Select.svelte';
  import Textarea from '$lib/components/ui/Textarea.svelte';
  import Checkbox from '$lib/components/ui/Checkbox.svelte';

  // Profile data
  let profileData = $state({
    firstName: '',
    lastName: '',
    email: '',
    phone: '',
    location: '',
    bio: '',
    boatingExperience: undefined as 'beginner' | 'intermediate' | 'advanced' | 'professional' | undefined,
    preferredBoatTypes: [] as string[],
    sailingCertifications: [] as string[]
  });

  let isEditing = $state(false);
  let isSaving = $state(false);
  let avatarPreview = $state<string>('');

  // MFA status
  let mfaEnabled = $state<boolean | null>(null);
  let mfaLoading = $state(false);

  // Connected accounts
  let connectedAccounts = $state<Array<{ provider: string; isConnected: boolean; email?: string }>>([]);
  let connectedAccountsLoading = $state(false);

  const user = $derived(authStore.user);

  const displayName = $derived.by(() => {
    if (profileData.firstName && profileData.lastName) {
      return `${profileData.firstName} ${profileData.lastName}`;
    }
    if (profileData.firstName) {
      return profileData.firstName;
    }
    if (profileData.lastName) {
      return profileData.lastName;
    }
    if (profileData.email) {
      return profileData.email.split('@')[0];
    }
    return 'Your Profile';
  });

  // Initialize profile data
  $effect(() => {
    if (user) {
      profileData = {
        firstName: user?.firstName || '',
        lastName: user?.lastName || '',
        email: user?.email || '',
        phone: user?.phone || '',
        location: user?.location || '',
        bio: user?.bio || '',
        boatingExperience: user?.boatingExperience || undefined,
        preferredBoatTypes: user?.preferredBoatTypes || [],
        sailingCertifications: user?.sailingCertifications || []
      };
    }
  });

  // Load MFA status
  $effect(() => {
    if (user) {
      loadMfaStatus();
      loadConnectedAccounts();
    }
  });

  async function loadMfaStatus() {
    mfaLoading = true;
    try {
      const result = await authService.getMfaStatus();
      if (result.success && result.data) {
        mfaEnabled = result.data.isEnabled ?? false;
      } else {
        mfaEnabled = false;
      }
    } catch (error) {
      logger.error('Failed to load MFA status:', error);
      mfaEnabled = false;
    } finally {
      mfaLoading = false;
    }
  }

  async function loadConnectedAccounts() {
    connectedAccountsLoading = true;
    try {
      const result = await apiService.get<Array<{ provider: string; isConnected: boolean; email?: string }>>('/api/auth/connected-accounts');
      const fetched = result.success && Array.isArray(result.data) ? result.data : [];
      // Always surface a Google row, even when the user has no linked
      // external logins — the panel's job is to expose the "Connect Google"
      // affordance, so without a placeholder the entire control disappears
      // for any user who hasn't OAuth-linked yet.
      const hasGoogle = fetched.some((a) => (a.provider || '').toLowerCase() === 'google');
      connectedAccounts = hasGoogle
        ? fetched
        : [...fetched, { provider: 'Google', isConnected: false }];
    } catch (error) {
      logger.error('Failed to load connected accounts:', error);
      connectedAccounts = [{ provider: 'Google', isConnected: false }];
    } finally {
      connectedAccountsLoading = false;
    }
  }

  async function handleSaveProfile() {
    if (!isEditing) {
      isEditing = true;
      return;
    }

    isSaving = true;
    try {
      const updates = {
        firstName: profileData.firstName,
        lastName: profileData.lastName,
        phone: profileData.phone,
        location: profileData.location,
        bio: profileData.bio,
        boatingExperience: profileData.boatingExperience,
        preferredBoatTypes: profileData.preferredBoatTypes,
        sailingCertifications: profileData.sailingCertifications,
        // Only send a new avatar when the user picked one this session (a data: URI).
        ...(avatarPreview ? { avatar: avatarPreview } : {})
      };

      const result = await profileStore.updateProfile(updates);

      if (result.success) {
        isEditing = false;
        // The persisted avatar URL is now in user.avatar; drop the local preview.
        avatarPreview = '';
        // profileStore.updateProfile already sends a success notification,
        // so we don't add a duplicate one here.
      }
    } catch (error) {
      logger.error('Failed to update profile:', error);
      notifications.add({
        type: 'error',
        title: 'Update Failed',
        message: 'Unable to update your profile. Please try again.',
        duration: 5000
      });
    } finally {
      isSaving = false;
    }
  }

  function handleCancel() {
    isEditing = false;
    if (user) {
      profileData = {
        firstName: user?.firstName || '',
        lastName: user?.lastName || '',
        email: user?.email || '',
        phone: user?.phone || '',
        location: user?.location || '',
        bio: user?.bio || '',
        boatingExperience: user?.boatingExperience || undefined,
        preferredBoatTypes: user?.preferredBoatTypes || [],
        sailingCertifications: user?.sailingCertifications || []
      };
    }
    avatarPreview = '';
  }

  function handleAvatarSelect(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;
    if (!file.type.startsWith('image/')) {
      notifications.add({ type: 'error', title: 'Invalid file', message: 'Please choose an image file.', duration: 4000 });
      return;
    }
    if (file.size > 5 * 1024 * 1024) {
      notifications.add({ type: 'error', title: 'Image too large', message: 'Please choose an image under 5 MB.', duration: 4000 });
      return;
    }
    const reader = new FileReader();
    reader.onload = () => {
      avatarPreview = typeof reader.result === 'string' ? reader.result : '';
    };
    reader.readAsDataURL(file);
  }

  async function handleConnectAccount(account: { provider: string; isConnected: boolean; email?: string }) {
    const slug = account.provider.toLowerCase();
    if (account.isConnected) {
      const ok = await showConfirm({
        title: `Unlink ${account.provider}?`,
        message: `Unlink your ${account.provider} account? You'll need a password or another provider to sign in next time.`,
        confirmLabel: 'Unlink',
        variant: 'destructive'
      });
      if (!ok) return;
      try {
        await apiService.delete(`/api/auth/oauth/${slug}/unlink`);
        notifications.add({ type: 'success', title: 'Disconnected', message: `${account.provider} account disconnected.`, duration: 3000 });
        await loadConnectedAccounts();
      } catch (error) {
        logger.error('Failed to unlink account:', error);
        notifications.add({ type: 'error', title: 'Disconnect failed', message: `Unable to disconnect ${account.provider}.`, duration: 4000 });
      }
      return;
    }
    // Full-page redirect (not a fetch) so the auth cookie rides along to the
    // OAuth link challenge — the same proven flow used in Settings.
    window.location.href = `/api/auth/oauth/${slug}/link-challenge?returnTo=/app/profile`;
  }

  const experienceLevels = [
    { value: '', label: 'Select experience level' },
    { value: 'Beginner', label: 'Beginner' },
    { value: 'Intermediate', label: 'Intermediate' },
    { value: 'Advanced', label: 'Advanced' },
    { value: 'Professional', label: 'Professional' }
  ];

  const boatTypes = [
    'Sailboat',
    'Cruising',
    'Racing',
    'Blue Water',
    'Coastal',
    'Daysailer',
    'Catamaran',
    'Trimaran'
  ];

  const certifications = [
    'ASA Basic Keelboat',
    'ASA Bareboat Charter',
    'RYA Day Skipper',
    'RYA Yachtmaster',
    'US Coast Guard Captain',
    'Other'
  ];
</script>

<svelte:head>
  <title>Profile — SailNexus</title>
</svelte:head>

<div class="max-w-4xl mx-auto px-4 sm:px-6 lg:px-8 py-8" data-testid="profile-page">
  <!-- Header -->
  <div class="flex flex-col sm:flex-row sm:items-center justify-between mb-8">
    <h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font mb-4 sm:mb-0">My Profile</h1>

    <div class="flex items-center space-x-4 w-full sm:w-auto">
      {#if isEditing}
        <Button
          onclick={handleCancel}
          variant="ghost"
          disabled={isSaving}
          fullWidth
          data-testid="cancel-edit-btn"
        >
          Cancel
        </Button>
      {/if}

      <Button
        onclick={handleSaveProfile}
        disabled={isSaving}
        loading={isSaving}
        loadingText={isEditing ? 'Saving...' : ''}
        variant="primary"
        icon={isEditing ? Save : undefined}
        iconPosition="left"
        fullWidth
        class="active:scale-[0.97] transition-transform duration-150"
        data-testid={isEditing ? 'save-profile-btn' : 'edit-profile-btn'}
      >
        {isEditing ? 'Save Changes' : 'Edit Profile'}
      </Button>
    </div>
  </div>

  <div class="grid grid-cols-1 lg:grid-cols-3 gap-8">
    <!-- Profile Picture and Basic Info -->
    <div class="lg:col-span-1 space-y-6">
      <Card class="hover:shadow-lg transition-shadow duration-300">
        <div class="flex flex-col items-center p-6" data-testid="profile-avatar-section">
          <!-- Avatar -->
          <div class="relative mb-6">
            <div class="w-32 h-32 rounded-full bg-neutral-200 dark:bg-neutral-700 flex items-center justify-center overflow-hidden border-4 border-ocean-200 dark:border-ocean-700 shadow-md hover:scale-105 hover:ring-4 hover:ring-primary/20 transition-all duration-300">
              {#if avatarPreview}
                <img src={avatarPreview} alt="Avatar preview" class="w-full h-full object-cover" />
              {:else if user?.avatar}
                <img src={user?.avatar} alt="{user?.firstName} {user?.lastName}" class="w-full h-full object-cover" />
              {:else}
                <User class="w-16 h-16 text-neutral-500 dark:text-neutral-400" />
              {/if}
            </div>

            {#if isEditing}
              <label class="absolute bottom-0 right-0 p-2 bg-primary text-white rounded-full cursor-pointer shadow-md hover:bg-primary/90 transition-colors" data-testid="avatar-upload-btn" title="Upload a new avatar">
                <Camera class="w-5 h-5" aria-hidden="true" />
                <span class="sr-only">Upload a new avatar</span>
                <input type="file" accept="image/*" class="hidden" onchange={handleAvatarSelect} />
              </label>
            {/if}
          </div>

          {#if isEditing}
            <p class="text-xs text-neutral-500 dark:text-neutral-400 mt-2">PNG or JPG, up to 5 MB — saved when you click Save Changes.</p>
          {/if}

          <h2 class="text-xl font-semibold text-neutral-900 dark:text-white mt-4" data-testid="profile-display-name">
            {displayName}
          </h2>
          <p class="text-neutral-600 dark:text-neutral-300" data-testid="profile-email">{profileData.email}</p>
        </div>

        <!-- Stats -->
        <div class="space-y-4 p-6 border-t border-neutral-200 dark:border-neutral-800 hover:shadow-md transition-shadow duration-300" data-testid="profile-stats">
          <div class="flex items-center justify-between">
            <span class="text-neutral-600 dark:text-neutral-400">Member Since</span>
            <span class="font-medium text-neutral-900 dark:text-white">
              {#if user?.stats?.memberSince}
                {new Date(user.stats.memberSince).toLocaleDateString()}
              {:else if user?.stats?.createdAt}
                {new Date(user.stats.createdAt).toLocaleDateString()}
              {:else}
                —
              {/if}
            </span>
          </div>

          <div class="flex items-center justify-between">
            <span class="text-neutral-600 dark:text-neutral-400">Total Searches</span>
            <span class="font-medium text-neutral-900 dark:text-white">{user?.stats?.totalSearches ?? 0}</span>
          </div>

          <div class="flex items-center justify-between">
            <span class="text-neutral-600 dark:text-neutral-400">Saved Boats</span>
            <span class="font-medium text-neutral-900 dark:text-white">{user?.stats?.favoriteBoats ?? 0}</span>
          </div>

          <div class="flex items-center justify-between">
            <span class="text-neutral-600 dark:text-neutral-400">Price Alerts</span>
            <span class="font-medium text-neutral-900 dark:text-white">{user?.stats?.priceAlerts ?? 0}</span>
          </div>
        </div>
      </Card>

      <!-- Security Summary -->
      <Card class="hover:-translate-y-0.5 hover:shadow-md transition-all duration-200">
        <div data-testid="security-summary">
          <div class="flex items-center justify-between mb-4">
            <h3 class="text-lg font-semibold text-neutral-900 dark:text-white">Security</h3>
            <Shield class="w-5 h-5 text-neutral-500 dark:text-neutral-400" />
          </div>

          <div class="space-y-4">
            <!-- MFA Status -->
            <div class="flex items-center justify-between">
              <span class="text-sm text-neutral-600 dark:text-neutral-400">Two-Factor Authentication</span>
              <span
                data-testid="mfa-status-badge"
                class="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium
                  {mfaLoading
                    ? 'bg-neutral-100 text-neutral-500 dark:bg-neutral-800 dark:text-neutral-500'
                    : mfaEnabled
                      ? 'bg-seafoam-100 text-seafoam-800 dark:bg-seafoam-900 dark:text-seafoam-200'
                      : 'bg-neutral-100 text-neutral-600 dark:bg-neutral-800 dark:text-neutral-400'}"
              >
                {#if mfaLoading}
                  <LoadingSpinner size="sm" />
                  Loading...
                {:else if mfaEnabled}
                  <ShieldCheck class="w-3.5 h-3.5 mr-1" />
                  Enabled
                {:else}
                  <ShieldX class="w-3.5 h-3.5 mr-1" />
                  Disabled
                {/if}
              </span>
            </div>

            <!-- Link to Security Settings -->
            <a
              href="/app/settings"
              class="inline-flex items-center text-sm text-ocean-600 hover:text-ocean-700 dark:text-ocean-400 dark:hover:text-ocean-300 font-medium hover:translate-x-1 transition-transform duration-200"
              data-testid="security-settings-link"
            >
              <ExternalLink class="w-4 h-4 mr-1.5" />
              Security Settings
            </a>
          </div>
        </div>
      </Card>

      <!-- Connected Accounts -->
      <Card class="hover:-translate-y-0.5 hover:shadow-md transition-all duration-200">
        <div data-testid="connected-accounts">
          <div class="flex items-center justify-between mb-4">
            <h3 class="text-lg font-semibold text-neutral-900 dark:text-white">Connected Accounts</h3>
            <Link2 class="w-5 h-5 text-neutral-500 dark:text-neutral-400" />
          </div>

          {#if connectedAccountsLoading}
            <div class="flex justify-center py-4" aria-busy="true">
              <LoadingSpinner size="sm" />
            </div>
          {:else}
            <div class="space-y-3">
              {#each connectedAccounts as account}
                <div class="flex items-center justify-between py-2">
                  <div class="flex items-center space-x-3">
                    <div class="w-8 h-8 rounded-full bg-neutral-100 dark:bg-neutral-800 flex items-center justify-center">
                      <!-- Google icon placeholder -->
                      <svg class="w-5 h-5" viewBox="0 0 24 24" fill="none">
                        <path d="M22.56 12.25c0-.78-.07-1.53-.2-2.25H12v4.26h5.92a5.06 5.06 0 01-2.2 3.32v2.77h3.57c2.08-1.92 3.28-4.74 3.28-8.1z" fill="#4285F4"/>
                        <path d="M12 23c2.97 0 5.46-.98 7.28-2.66l-3.57-2.77c-.98.66-2.23 1.06-3.71 1.06-2.86 0-5.29-1.93-6.16-4.53H2.18v2.84C3.99 20.53 7.7 23 12 23z" fill="#34A853"/>
                        <path d="M5.84 14.09c-.22-.66-.35-1.36-.35-2.09s.13-1.43.35-2.09V7.07H2.18C1.43 8.55 1 10.22 1 12s.43 3.45 1.18 4.93l2.85-2.22.81-.62z" fill="#FBBC05"/>
                        <path d="M12 5.38c1.62 0 3.06.56 4.21 1.64l3.15-3.15C17.45 2.09 14.97 1 12 1 7.7 1 3.99 3.47 2.18 7.07l3.66 2.84c.87-2.6 3.3-4.53 6.16-4.53z" fill="#EA4335"/>
                      </svg>
                    </div>
                    <div>
                      <p class="text-sm font-medium text-neutral-900 dark:text-white">{account.provider}</p>
                      <p class="text-xs text-neutral-500 dark:text-neutral-400">
                        {account.isConnected ? account.email || 'Connected' : 'Not connected'}
                      </p>
                    </div>
                  </div>
                  <Button
                    onclick={() => handleConnectAccount(account)}
                    variant={account.isConnected ? 'ghost' : 'outline'}
                    size="sm"
                    data-testid="google-connect-btn"
                  >
                    {account.isConnected ? 'Disconnect' : 'Connect'}
                  </Button>
                </div>
              {/each}
            </div>
          {/if}
        </div>
      </Card>
    </div>

    <!-- Profile Details -->
    <div class="lg:col-span-2 space-y-6">
      <!-- Personal Information -->
      <Card class="hover:shadow-md transition-shadow duration-300">
        <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4" data-testid="personal-info-heading">Personal Information</h3>

        <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
          <Input
            label="First Name"
            type="text"
            bind:value={profileData.firstName}
            disabled={!isEditing}
            fullWidth
            data-testid="profile-first-name"
          />

          <Input
            label="Last Name"
            type="text"
            bind:value={profileData.lastName}
            disabled={!isEditing}
            fullWidth
            data-testid="profile-last-name"
          />

          <Input
            label="Email"
            type="email"
            bind:value={profileData.email}
            disabled={true}
            fullWidth
            data-testid="profile-email-input"
          />
          <p class="text-xs text-muted-foreground mt-1">Email changes require identity verification. Visit Settings &gt; Security to update your email.</p>

          <Input
            label="Phone"
            type="tel"
            bind:value={profileData.phone}
            disabled={!isEditing}
            placeholder="+1 (555) 123-4567"
            fullWidth
            data-testid="profile-phone"
          />

          <Input
            label="Location"
            type="text"
            bind:value={profileData.location}
            disabled={!isEditing}
            placeholder="City, State or Country"
            fullWidth
            data-testid="profile-location"
          />
        </div>
      </Card>

      <!-- Boating Experience -->
      <Card class="hover:shadow-md transition-shadow duration-300">
        <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4" data-testid="boating-experience-heading">Boating Experience</h3>

        <div class="space-y-4">
          <Select
            label="Experience Level"
            bind:value={profileData.boatingExperience}
            options={experienceLevels}
            disabled={!isEditing}
            fullWidth
            data-testid="experience-level"
          />

          <Textarea
            label="Bio"
            bind:value={profileData.bio}
            disabled={!isEditing}
            rows={4}
            placeholder="Tell us about your sailing experience and what you're looking for..."
            fullWidth
            data-testid="profile-bio"
          />

          <fieldset>
            <legend class="block text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-2">
              Preferred Boat Types
            </legend>
            <div class="grid grid-cols-2 sm:grid-cols-3 gap-3" data-testid="preferred-boat-types">
              {#each boatTypes as type}
                <Checkbox
                  label={type}
                  checked={profileData.preferredBoatTypes.includes(type)}
                  disabled={!isEditing}
                  onchange={(checked) => {
                    if (checked) {
                      profileData.preferredBoatTypes = [...profileData.preferredBoatTypes, type];
                    } else {
                      profileData.preferredBoatTypes = profileData.preferredBoatTypes.filter(t => t !== type);
                    }
                  }}
                />
              {/each}
            </div>
          </fieldset>

          <fieldset>
            <legend class="block text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-2">
              Sailing Certifications
            </legend>
            <div class="space-y-2" data-testid="sailing-certifications">
              {#each certifications as cert}
                <Checkbox
                  label={cert}
                  checked={profileData.sailingCertifications.includes(cert)}
                  disabled={!isEditing}
                  onchange={(checked) => {
                    if (checked) {
                      profileData.sailingCertifications = [...profileData.sailingCertifications, cert];
                    } else {
                      profileData.sailingCertifications = profileData.sailingCertifications.filter(c => c !== cert);
                    }
                  }}
                />
              {/each}
            </div>
          </fieldset>
        </div>
      </Card>

      <!-- Activity Summary -->
      {#if !isEditing}
        <Card class="hover:-translate-y-0.5 hover:shadow-md transition-all duration-200">
          <div class="flex items-center justify-between mb-4">
            <h3 class="text-lg font-semibold text-neutral-900 dark:text-white">Recent Activity</h3>
            <Activity class="w-5 h-5 text-neutral-500 dark:text-neutral-400" />
          </div>

          <div class="space-y-3 text-neutral-700 dark:text-neutral-300" data-testid="recent-activity">
            <div class="flex items-center justify-between py-2 border-b border-neutral-100 dark:border-neutral-800">
              <span class="text-sm text-neutral-600 dark:text-neutral-400">Last Search</span>
              <span class="text-sm font-medium">
                {user?.stats?.lastActive && typeof user?.stats?.lastActive === 'string' ? new Date(user!.stats!.lastActive).toLocaleDateString() : 'Never'}
            </span>
            </div>

            <div class="flex items-center justify-between py-2 border-b border-neutral-100 dark:border-neutral-800">
              <span class="text-sm text-neutral-600 dark:text-neutral-400">Time on Platform</span>
              <span class="text-sm font-medium">
                {user?.stats?.timeOnPlatform ?? 0} hours
              </span>
            </div>

            <div class="flex items-center justify-between py-2">
              <span class="text-sm text-neutral-600 dark:text-neutral-400">Account Status</span>
              <span class="px-2 py-1 text-xs font-medium rounded-full bg-seafoam-100 text-seafoam-800 dark:bg-seafoam-900 dark:text-seafoam-200">
                Active
              </span>
            </div>
          </div>
        </Card>
      {/if}
    </div>
  </div>
</div>
