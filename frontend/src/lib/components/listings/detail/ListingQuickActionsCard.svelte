<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import Button from '$lib/components/ui/Button.svelte';
  import { Route } from '@lucide/svelte';

  interface Props {
    onScheduleShowing: () => void;
    onRequestSurvey: () => void;
    onFinancingQuote: () => void;
    onTravelOptions: () => void;
    onDownloadPDF: () => void;
  }

  const {
    onScheduleShowing,
    onRequestSurvey,
    onFinancingQuote,
    onTravelOptions,
    onDownloadPDF
  }: Props = $props();
</script>

<Card class="hover:shadow-md transition-shadow duration-300 print:hidden">
  <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Quick Actions</h3>

  <div class="space-y-3">
    <Button onclick={onScheduleShowing} class="w-full" variant="outline">
      Schedule Showing
    </Button>

    <Button onclick={onRequestSurvey} class="w-full" variant="outline">
      Request Survey
    </Button>

    <Button onclick={onFinancingQuote} class="w-full" variant="outline">
      Get Financing Quote
    </Button>

    <Button onclick={onTravelOptions} class="w-full" variant="outline">
      <Route class="w-4 h-4 mr-2" />
      Travel Options
    </Button>

    <Button onclick={onDownloadPDF} class="w-full" variant="outline">
      Download PDF
    </Button>
  </div>
</Card>
