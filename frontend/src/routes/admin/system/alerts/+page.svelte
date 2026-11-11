<script lang="ts">
	import { getContext } from 'svelte';
	import AlertsTab from '../components/AlertsTab.svelte';
	import { ADMIN_SYSTEM_CONTEXT, type AdminSystemContext } from '../context';

	const ctx = getContext<AdminSystemContext>(ADMIN_SYSTEM_CONTEXT);
</script>

<AlertsTab alerts={ctx.alerts} onClearAll={ctx.clearAlerts} onDismiss={ctx.dismissAlert} />
