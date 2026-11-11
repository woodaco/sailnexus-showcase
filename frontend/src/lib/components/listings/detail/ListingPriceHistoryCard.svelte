<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import PriceHistoryChart from '$lib/components/boat-detail/PriceHistoryChart.svelte';
  import type { BoatListing } from '$lib/types/boat';

  interface Props {
    priceHistory: BoatListing['priceHistory'];
    currency: string;
  }

  const { priceHistory, currency }: Props = $props();
</script>

<Card data-testid="price-history" class="hover:shadow-md transition-shadow duration-300">
  <h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-4">Price History</h2>
  {#if priceHistory && priceHistory.length > 0}
    <div class="space-y-6">
      <PriceHistoryChart data={priceHistory} {currency} />
      <div class="text-sm text-neutral-600 dark:text-neutral-400 mb-4">
        Price tracked over {priceHistory.length} data points
      </div>

      <div class="overflow-x-auto">
        <table class="min-w-full divide-y divide-neutral-200 dark:divide-neutral-800">
          <thead class="bg-neutral-50 dark:bg-neutral-800">
            <tr>
              <th class="px-4 3xl:px-6 py-3 text-left text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Date</th>
              <th class="px-4 3xl:px-6 py-3 text-left text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Price</th>
              <th class="px-4 3xl:px-6 py-3 text-left text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Change</th>
            </tr>
          </thead>
          <tbody class="bg-card dark:bg-neutral-900 divide-y divide-neutral-200 dark:divide-neutral-800">
            {#each priceHistory.slice(0, 5) as pricePoint, index}
              <tr>
                <td class="px-4 3xl:px-6 py-4 whitespace-nowrap text-sm text-neutral-900 dark:text-white">
                  {new Date(pricePoint.date).toLocaleDateString()}
                </td>
                <td class="px-4 3xl:px-6 py-4 whitespace-nowrap text-sm font-medium text-neutral-900 dark:text-white">
                  ${pricePoint.price.toLocaleString()}
                </td>
                <td class="px-4 3xl:px-6 py-4 whitespace-nowrap text-sm">
                  {#if index < priceHistory.length - 1}
                    {@const prevPrice = priceHistory[index + 1].price}
                    {@const change = pricePoint.price - prevPrice}
                    {@const changePercent = ((change / prevPrice) * 100).toFixed(1)}
                    <span class="{change >= 0 ? 'text-red-600 dark:text-red-400' : 'text-seafoam-600 dark:text-seafoam-400'}">
                      {change >= 0 ? '+' : ''}{change.toLocaleString()} ({changePercent}%)
                    </span>
                  {:else}
                    <span class="text-neutral-500 dark:text-neutral-400">-</span>
                  {/if}
                </td>
              </tr>
            {/each}
          </tbody>
        </table>
      </div>
    </div>
  {:else}
    <p class="text-neutral-500 dark:text-neutral-400 italic text-sm">No price history available for this listing.</p>
  {/if}
</Card>
