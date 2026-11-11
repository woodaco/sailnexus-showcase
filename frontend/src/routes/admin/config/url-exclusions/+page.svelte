<script lang="ts">
	import { onMount } from 'svelte';
	import { AdminPage } from '$lib/components/admin/shell';
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import * as Dialog from '$lib/components/ui/dialog';
	import * as Card from '$lib/components/ui/card';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import {
		URL_EXCLUSION_RULE_TYPES,
		type UrlExclusionRule,
		type UrlExclusionRuleType,
		type CreateUrlExclusionRuleRequest
	} from '$lib/types/urlExclusionRule';
	import { Plus, Pencil, Trash2, Globe, Filter, Shield, RefreshCw } from '@lucide/svelte';

	let rules = $state<UrlExclusionRule[]>([]);
	let loading = $state(false);
	let saving = $state(false);
	let includeInactive = $state(false);

	let showDialog = $state(false);
	let dialogMode = $state<'create' | 'edit'>('create');
	let editingId = $state<number | null>(null);

	let showDeleteDialog = $state(false);
	let pendingDelete = $state<UrlExclusionRule | null>(null);

	let form = $state<CreateUrlExclusionRuleRequest>({
		domain: null,
		ruleType: 'keyword',
		pattern: '',
		reason: null,
		isActive: true,
		priority: 100
	});

	let filterText = $state('');
	let filterType = $state<UrlExclusionRuleType | 'all'>('all');

	const filtered = $derived.by(() => {
		const q = filterText.trim().toLowerCase();
		return rules.filter((r) => {
			if (filterType !== 'all' && r.ruleType !== filterType) return false;
			if (!q) return true;
			return (
				r.pattern.toLowerCase().includes(q) ||
				(r.domain ?? '').toLowerCase().includes(q) ||
				(r.reason ?? '').toLowerCase().includes(q)
			);
		});
	});

	const stats = $derived.by(() => {
		const total = rules.length;
		const active = rules.filter((r) => r.isActive).length;
		const globals = rules.filter((r) => r.domain === null).length;
		const perDomain = total - globals;
		return { total, active, globals, perDomain };
	});

	onMount(() => {
		loadRules();
	});

	async function loadRules() {
		loading = true;
		try {
			const response = await apiService.get<UrlExclusionRule[] | { items: UrlExclusionRule[] }>(
				`/api/url-exclusion-rules?includeInactive=${includeInactive}`
			);
			if (response.success && response.data) {
				const raw = response.data as unknown;
				rules = Array.isArray(raw)
					? (raw as UrlExclusionRule[])
					: ((raw as { items?: UrlExclusionRule[] })?.items ?? []);
			}
		} catch (err) {
			notifications.add({
				title: 'Load failed',
				message: 'Could not load URL exclusion rules',
				type: 'error'
			});
		} finally {
			loading = false;
		}
	}

	function openCreateDialog() {
		dialogMode = 'create';
		editingId = null;
		form = {
			domain: null,
			ruleType: 'keyword',
			pattern: '',
			reason: null,
			isActive: true,
			priority: 100
		};
		showDialog = true;
	}

	function openEditDialog(rule: UrlExclusionRule) {
		dialogMode = 'edit';
		editingId = rule.id;
		form = {
			domain: rule.domain,
			ruleType: rule.ruleType,
			pattern: rule.pattern,
			reason: rule.reason,
			isActive: rule.isActive,
			priority: rule.priority
		};
		showDialog = true;
	}

	async function saveRule() {
		if (!form.pattern?.trim()) {
			notifications.add({
				title: 'Pattern required',
				message: 'Every rule needs a pattern',
				type: 'error'
			});
			return;
		}
		saving = true;
		try {
			const payload = {
				...form,
				domain: form.domain?.trim() ? form.domain.trim() : null,
				reason: form.reason?.trim() ? form.reason.trim() : null
			};
			if (dialogMode === 'create') {
				const response = await apiService.post<UrlExclusionRule>(
					'/api/url-exclusion-rules',
					payload
				);
				if (response.success && response.data) {
					rules = [...rules, response.data];
					showDialog = false;
					notifications.add({
						title: 'Rule created',
						message: `Added ${payload.ruleType} rule '${payload.pattern}'`,
						type: 'success'
					});
				}
			} else if (editingId !== null) {
				const response = await apiService.put<UrlExclusionRule>(
					`/api/url-exclusion-rules/${editingId}`,
					payload
				);
				if (response.success && response.data) {
					rules = rules.map((r) => (r.id === editingId ? response.data! : r));
					showDialog = false;
					notifications.add({ title: 'Rule updated', message: '', type: 'success' });
				}
			}
		} catch (err) {
			notifications.add({
				title: 'Save failed',
				message: 'Could not save rule',
				type: 'error'
			});
		} finally {
			saving = false;
		}
	}

	function confirmDelete(rule: UrlExclusionRule) {
		pendingDelete = rule;
		showDeleteDialog = true;
	}

	async function deleteRule() {
		if (!pendingDelete) return;
		try {
			const response = await apiService.delete<void>(
				`/api/url-exclusion-rules/${pendingDelete.id}`
			);
			if (response.success) {
				rules = rules.filter((r) => r.id !== pendingDelete!.id);
				notifications.add({ title: 'Rule deleted', message: '', type: 'success' });
			}
		} catch (err) {
			notifications.add({
				title: 'Delete failed',
				message: 'Could not delete rule',
				type: 'error'
			});
		} finally {
			pendingDelete = null;
			showDeleteDialog = false;
		}
	}

	async function toggleActive(rule: UrlExclusionRule) {
		try {
			const response = await apiService.put<UrlExclusionRule>(
				`/api/url-exclusion-rules/${rule.id}`,
				{ isActive: !rule.isActive }
			);
			if (response.success && response.data) {
				rules = rules.map((r) => (r.id === rule.id ? response.data! : r));
			}
		} catch (err) {
			notifications.add({
				title: 'Toggle failed',
				message: 'Could not toggle rule',
				type: 'error'
			});
		}
	}
</script>

<svelte:head>
	<title>URL exclusions — SailNexus</title>
</svelte:head>

<AdminPage
	title="URL exclusion rules"
	description="Patterns the crawl frontier drops before LLM scoring. Global rules apply to every site; per-domain rules only apply to their host."
>
	{#snippet actions()}
		<Button variant="outline" size="sm" onclick={loadRules} disabled={loading}>
			<RefreshCw class="h-4 w-4 sm:mr-2 {loading ? 'animate-spin' : ''}" />
			<span class="hidden sm:inline">Refresh</span>
		</Button>
		<Button size="sm" onclick={openCreateDialog}>
			<Plus class="h-4 w-4 sm:mr-2" />
			<span class="hidden sm:inline">New rule</span>
		</Button>
	{/snippet}

<div class="space-y-6">

	<div class="grid grid-cols-4 gap-4">
		<Card.Root>
			<Card.Content class="pt-6">
				<div class="text-sm text-muted-foreground">Total rules</div>
				<div class="text-2xl font-bold">{stats.total}</div>
			</Card.Content>
		</Card.Root>
		<Card.Root>
			<Card.Content class="pt-6">
				<div class="text-sm text-muted-foreground">Active</div>
				<div class="text-2xl font-bold text-green-600">{stats.active}</div>
			</Card.Content>
		</Card.Root>
		<Card.Root>
			<Card.Content class="pt-6">
				<div class="text-sm text-muted-foreground">Global</div>
				<div class="text-2xl font-bold">{stats.globals}</div>
			</Card.Content>
		</Card.Root>
		<Card.Root>
			<Card.Content class="pt-6">
				<div class="text-sm text-muted-foreground">Per-domain</div>
				<div class="text-2xl font-bold">{stats.perDomain}</div>
			</Card.Content>
		</Card.Root>
	</div>

	<Card.Root>
		<Card.Header>
			<div class="flex items-center gap-4">
				<div class="flex-1">
					<Label for="filter-text">Search</Label>
					<Input
						id="filter-text"
						bind:value={filterText}
						placeholder="Search by pattern, domain, or reason..."
					/>
				</div>
				<div>
					<Label for="filter-type">Rule type</Label>
					<select
						id="filter-type"
						bind:value={filterType}
						class="h-10 w-48 rounded-md border bg-background px-3 text-sm"
					>
						<option value="all">All types</option>
						{#each URL_EXCLUSION_RULE_TYPES as t}
							<option value={t.value}>{t.label}</option>
						{/each}
					</select>
				</div>
				<div class="flex items-center gap-2 pt-6">
					<Switch id="include-inactive" bind:checked={includeInactive} onCheckedChange={loadRules} />
					<Label for="include-inactive">Include inactive</Label>
				</div>
			</div>
		</Card.Header>
		<Card.Content>
			{#if loading}
				<div class="text-center text-muted-foreground py-8">Loading rules...</div>
			{:else if filtered.length === 0}
				<div class="text-center text-muted-foreground py-8">
					No rules match the current filter.
				</div>
			{:else}
				<div class="space-y-2">
					{#each filtered as rule (rule.id)}
						<div
							class="flex items-center justify-between rounded-lg border p-3 hover:bg-muted/50"
						>
							<div class="flex items-center gap-3 flex-1 min-w-0">
								<Badge variant={rule.isActive ? 'default' : 'secondary'}>
									{rule.isActive ? 'Active' : 'Inactive'}
								</Badge>
								<Badge variant="outline">{rule.ruleType}</Badge>
								{#if rule.domain}
									<Badge variant="outline" class="gap-1">
										<Globe class="h-3 w-3" />
										{rule.domain}
									</Badge>
								{:else}
									<Badge variant="outline" class="gap-1">
										<Filter class="h-3 w-3" />
										Global
									</Badge>
								{/if}
								<code class="text-sm font-mono truncate flex-1">{rule.pattern}</code>
								{#if rule.reason}
									<span class="text-xs text-muted-foreground truncate max-w-xs"
										>{rule.reason}</span
									>
								{/if}
							</div>
							<div class="flex items-center gap-2">
								<Switch
									checked={rule.isActive}
									onCheckedChange={() => toggleActive(rule)}
								/>
								<Button variant="ghost" size="sm" onclick={() => openEditDialog(rule)}>
									<Pencil class="h-4 w-4" />
								</Button>
								<Button
									variant="ghost"
									size="sm"
									onclick={() => confirmDelete(rule)}
								>
									<Trash2 class="h-4 w-4 text-destructive" />
								</Button>
							</div>
						</div>
					{/each}
				</div>
			{/if}
		</Card.Content>
	</Card.Root>
</div>
</AdminPage>

<Dialog.Root bind:open={showDialog}>
	<Dialog.Content class="max-w-2xl">
		<Dialog.Header>
			<Dialog.Title>{dialogMode === 'create' ? 'Create' : 'Edit'} URL exclusion rule</Dialog.Title>
			<Dialog.Description>
				Patterns matched here are dropped before any LLM scoring. Leave domain empty for a
				global rule.
			</Dialog.Description>
		</Dialog.Header>
		<div class="space-y-4">
			<div class="space-y-2">
				<Label for="rule-type">Rule type</Label>
				<select
					id="rule-type"
					bind:value={form.ruleType}
					class="h-10 w-full rounded-md border bg-background px-3 text-sm"
				>
					{#each URL_EXCLUSION_RULE_TYPES as t}
						<option value={t.value}>{t.label}</option>
					{/each}
				</select>
			</div>
			<div class="space-y-2">
				<Label for="pattern">Pattern</Label>
				<Input
					id="pattern"
					bind:value={form.pattern}
					placeholder={form.ruleType === 'keyword' ? 'login' : '/login'}
				/>
				<p class="text-xs text-muted-foreground">
					{#if form.ruleType === 'keyword'}
						Case-insensitive substring match on the URL path.
					{:else if form.ruleType === 'path_pattern'}
						Regex matched against the URL path (e.g. <code>/about/?$</code>).
					{:else}
						Regex matched against the full URL.
					{/if}
				</p>
			</div>
			<div class="space-y-2">
				<Label for="domain">Domain (optional)</Label>
				<Input id="domain" bind:value={form.domain} placeholder="yachtworld.com (leave empty for global)" />
			</div>
			<div class="space-y-2">
				<Label for="reason">Reason</Label>
				<Input id="reason" bind:value={form.reason} placeholder="Why this rule exists" />
			</div>
			<div class="grid grid-cols-2 gap-4">
				<div class="space-y-2">
					<Label for="priority">Priority</Label>
					<Input id="priority" type="number" bind:value={form.priority} />
				</div>
				<div class="flex items-center gap-2 pt-6">
					<Switch id="is-active" bind:checked={form.isActive} />
					<Label for="is-active">Active</Label>
				</div>
			</div>
		</div>
		<Dialog.Footer>
			<Button variant="outline" onclick={() => (showDialog = false)}>Cancel</Button>
			<Button onclick={saveRule} disabled={saving}>
				{saving ? 'Saving...' : dialogMode === 'create' ? 'Create' : 'Save'}
			</Button>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>

<AlertDialog.Root bind:open={showDeleteDialog}>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>Delete this rule?</AlertDialog.Title>
			<AlertDialog.Description>
				{pendingDelete
					? `The ${pendingDelete.ruleType} rule '${pendingDelete.pattern}' will be permanently removed.`
					: ''}
			</AlertDialog.Description>
		</AlertDialog.Header>
		<AlertDialog.Footer>
			<AlertDialog.Cancel>Cancel</AlertDialog.Cancel>
			<AlertDialog.Action onclick={deleteRule}>Delete</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
