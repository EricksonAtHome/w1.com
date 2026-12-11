<script lang="ts">
  export let values: number[];
  export let width = 120;
  export let height = 36;

  $: min = Math.min(...values);
  $: max = Math.max(...values);
  $: span = max - min || 1;
  $: points = values
    .map((v, i) => `${((i / Math.max(values.length - 1, 1)) * width).toFixed(1)},${(height - 2 - ((v - min) / span) * (height - 4)).toFixed(1)}`)
    .join(' ');
  $: up = values.length > 1 && values[values.length - 1] >= values[0];
</script>

{#if values.length > 1}
  <svg class="spark" class:up viewBox="0 0 {width} {height}" width={width} height={height} preserveAspectRatio="none" aria-hidden="true">
    <polyline {points} fill="none" stroke-width="1.75" stroke-linejoin="round" stroke-linecap="round" vector-effect="non-scaling-stroke" />
  </svg>
{/if}

<style>
  .spark {
    display: block;
    max-width: 100%;
  }

  polyline {
    stroke: var(--mk-down);
  }

  .up polyline {
    stroke: var(--mk-up);
  }
</style>
