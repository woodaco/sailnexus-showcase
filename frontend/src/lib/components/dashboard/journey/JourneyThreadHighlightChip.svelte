<script lang="ts">
	interface Props {
		title: string;
		onExit: () => void;
	}
	let { title, onExit }: Props = $props();
</script>

<div class="absolute top-4 left-1/2 -translate-x-1/2 z-[460] pointer-events-auto">
	<div
		class="flex items-center gap-2 px-3 py-1.5 rounded-full
			bg-violet-600/90 border border-violet-300/40 backdrop-blur-sm
			shadow-[0_4px_20px_rgba(139,92,246,0.4)]"
	>
		<span class="text-xs uppercase tracking-wider text-violet-100 font-bold">
			Highlighting
		</span>
		<span class="text-xs font-bold text-white truncate max-w-[200px]">
			{title}
		</span>
		<button
			type="button"
			onclick={onExit}
			class="ml-1 w-5 h-5 rounded-full bg-white/15 hover:bg-white/30 text-white text-xs font-bold
				transition-colors flex items-center justify-center"
			aria-label="Clear thread highlight and return to full voyage"
		>
			×
		</button>
	</div>
</div>
