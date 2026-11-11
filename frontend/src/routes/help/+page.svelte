<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import { Compass, Search, Bell, Heart, Sparkles } from '@lucide/svelte';
  import SeoHead from '$lib/components/common/SeoHead.svelte';
</script>

<SeoHead
  title="Help Center — SailNexus"
  description="Quick-start tips and how-tos for searching listings, saving favorites, configuring alerts, and reading deal scores on SailNexus."
  canonicalPath="/help"
/>

<div class="container-wide py-8 max-w-5xl">
  <div class="mb-8">
    <h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font">Help Center</h1>
    <p class="text-neutral-600 dark:text-neutral-300 mt-2">
      Short guides for the things people ask about most.
    </p>
  </div>

  <Card>
    <div class="p-6">
      <div class="flex items-center space-x-2 mb-2">
        <Search class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
        <h2 class="font-semibold text-neutral-900 dark:text-white">Searching for boats</h2>
      </div>
      <div class="prose prose-neutral dark:prose-invert max-w-none">
        <p>
          Start at <a href="/browse">/browse</a>. You can filter by length,
          year, price, hull type, keel configuration, location, and dozens of
          performance ratios. Natural-language search ("blue-water capable
          cruiser under $80k") is supported once you're signed in.
        </p>
      </div>
    </div>
  </Card>

  <Card>
    <div class="p-6 mt-6">
      <div class="flex items-center space-x-2 mb-2">
        <Heart class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
        <h2 class="font-semibold text-neutral-900 dark:text-white">Favorites & comparisons</h2>
      </div>
      <div class="prose prose-neutral dark:prose-invert max-w-none">
        <p>
          Tap the heart on any listing to save it to your favorites. From the
          favorites page you can open the comparison view to put up to four
          boats side-by-side across specs, ratios, and pricing context.
        </p>
      </div>
    </div>
  </Card>

  <Card>
    <div class="p-6 mt-6">
      <div class="flex items-center space-x-2 mb-2">
        <Bell class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
        <h2 class="font-semibold text-neutral-900 dark:text-white">Price alerts & saved searches</h2>
      </div>
      <div class="prose prose-neutral dark:prose-invert max-w-none">
        <p>
          Save any search to receive a notification when a new listing matches.
          On individual listings, you can also set a price target — we'll ping
          you the moment the broker updates the price.
        </p>
      </div>
    </div>
  </Card>

  <Card>
    <div class="p-6 mt-6">
      <div class="flex items-center space-x-2 mb-2">
        <Sparkles class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
        <h2 class="font-semibold text-neutral-900 dark:text-white">Deal scores & market context</h2>
      </div>
      <div class="prose prose-neutral dark:prose-invert max-w-none">
        <p>
          Each listing carries a deal score: a normalized percentile against
          comparable boats (same model family, similar year, similar
          condition signals). Hover the score for the full breakdown — we
          show every input so you can decide whether to trust it.
        </p>
      </div>
    </div>
  </Card>

  <Card>
    <div class="p-6 mt-6">
      <div class="flex items-center space-x-2 mb-2">
        <Compass class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
        <h2 class="font-semibold text-neutral-900 dark:text-white">Still stuck?</h2>
      </div>
      <div class="prose prose-neutral dark:prose-invert max-w-none">
        <p>
          Check the <a href="/faq">FAQ</a>, or write to
          <a href="mailto:support@sailnexus.com">support@sailnexus.com</a> —
          we read everything and reply within one business day.
        </p>
      </div>
    </div>
  </Card>
</div>
