<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import * as Card from '$lib/components/ui/card';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import SubsectionHeader from '$lib/components/ui/subsection-header.svelte';
	import { Globe, XCircle } from '@lucide/svelte';
	import type {
		ToolCallingConfiguration,
		ForumSourceConfig,
		PublicationSourceConfig
	} from '$lib/types/toolCallingConfiguration';

	interface Props {
		config: ToolCallingConfiguration;
		forumSources: ForumSourceConfig[];
		publicationSources: PublicationSourceConfig[];
		onAddForumSource: () => void;
		onRemoveForumSource: (index: number) => void;
		onAddPublicationSource: () => void;
		onRemovePublicationSource: (index: number) => void;
		onUpdateJsonSources: () => void;
	}

	let {
		config = $bindable(),
		forumSources = $bindable(),
		publicationSources = $bindable(),
		onAddForumSource,
		onRemoveForumSource,
		onAddPublicationSource,
		onRemovePublicationSource,
		onUpdateJsonSources
	}: Props = $props();
</script>

<ConfigSection id="source-config" title="Source Configuration" number={3} color="purple" icon={Globe}>
	<div class="space-y-6">
		<SubsectionHeader title="Forum Domains" />
		<div class="space-y-2">
			<Label>Forum Domains (comma-separated)</Label>
			<Textarea
				bind:value={config.forumDomains}
				placeholder="cruisersforum.com,sailnet.com,sailinganarchy.com"
				rows={3}
			/>
			<p class="text-xs text-muted-foreground">
				Domains to search for sailing forum discussions
			</p>
		</div>

		<!-- Advanced Forum Sources -->
		<div class="space-y-4">
			<div class="flex items-center justify-between">
				<Label class="text-base">Detailed Forum Sources (Optional)</Label>
				<Button variant="outline" size="sm" onclick={onAddForumSource}>
					Add Source
				</Button>
			</div>
			{#each forumSources as source, index}
				<Card.Root>
					<Card.Content class="py-4">
						<div class="grid grid-cols-4 gap-4">
							<div class="space-y-1">
								<Label class="text-xs">Domain</Label>
								<Input
									bind:value={source.domain}
									placeholder="cruisersforum.com"
									onchange={onUpdateJsonSources}
								/>
							</div>
							<div class="space-y-1">
								<Label class="text-xs">Name</Label>
								<Input
									bind:value={source.name}
									placeholder="Cruisers Forum"
									onchange={onUpdateJsonSources}
								/>
							</div>
							<div class="space-y-1">
								<Label class="text-xs">Focus</Label>
								<Input
									bind:value={source.focus}
									placeholder="Cruising discussions"
									onchange={onUpdateJsonSources}
								/>
							</div>
							<div class="flex items-end">
								<Button
									variant="ghost"
									size="icon"
									onclick={() => onRemoveForumSource(index)}
								>
									<XCircle class="w-4 h-4 text-destructive" />
								</Button>
							</div>
						</div>
					</Card.Content>
				</Card.Root>
			{/each}
		</div>

		<SubsectionHeader title="Publication Domains" />
		<div class="space-y-2">
			<Label>Publication Domains (comma-separated)</Label>
			<Textarea
				bind:value={config.publicationDomains}
				placeholder="practical-sailor.com,sailmagazine.com,cruisingworld.com"
				rows={3}
			/>
			<p class="text-xs text-muted-foreground">
				Domains to search for professional boat reviews and articles
			</p>
		</div>

		<!-- Advanced Publication Sources -->
		<div class="space-y-4">
			<div class="flex items-center justify-between">
				<Label class="text-base">Detailed Publication Sources (Optional)</Label>
				<Button variant="outline" size="sm" onclick={onAddPublicationSource}>
					Add Source
				</Button>
			</div>
			{#each publicationSources as source, index}
				<Card.Root>
					<Card.Content class="py-4">
						<div class="grid grid-cols-4 gap-4">
							<div class="space-y-1">
								<Label class="text-xs">Domain</Label>
								<Input
									bind:value={source.domain}
									placeholder="practical-sailor.com"
									onchange={onUpdateJsonSources}
								/>
							</div>
							<div class="space-y-1">
								<Label class="text-xs">Name</Label>
								<Input
									bind:value={source.name}
									placeholder="Practical Sailor"
									onchange={onUpdateJsonSources}
								/>
							</div>
							<div class="space-y-1">
								<Label class="text-xs">Focus</Label>
								<Input
									bind:value={source.focus}
									placeholder="Detailed boat reviews"
									onchange={onUpdateJsonSources}
								/>
							</div>
							<div class="flex items-end">
								<Button
									variant="ghost"
									size="icon"
									onclick={() => onRemovePublicationSource(index)}
								>
									<XCircle class="w-4 h-4 text-destructive" />
								</Button>
							</div>
						</div>
					</Card.Content>
				</Card.Root>
			{/each}
		</div>

		<SubsectionHeader title="Market Data Domains" />
		<div class="space-y-2">
			<Label>Market Domains (comma-separated)</Label>
			<Textarea
				bind:value={config.marketDomains}
				placeholder="yachtworld.com,boats.com,sailboatlistings.com"
				rows={3}
			/>
			<p class="text-xs text-muted-foreground">
				Domains to search for current market listings and pricing
			</p>
		</div>
	</div>
</ConfigSection>
