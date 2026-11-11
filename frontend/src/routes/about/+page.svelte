<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import { Compass, Sparkles, ShieldCheck, Globe2 } from '@lucide/svelte';
  import SeoHead from '$lib/components/common/SeoHead.svelte';
</script>

<SeoHead
  title="About — SailNexus"
  description="SailNexus is the AI-powered sailboat marketplace aggregator — built by sailors, for sailors."
  canonicalPath="/about"
/>

<div class="container-wide py-8 max-w-5xl">
  <div class="mb-8">
    <h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font">About SailNexus</h1>
    <p class="text-neutral-600 dark:text-neutral-300 mt-2">
      The sailboat marketplace, organized.
    </p>
  </div>

  <Card>
    <div class="p-6">
      <div class="flex items-center space-x-2 mb-4">
        <Compass class="w-6 h-6 text-ocean-600 dark:text-ocean-400" />
        <h2 class="text-xl font-semibold text-neutral-900 dark:text-white">Our mission</h2>
      </div>
      <div class="prose prose-neutral dark:prose-invert max-w-none">
        <p>
          Buying a sailboat is one of the more expensive, emotional, and information-poor
          purchases anyone ever makes. Listings are scattered across dozens of brokers,
          specs disagree from site to site, and pricing context is rarely transparent.
          SailNexus exists to fix that.
        </p>
        <p>
          We aggregate listings from across the web, normalize the specs, attach
          objective performance ratios (SA/D, D/L, ballast ratio, capsize screening),
          and surface market context so a prospective buyer can answer "is this a fair
          price for this boat in this condition?" in seconds rather than weeks.
        </p>
      </div>
    </div>
  </Card>

  <div class="grid gap-6 md:grid-cols-3 mt-6">
    <Card>
      <div class="p-6">
        <div class="flex items-center space-x-2 mb-2">
          <Sparkles class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
          <h3 class="font-semibold text-neutral-900 dark:text-white">Built for sailors</h3>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-300">
          Every feature is shaped by people who own boats, sail offshore, and have
          felt the pain of a bad survey. No marketing-by-spreadsheet.
        </p>
      </div>
    </Card>

    <Card>
      <div class="p-6">
        <div class="flex items-center space-x-2 mb-2">
          <ShieldCheck class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
          <h3 class="font-semibold text-neutral-900 dark:text-white">Honest data</h3>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-300">
          We surface conflicts in source data rather than papering over them, and we
          never sell broker placement on top of search results.
        </p>
      </div>
    </Card>

    <Card>
      <div class="p-6">
        <div class="flex items-center space-x-2 mb-2">
          <Globe2 class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
          <h3 class="font-semibold text-neutral-900 dark:text-white">Worldwide coverage</h3>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-300">
          Tens of thousands of listings across North America, Europe, and the
          Mediterranean — updated continuously.
        </p>
      </div>
    </Card>
  </div>

  <Card>
    <div class="p-6 mt-6">
      <h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-3">Our values</h2>
      <div class="prose prose-neutral dark:prose-invert max-w-none">
        <ul>
          <li>
            <strong>Buyers first.</strong> SailNexus works for the person writing the
            check, not the broker collecting the commission.
          </li>
          <li>
            <strong>Transparent ranking.</strong> Our deal score, market percentile,
            and condition signals are all explained — no black-box rankings.
          </li>
          <li>
            <strong>Respect for source sites.</strong> We crawl politely, cache
            aggressively, and link back to the original broker for the actual sale.
          </li>
          <li>
            <strong>Privacy by default.</strong> No selling of search history, no
            dark-pattern marketing, no surprise re-targeting.
          </li>
        </ul>
        <p>
          Want to know more, or work with us? Visit our
          <a href="/contact">contact page</a>.
        </p>
      </div>
    </div>
  </Card>
</div>
