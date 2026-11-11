<script lang="ts">
    import ModelLabRunner from '$lib/components/admin/model-lab/ModelLabRunner.svelte';
    import { AdminPage } from '$lib/components/admin/shell';
</script>

<svelte:head>
	<title>Model lab — SailNexus</title>
</svelte:head>

<AdminPage
    title="Model lab"
    description="Run extraction against N LLM models on the same captured DOM — compare accuracy, latency, and cost."
    breadcrumbs={[{ label: 'Scrapers', href: '/admin/scrapers' }, { label: 'Model lab' }]}
    tabs={[
        { id: 'new', label: 'New run', href: '/admin/scrapers/model-lab/new' },
        { id: 'history', label: 'History', href: '/admin/scrapers/model-lab/history' },
        { id: 'leaderboard', label: 'Leaderboard', href: '/admin/scrapers/model-lab/leaderboard' }
    ]}
    activeTab="new"
>
    <div class="max-w-7xl">
        <ModelLabRunner />
    </div>
</AdminPage>
