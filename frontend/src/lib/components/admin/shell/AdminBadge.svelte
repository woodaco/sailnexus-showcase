<script lang="ts">
	type Tone =
		| 'neutral'
		| 'success'
		| 'warning'
		| 'danger'
		| 'info'
		| 'cyan'
		| 'purple';

	interface Props {
		tone?: Tone;
		size?: 'xs' | 'sm';
		uppercase?: boolean;
		children: import('svelte').Snippet;
	}

	const { tone = 'neutral', size = 'sm', uppercase = false, children }: Props = $props();

	const toneClass = $derived.by(() => {
		switch (tone) {
			case 'success':
				return 'bg-emerald-500/20 text-emerald-200';
			case 'warning':
				return 'bg-amber-500/20 text-amber-200';
			case 'danger':
				return 'bg-red-500/20 text-red-200';
			case 'info':
				return 'bg-sky-500/20 text-sky-200';
			case 'cyan':
				return 'bg-cyan-400/20 text-cyan-200';
			case 'purple':
				return 'bg-indigo-500/20 text-indigo-200';
			default:
				return 'bg-slate-500/20 text-slate-200';
		}
	});

	const sizeClass = $derived(size === 'xs' ? 'text-[9px] px-1 py-0.5' : 'text-[10px] px-1.5 py-0.5');
</script>

<span
	class="inline-flex items-center rounded font-semibold {toneClass} {sizeClass}"
	class:uppercase
>
	{@render children()}
</span>
