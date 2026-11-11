<script lang="ts">
  import { FileText, Download, ExternalLink, Receipt } from '@lucide/svelte';
  import { formatDate } from '$lib/utils/dateUtils';
  import * as Card from '$lib/components/ui/card';
  import { Button } from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import { formatPrice } from '$lib/types/subscription';

  let billingHistory = $derived(subscriptionStore.billingHistory);

  function getStatusBadge(status: string): { variant: 'default' | 'secondary' | 'destructive' | 'outline'; label: string } {
    switch (status.toLowerCase()) {
      case 'paid':
        return { variant: 'default', label: 'Paid' };
      case 'pending':
        return { variant: 'secondary', label: 'Pending' };
      case 'failed':
        return { variant: 'destructive', label: 'Failed' };
      case 'refunded':
        return { variant: 'outline', label: 'Refunded' };
      default:
        return { variant: 'outline', label: status };
    }
  }
</script>

<Card.Root data-testid="billing-history">
  <Card.Header class="flex flex-row items-center justify-between space-y-0 pb-2">
    <div class="flex items-center gap-2">
      <Receipt class="w-5 h-5 text-muted-foreground" />
      <Card.Title class="text-xl">Billing History</Card.Title>
    </div>
  </Card.Header>

  <Card.Content>
    {#if subscriptionStore.loading.billingHistory}
      <div class="space-y-3">
        {#each [1, 2, 3] as _}
          <div class="flex items-center justify-between py-3 border-b last:border-0">
            <div class="space-y-1">
              <div class="h-4 bg-muted rounded w-32 animate-pulse"></div>
              <div class="h-3 bg-muted rounded w-24 animate-pulse"></div>
            </div>
            <div class="h-4 bg-muted rounded w-16 animate-pulse"></div>
          </div>
        {/each}
      </div>
    {:else if subscriptionStore.errors.billingHistory}
      <p class="text-sm text-muted-foreground text-center py-8">
        Unable to load billing history
      </p>
    {:else if billingHistory.length === 0}
      <div class="text-center py-8">
        <FileText class="w-12 h-12 text-muted-foreground mx-auto mb-3" />
        <p class="text-muted-foreground">No invoices yet</p>
        <p class="text-sm text-muted-foreground mt-1">
          Your invoices will appear here after your first payment
        </p>
      </div>
    {:else}
      <div class="overflow-x-auto">
        <table class="w-full">
          <thead>
            <tr class="text-left text-sm text-muted-foreground border-b">
              <th class="pb-3 font-medium">Date</th>
              <th class="pb-3 font-medium">Description</th>
              <th class="pb-3 font-medium">Amount</th>
              <th class="pb-3 font-medium">Status</th>
              <th class="pb-3 font-medium text-right">Invoice</th>
            </tr>
          </thead>
          <tbody>
            {#each billingHistory as invoice}
              {@const statusInfo = getStatusBadge(invoice.status)}
              <tr class="border-b last:border-0" data-testid="invoice-row">
                <td class="py-4 text-sm">
                  {formatDate(invoice.date)}
                </td>
                <td class="py-4">
                  <div>
                    <p class="text-sm font-medium">{invoice.description}</p>
                    {#if invoice.invoiceNumber}
                      <p class="text-xs text-muted-foreground">#{invoice.invoiceNumber}</p>
                    {/if}
                  </div>
                </td>
                <td class="py-4 text-sm font-medium">
                  {formatPrice(invoice.amount, invoice.currency)}
                </td>
                <td class="py-4">
                  <Badge variant={statusInfo.variant} class="text-xs">
                    {statusInfo.label}
                  </Badge>
                </td>
                <td class="py-4 text-right">
                  <div class="flex items-center justify-end gap-1">
                    {#if invoice.invoiceUrl}
                      <Button
                        variant="ghost"
                        size="sm"
                        onclick={() => window.open(invoice.invoiceUrl, '_blank')}
                        title="View Invoice"
                        aria-label="View invoice {invoice.invoiceNumber ?? ''}"
                      >
                        <ExternalLink class="w-4 h-4" />
                      </Button>
                    {/if}
                    {#if invoice.downloadUrl}
                      <Button
                        variant="ghost"
                        size="sm"
                        onclick={() => window.open(invoice.downloadUrl, '_blank')}
                        title="Download PDF"
                        aria-label="Download invoice PDF {invoice.invoiceNumber ?? ''}"
                        data-testid="invoice-download"
                      >
                        <Download class="w-4 h-4" />
                      </Button>
                    {/if}
                  </div>
                </td>
              </tr>
            {/each}
          </tbody>
        </table>
      </div>
    {/if}
  </Card.Content>
</Card.Root>
