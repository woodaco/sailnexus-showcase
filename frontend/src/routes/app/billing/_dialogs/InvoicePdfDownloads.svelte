<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import * as Card from '$lib/components/ui/card';
	import { Download } from '@lucide/svelte';
	import { formatDate } from '$lib/utils/dateUtils';
	import { formatPrice } from '$lib/types/subscription';

	interface Invoice {
		id: string;
		invoiceNumber?: string;
		date: string;
		amount: number;
		currency: string;
		description: string;
	}

	interface Props {
		invoices: Invoice[];
		downloadingInvoiceId: string | null;
		onDownload: (id: string) => void;
	}
	let { invoices, downloadingInvoiceId, onDownload }: Props = $props();
</script>

<Card.Root data-testid="invoice-pdf-downloads">
	<Card.Header>
		<Card.Title class="text-lg">Invoice PDFs</Card.Title>
	</Card.Header>
	<Card.Content>
		<ul class="divide-y">
			{#each invoices as invoice (invoice.id)}
				<li
					class="flex items-center justify-between py-3 gap-4"
					data-testid="invoice-pdf-row"
					data-invoice-id={invoice.id}
				>
					<div class="min-w-0">
						<p class="text-sm font-medium truncate">
							{formatDate(invoice.date)} &middot;
							{formatPrice(invoice.amount, invoice.currency)}
						</p>
						<p class="text-xs text-muted-foreground truncate">
							{invoice.description}
						</p>
					</div>
					<Button
						variant="outline"
						size="sm"
						onclick={() => onDownload(invoice.id)}
						disabled={downloadingInvoiceId === invoice.id}
						data-testid="invoice-pdf-download"
						aria-label={`Download PDF for invoice ${invoice.invoiceNumber || invoice.id}`}
					>
						{#if downloadingInvoiceId === invoice.id}
							<div class="w-4 h-4 border-2 border-current border-t-transparent rounded-full animate-spin mr-2"></div>
							Downloading
						{:else}
							<Download class="w-4 h-4 mr-2" />
							Download PDF
						{/if}
					</Button>
				</li>
			{/each}
		</ul>
	</Card.Content>
</Card.Root>
