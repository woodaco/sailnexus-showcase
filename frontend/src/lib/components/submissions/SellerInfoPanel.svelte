<script lang="ts">
  import { User, Mail, Phone, Building, Eye, EyeOff, Info } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { cn } from '$lib/utils';

  interface SellerInfo {
    sellerType: string;
    contactName: string;
    contactEmail: string;
    contactPhone?: string;
    showContactPublicly: boolean;
  }

  interface Props {
    seller: SellerInfo;
    onchange: (seller: SellerInfo) => void;
    userProfile?: {
      name?: string;
      email?: string;
      phone?: string;
    };
    disabled?: boolean;
  }

  let {
    seller,
    onchange,
    userProfile,
    disabled = false
  }: Props = $props();

  // Seller types with descriptions
  const sellerTypes = [
    {
      value: 'Owner',
      label: 'Private Owner',
      description: 'Individual selling their own boat',
      icon: User
    },
    {
      value: 'Broker',
      label: 'Yacht Broker',
      description: 'Licensed broker representing the seller',
      icon: Building
    },
    {
      value: 'Dealer',
      label: 'Boat Dealer',
      description: 'Commercial dealership or boat yard',
      icon: Building
    }
  ];

  // Input class
  const inputClass = cn(
    "w-full px-3 py-2.5 rounded-lg border bg-background text-sm",
    "focus:outline-none focus:ring-2 focus:ring-primary focus:border-transparent",
    "disabled:opacity-50 disabled:cursor-not-allowed border-input"
  );

  function updateField(field: keyof SellerInfo, value: string | boolean) {
    onchange({
      ...seller,
      [field]: value
    });
  }

  function handleTextInput(e: Event, field: keyof SellerInfo) {
    const input = e.target as HTMLInputElement;
    updateField(field, input.value);
  }

  function handleSellerTypeChange(type: string) {
    updateField('sellerType', type);
  }

  function togglePublicVisibility() {
    updateField('showContactPublicly', !seller.showContactPublicly);
  }

  function fillFromProfile() {
    if (userProfile) {
      onchange({
        ...seller,
        contactName: userProfile.name || seller.contactName,
        contactEmail: userProfile.email || seller.contactEmail,
        contactPhone: userProfile.phone || seller.contactPhone
      });
    }
  }

  // Validation
  function isValidEmail(email: string): boolean {
    return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email);
  }

  function isValidPhone(phone: string): boolean {
    // Allow various phone formats
    return /^[\d\s\-\+\(\)]{7,20}$/.test(phone);
  }

  // Derived
  let emailValid = $derived(!seller.contactEmail || isValidEmail(seller.contactEmail));
  let phoneValid = $derived(!seller.contactPhone || isValidPhone(seller.contactPhone));
  let selectedType = $derived(sellerTypes.find(t => t.value === seller.sellerType));
</script>

<div class="space-y-6">
  <!-- Seller Type Selection -->
  <div class="space-y-3">
    <span class="text-sm font-medium" id="seller-type-select-label">
      Seller Type <span class="text-destructive">*</span>
    </span>
    <div class="grid grid-cols-1 sm:grid-cols-3 gap-3" role="group" aria-labelledby="seller-type-select-label">
      {#each sellerTypes as type}
        {@const Icon = type.icon}
        <button
          type="button"
          onclick={() => handleSellerTypeChange(type.value)}
          disabled={disabled}
          class={cn(
            "p-4 rounded-lg border-2 text-left transition-all",
            "hover:border-primary/50 hover:bg-primary/5",
            seller.sellerType === type.value
              ? "border-primary bg-primary/10"
              : "border-border",
            disabled && "opacity-50 cursor-not-allowed"
          )}
        >
          <div class="flex items-start gap-3">
            <div class={cn(
              "p-2 rounded-lg",
              seller.sellerType === type.value
                ? "bg-primary/20 text-primary"
                : "bg-muted text-muted-foreground"
            )}>
              <Icon class="w-5 h-5" />
            </div>
            <div class="flex-1 min-w-0">
              <div class="font-medium">{type.label}</div>
              <div class="text-xs text-muted-foreground mt-0.5">{type.description}</div>
            </div>
          </div>
        </button>
      {/each}
    </div>
  </div>

  <!-- Contact Information -->
  <Card.Root>
    <Card.Header class="pb-4">
      <div class="flex items-center justify-between">
        <Card.Title class="text-base">Contact Information</Card.Title>
        {#if userProfile && (userProfile.name || userProfile.email)}
          <button
            type="button"
            onclick={fillFromProfile}
            disabled={disabled}
            class="text-sm text-primary hover:underline"
          >
            Use my profile
          </button>
        {/if}
      </div>
      <Card.Description>
        How potential buyers can reach you about this listing
      </Card.Description>
    </Card.Header>
    <Card.Content class="space-y-4">
      <!-- Contact Name -->
      <div class="space-y-2">
        <label class="text-sm font-medium flex items-center gap-2">
          <User class="w-4 h-4 text-muted-foreground" />
          Contact Name <span class="text-destructive">*</span>
        </label>
        <input
          type="text"
          value={seller.contactName}
          oninput={(e) => handleTextInput(e, 'contactName')}
          {disabled}
          class={inputClass}
          placeholder="Your name or business name"
        />
      </div>

      <!-- Email -->
      <div class="space-y-2">
        <label class="text-sm font-medium flex items-center gap-2">
          <Mail class="w-4 h-4 text-muted-foreground" />
          Email Address <span class="text-destructive">*</span>
        </label>
        <input
          type="email"
          value={seller.contactEmail}
          oninput={(e) => handleTextInput(e, 'contactEmail')}
          {disabled}
          class={cn(inputClass, !emailValid && "border-destructive focus:ring-destructive")}
          placeholder="your@email.com"
        />
        {#if !emailValid}
          <p class="text-xs text-destructive">Please enter a valid email address</p>
        {/if}
      </div>

      <!-- Phone -->
      <div class="space-y-2">
        <label class="text-sm font-medium flex items-center gap-2">
          <Phone class="w-4 h-4 text-muted-foreground" />
          Phone Number
          <Badge variant="secondary" class="text-xs">Optional</Badge>
        </label>
        <input
          type="tel"
          value={seller.contactPhone || ''}
          oninput={(e) => handleTextInput(e, 'contactPhone')}
          {disabled}
          class={cn(inputClass, !phoneValid && "border-destructive focus:ring-destructive")}
          placeholder="(555) 123-4567"
        />
        {#if !phoneValid}
          <p class="text-xs text-destructive">Please enter a valid phone number</p>
        {/if}
      </div>
    </Card.Content>
  </Card.Root>

  <!-- Privacy Settings -->
  <Card.Root class={cn(
    "border-2 transition-colors",
    seller.showContactPublicly ? "border-primary/20" : "border-amber-200 dark:border-amber-800"
  )}>
    <Card.Content class="p-4">
      <button
        type="button"
        onclick={togglePublicVisibility}
        disabled={disabled}
        class="w-full flex items-start gap-4 text-left"
      >
        <div class={cn(
          "p-2 rounded-lg flex-shrink-0",
          seller.showContactPublicly
            ? "bg-primary/10 text-primary"
            : "bg-amber-100 dark:bg-amber-900/30 text-amber-600 dark:text-amber-400"
        )}>
          {#if seller.showContactPublicly}
            <Eye class="w-5 h-5" />
          {:else}
            <EyeOff class="w-5 h-5" />
          {/if}
        </div>
        <div class="flex-1">
          <div class="flex items-center gap-2">
            <span class="font-medium">
              {seller.showContactPublicly ? 'Contact Info Visible' : 'Contact Info Hidden'}
            </span>
            <div class={cn(
              "w-10 h-6 rounded-full p-1 transition-colors",
              seller.showContactPublicly ? "bg-primary" : "bg-muted"
            )}>
              <div class={cn(
                "w-4 h-4 rounded-full bg-white transition-transform",
                seller.showContactPublicly ? "translate-x-4" : "translate-x-0"
              )}></div>
            </div>
          </div>
          <p class="text-sm text-muted-foreground mt-1">
            {#if seller.showContactPublicly}
              Your contact information will be visible on the listing page. Buyers can reach you directly.
            {:else}
              Buyers will need to request your contact info through our messaging system. You'll be notified of each inquiry.
            {/if}
          </p>
        </div>
      </button>
    </Card.Content>
  </Card.Root>

  <!-- Privacy Notice -->
  <div class="flex items-start gap-2 p-3 bg-muted/50 rounded-lg">
    <Info class="w-4 h-4 text-muted-foreground flex-shrink-0 mt-0.5" />
    <p class="text-xs text-muted-foreground">
      Your email will be used for account verification and important notifications about your listing.
      We never share your contact information with third parties for marketing purposes.
    </p>
  </div>

  <!-- Seller Type Info -->
  {#if selectedType}
    <div class="p-4 bg-muted/30 rounded-lg">
      <h4 class="font-medium text-sm mb-2">
        Listing as: {selectedType.label}
      </h4>
      <p class="text-xs text-muted-foreground">
        {#if seller.sellerType === 'Owner'}
          As a private owner, your listing will be marked as "For Sale by Owner". Buyers often prefer dealing directly with owners.
        {:else if seller.sellerType === 'Broker'}
          As a broker, you can list multiple boats. Consider adding your brokerage name to your contact name field.
        {:else}
          As a dealer, you can list inventory boats. Your dealership contact info will be displayed prominently.
        {/if}
      </p>
    </div>
  {/if}
</div>
