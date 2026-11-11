<script lang="ts">
  import { Calendar as CalendarIcon, Calculator, Car, Plane } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Input from '$lib/components/ui/input/input.svelte';
  import Label from '$lib/components/ui/label/label.svelte';
  import type { TripDetails } from './types';

  interface Props {
    tripDetails: TripDetails;
  }

  let { tripDetails = $bindable() }: Props = $props();
</script>

<Card.Root>
  <Card.Header>
    <Card.Title class="flex items-center gap-2">
      <CalendarIcon class="w-5 h-5" />
      Trip Details
    </Card.Title>
    <Card.Description>
      Tell us about your travel preferences and constraints
    </Card.Description>
  </Card.Header>
  <Card.Content class="space-y-6">
    <!-- Travel Dates -->
    <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
      <div class="space-y-2">
        <Label for="startDate">Departure Date</Label>
        <Input id="startDate" type="date" bind:value={tripDetails.startDate} />
      </div>
      <div class="space-y-2">
        <Label for="endDate">Return Date</Label>
        <Input id="endDate" type="date" bind:value={tripDetails.endDate} />
      </div>
    </div>

    <!-- Travel Details -->
    <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
      <div class="space-y-2">
        <Label for="travelers">Number of Travelers</Label>
        <Input id="travelers" type="number" min="1" max="10" bind:value={tripDetails.travelers} />
      </div>
      <div class="space-y-2">
        <Label for="budget">Travel Budget</Label>
        <Input id="budget" type="number" min="100" step="100" bind:value={tripDetails.budget} placeholder="2000" />
      </div>
    </div>

    <!-- Travel Method Preference -->
    <div class="space-y-2">
      <Label>Preferred Travel Method</Label>
      <div class="grid grid-cols-3 gap-2">
        {#each [
          { id: 'auto', label: 'Optimize for me', icon: Calculator },
          { id: 'driving', label: 'Prefer driving', icon: Car },
          { id: 'flying', label: 'Prefer flying', icon: Plane }
        ] as method}
          <Button.Root
            variant={tripDetails.preferredTravelMethod === method.id ? 'default' : 'outline'}
            onclick={() => (tripDetails.preferredTravelMethod = method.id)}
            class="flex items-center gap-2 h-auto py-3"
          >
            <method.icon class="w-4 h-4" />
            <span class="text-sm">{method.label}</span>
          </Button.Root>
        {/each}
      </div>
    </div>

    <!-- Additional Options -->
    <div class="space-y-3">
      <div class="flex items-center gap-2">
        <input
          type="checkbox"
          id="includeShipping"
          bind:checked={tripDetails.includeShipping}
          class="rounded"
        />
        <Label for="includeShipping">Include boat shipping cost estimates</Label>
      </div>
    </div>

    <!-- Home Location -->
    <div class="space-y-2">
      <Label>Home Location</Label>
      <div class="grid grid-cols-2 gap-2">
        <Input placeholder="City" bind:value={tripDetails.homeLocation.city} />
        <Input placeholder="State" bind:value={tripDetails.homeLocation.state} />
      </div>
      <p class="text-sm text-muted-foreground">
        We'll use this to calculate travel costs and routes
      </p>
    </div>
  </Card.Content>
</Card.Root>
