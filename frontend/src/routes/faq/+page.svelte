<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import { HelpCircle } from '@lucide/svelte';
  import SeoHead from '$lib/components/common/SeoHead.svelte';

  const faqs: { q: string; a: string }[] = [
    {
      q: 'What is SailNexus?',
      a: 'SailNexus is an AI-powered sailboat marketplace aggregator. We collect listings from dozens of broker sites, normalize the specs, compute objective performance ratios, and surface market context so you can quickly tell a fair deal from an overpriced one.'
    },
    {
      q: 'Is SailNexus free?',
      a: 'Yes — searching, viewing listings, and basic favorites are free. Paid plans add unlimited alerts, advanced filters, AI-powered semantic search, and richer market analytics. See /pricing for the current tiers.'
    },
    {
      q: 'Where do the listings come from?',
      a: 'We crawl public broker and marketplace sites continuously, then merge duplicates and reconcile spec conflicts. Every listing links back to the original source so the actual transaction happens with the broker, not with us.'
    },
    {
      q: 'How fresh is the data?',
      a: 'Most major sources are recrawled multiple times a day. Price changes typically appear within a few hours of the broker posting them, and new listings within the same window. Sold/withdrawn flags propagate during the next crawl.'
    },
    {
      q: 'How do you compute the deal score?',
      a: 'For each listing we find a peer group (same model family, similar year, similar size and condition signals) and compare price within that group. The score normalizes to a percentile and reflects price plus a small number of "data quality" adjustments. The full breakdown is visible on every listing.'
    },
    {
      q: 'Do you sell my data?',
      a: 'No. We do not sell personal data, and we do not allow brokers to pay for placement in search results. See our /privacy policy for the full data-handling story.'
    },
    {
      q: 'Can I list my boat on SailNexus?',
      a: 'Not directly today — SailNexus is an aggregator, not a broker. The cleanest path is to list with a broker we already crawl; your listing will then surface automatically. We are exploring a first-party listing flow for owner-direct sellers.'
    },
    {
      q: 'How do price alerts work?',
      a: 'Save any search or individual listing and set a target price. When a matching listing is added, or a saved listing drops to your target, you get a notification by email or in-app. Free accounts can save a small number of alerts; paid plans lift the limit.'
    },
    {
      q: 'Why does the same model show different specs on different sites?',
      a: 'Broker sites often hand-type the specs, and small typos accumulate. We pull a canonical spec sheet from manufacturer data where possible, then flag listings where the broker-provided values disagree with the canonical record so you know which numbers to trust.'
    },
    {
      q: 'How do I contact a human?',
      a: 'Email support@sailnexus.com or use the /contact form — we reply within one business day. For sales and partnerships, use sales@sailnexus.com.'
    }
  ];
</script>

<SeoHead
  title="FAQ — SailNexus"
  description="Frequently asked questions about SailNexus — what it is, how listings work, how pricing is scored, and how to get in touch."
  canonicalPath="/faq"
/>

<div class="container-wide py-8 max-w-4xl">
  <div class="mb-8">
    <h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font">
      Frequently Asked Questions
    </h1>
    <p class="text-neutral-600 dark:text-neutral-300 mt-2">
      Short answers to the questions we hear most often.
    </p>
  </div>

  <div class="space-y-4">
    {#each faqs as faq (faq.q)}
      <Card>
        <details class="group p-6">
          <summary class="flex cursor-pointer items-start gap-3 list-none">
            <HelpCircle
              class="w-5 h-5 mt-0.5 text-ocean-600 dark:text-ocean-400 shrink-0"
            />
            <span class="font-medium text-neutral-900 dark:text-white">{faq.q}</span>
          </summary>
          <p class="mt-3 ml-8 text-sm text-neutral-700 dark:text-neutral-300 leading-relaxed">
            {faq.a}
          </p>
        </details>
      </Card>
    {/each}
  </div>

  <Card>
    <div class="p-6 mt-6">
      <p class="text-sm text-neutral-700 dark:text-neutral-300">
        Didn't see your question? Visit
        <a class="text-ocean-600 dark:text-ocean-400 hover:underline" href="/support">/support</a>
        or email
        <a class="text-ocean-600 dark:text-ocean-400 hover:underline" href="mailto:support@sailnexus.com"
          >support@sailnexus.com</a
        >.
      </p>
    </div>
  </Card>
</div>
