<script lang="ts">
  import { Input } from '$lib/components/ui/input';
  import { Label } from '$lib/components/ui/label';

  interface Props {
    label: string;
    min: number;
    max: number;
    step?: number;
    value: [number, number];
    onChange?: (value: [number, number]) => void;
    formatter?: (n: number) => string;
  }

  let {
    label,
    min,
    max,
    step = 1,
    value = $bindable([0, 0]),
    onChange,
    formatter = (n: number) => String(n),
  }: Props = $props();

  // Clamp helper keeps slider + numeric inputs synchronized
  function clamp(n: number, lo: number, hi: number): number {
    if (Number.isNaN(n)) return lo;
    return Math.min(Math.max(n, lo), hi);
  }

  function setLow(next: number) {
    const lo = clamp(next, min, max);
    const hi = Math.max(lo, value[1]);
    value = [lo, hi];
    onChange?.(value);
  }

  function setHigh(next: number) {
    const hi = clamp(next, min, max);
    const lo = Math.min(hi, value[0]);
    value = [lo, hi];
    onChange?.(value);
  }

  let lowText = $derived(String(value[0]));
  let highText = $derived(String(value[1]));

  function onLowSlider(event: Event) {
    setLow(Number((event.currentTarget as HTMLInputElement).value));
  }
  function onHighSlider(event: Event) {
    setHigh(Number((event.currentTarget as HTMLInputElement).value));
  }
  function onLowInput(event: Event) {
    setLow(Number((event.currentTarget as HTMLInputElement).value));
  }
  function onHighInput(event: Event) {
    setHigh(Number((event.currentTarget as HTMLInputElement).value));
  }
</script>

<div class="space-y-3">
  <div class="flex items-center justify-between text-sm">
    <Label>{label}</Label>
    <span class="text-neutral-500">
      {formatter(value[0])} – {formatter(value[1])}
    </span>
  </div>

  <div class="grid grid-cols-2 gap-2">
    <div class="space-y-1">
      <Label class="text-xs text-neutral-500" for="{label}-low">Min</Label>
      <Input
        id="{label}-low"
        type="number"
        {min}
        {max}
        {step}
        value={lowText}
        oninput={onLowInput}
      />
    </div>
    <div class="space-y-1">
      <Label class="text-xs text-neutral-500" for="{label}-high">Max</Label>
      <Input
        id="{label}-high"
        type="number"
        {min}
        {max}
        {step}
        value={highText}
        oninput={onHighInput}
      />
    </div>
  </div>

  <div class="space-y-2">
    <input
      type="range"
      class="w-full accent-blue-500"
      aria-label="{label} minimum"
      {min}
      {max}
      {step}
      value={value[0]}
      oninput={onLowSlider}
    />
    <input
      type="range"
      class="w-full accent-blue-500"
      aria-label="{label} maximum"
      {min}
      {max}
      {step}
      value={value[1]}
      oninput={onHighSlider}
    />
  </div>
</div>
