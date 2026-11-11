<script lang="ts">
  import { Search } from '@lucide/svelte';
  import { Input } from '$lib/components/ui/input';

  interface Props {
    onLookup: (boatId: number) => void;
    placeholder?: string;
  }

  let { onLookup, placeholder = 'Paste a listing URL or boat ID' }: Props = $props();

  let inputValue = $state('');
  let errorMessage = $state<string | null>(null);

  function parseBoatId(raw: string): number | null {
    const trimmed = raw.trim();
    if (!trimmed) return null;
    // Direct numeric id
    if (/^\d+$/.test(trimmed)) {
      const n = Number(trimmed);
      return Number.isFinite(n) && n > 0 ? n : null;
    }
    // URL pattern: /app/boats/{id} or /boats/{id} or any path ending with /{id}
    const match = trimmed.match(/\/(?:boats|app\/boats)\/(\d+)\b/);
    if (match) {
      const n = Number(match[1]);
      return Number.isFinite(n) && n > 0 ? n : null;
    }
    return null;
  }

  function handleSubmit(event: SubmitEvent) {
    event.preventDefault();
    const id = parseBoatId(inputValue);
    if (id == null) {
      errorMessage = "Couldn't read a boat id. Paste a /app/boats/<id> URL or a numeric id.";
      return;
    }
    errorMessage = null;
    onLookup(id);
  }
</script>

<form data-testid="boat-lookup-form" onsubmit={handleSubmit} class="flex w-full max-w-xl items-center gap-2" novalidate>
  <label for="boat-lookup-input" class="sr-only">Boat URL or ID</label>
  <div class="relative flex-1">
    <Search
      class="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground"
      aria-hidden="true"
    />
    <Input
      id="boat-lookup-input"
      data-testid="boat-lookup-input"
      type="text"
      bind:value={inputValue}
      {placeholder}
      class="pl-9"
      aria-invalid={errorMessage !== null}
      aria-describedby={errorMessage ? 'boat-lookup-error' : undefined}
    />
  </div>
  <button
    type="submit"
    data-testid="boat-lookup-submit"
    class="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:bg-primary/90 focus:outline-none focus:ring-2 focus:ring-primary focus:ring-offset-2"
  >
    Show in map
  </button>
</form>
{#if errorMessage}
  <p id="boat-lookup-error" role="alert" class="mt-2 text-xs text-destructive">{errorMessage}</p>
{/if}
