<script lang="ts">
    import ExtractionPipelineView from '$lib/components/admin/scrapers/extraction/ExtractionPipelineView.svelte';
    import { AdminPage } from '$lib/components/admin/shell';
</script>

<svelte:head>
    <title>Extraction pipeline — SailNexus</title>
</svelte:head>

<AdminPage
    title="Extraction pipeline"
    description="Inspect and replay extraction runs"
    breadcrumbs={[{ label: 'Scrapers', href: '/admin/scrapers' }, { label: 'Extraction pipeline' }]}
>
    <ExtractionPipelineView />
</AdminPage>
