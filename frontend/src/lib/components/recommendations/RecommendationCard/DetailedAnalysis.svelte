<script lang="ts">
  import { Brain, Clock, ThumbsUp, ThumbsDown, CheckCircle, AlertTriangle } from '@lucide/svelte';
  import * as Accordion from '$lib/components/ui/accordion';
  import type { BoatRecommendationDto } from '$lib/types/recommendations';

  interface Props {
    recommendation: BoatRecommendationDto;
  }

  let { recommendation }: Props = $props();
</script>

<Accordion.Root type="single" class="w-full">
  <!-- Pros and Cons -->
  <Accordion.Item value="pros-cons">
    <Accordion.Trigger class="text-sm font-medium">
      Pros & Cons Analysis
    </Accordion.Trigger>
    <Accordion.Content class="space-y-3">
      {#if recommendation.pros?.length > 0}
        <div>
          <h5 class="text-sm font-medium text-green-700 dark:text-green-300 mb-2 flex items-center gap-2">
            <ThumbsUp class="w-4 h-4" />
            Strengths
          </h5>
          <ul class="space-y-1">
            {#each recommendation.pros as pro}
              <li class="text-xs text-green-600 dark:text-green-400 flex items-start gap-2">
                <CheckCircle class="w-3 h-3 mt-0.5 flex-shrink-0" />
                {pro}
              </li>
            {/each}
          </ul>
        </div>
      {/if}

      {#if recommendation.cons?.length > 0}
        <div>
          <h5 class="text-sm font-medium text-red-700 dark:text-red-300 mb-2 flex items-center gap-2">
            <ThumbsDown class="w-4 h-4" />
            Considerations
          </h5>
          <ul class="space-y-1">
            {#each recommendation.cons as con}
              <li class="text-xs text-red-600 dark:text-red-400 flex items-start gap-2">
                <AlertTriangle class="w-3 h-3 mt-0.5 flex-shrink-0" />
                {con}
              </li>
            {/each}
          </ul>
        </div>
      {/if}
    </Accordion.Content>
  </Accordion.Item>

  {#if recommendation.aiAnalysis}
    <Accordion.Item value="ai-analysis">
      <Accordion.Trigger class="text-sm font-medium">
        <div class="flex items-center gap-2">
          <Brain class="w-4 h-4" />
          AI Analysis
        </div>
      </Accordion.Trigger>
      <Accordion.Content>
        <div class="prose prose-sm dark:prose-invert max-w-none">
          <p class="text-sm leading-relaxed">{recommendation.aiAnalysis}</p>
        </div>
      </Accordion.Content>
    </Accordion.Item>
  {/if}

  {#if recommendation.timingAdvice}
    <Accordion.Item value="timing">
      <Accordion.Trigger class="text-sm font-medium">
        <div class="flex items-center gap-2">
          <Clock class="w-4 h-4" />
          Timing Insights
        </div>
      </Accordion.Trigger>
      <Accordion.Content>
        <p class="text-sm leading-relaxed">{recommendation.timingAdvice}</p>
      </Accordion.Content>
    </Accordion.Item>
  {/if}
</Accordion.Root>
