<script lang="ts">
  /**
   * Multi-choice quiz player for atlas codex entries. Walks the user
   * through questions one at a time, submits the full set at the end,
   * and shows per-question explanations with the correct answer.
   *
   * On passing score, the parent's onComplete callback fires and the
   * reader updates its UI to reflect mastery.
   */
  import { fade, fly } from 'svelte/transition';
  import {
    Star,
    CheckCircle2,
    XCircle,
    Loader2,
    Sparkles,
    ArrowRight,
    RotateCcw
  } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';
  import { logger } from '$lib/utils/logger';
  import { notifications } from '$lib/stores/toastStore.svelte';
  import type {
    QuizDto,
    QuizGradeResultDto,
    QuizSubmissionDto
  } from '$lib/types/atlas';

  interface Props {
    quiz: QuizDto;
    onComplete?: (result: QuizGradeResultDto) => void;
  }

  let { quiz, onComplete }: Props = $props();

  const ASCII_UPPERCASE_A = 65;

  let currentIdx = $state(0);
  let answers = $state<Record<number, number>>({});
  let grading = $state(false);
  let result = $state<QuizGradeResultDto | null>(null);

  const currentQuestion = $derived(quiz.questions[currentIdx]);
  const isLastQuestion = $derived(currentIdx === quiz.questions.length - 1);
  const hasAnsweredCurrent = $derived(
    currentQuestion ? currentQuestion.id in answers : false
  );
  const progressPct = $derived(
    quiz.questions.length > 0
      ? Math.round(((currentIdx + 1) / quiz.questions.length) * 100)
      : 0
  );

  function selectChoice(questionId: number, choiceIdx: number) {
    answers = { ...answers, [questionId]: choiceIdx };
  }

  function goNext() {
    if (!isLastQuestion) {
      currentIdx += 1;
    }
  }

  function goBack() {
    if (currentIdx > 0) {
      currentIdx -= 1;
    }
  }

  async function submit() {
    if (grading) return;
    grading = true;
    try {
      const submission: QuizSubmissionDto = { answers };
      const resp = await apiService.gradeAtlasQuiz(quiz.slug, submission);
      if (resp.success && resp.data) {
        result = resp.data;
        onComplete?.(resp.data);
      } else {
        notifications.add({
          type: 'error',
          title: 'Grading failed',
          message: 'Could not grade your quiz. Please try again.'
        });
      }
    } catch (err) {
      logger.error('Quiz grading failed', err);
      notifications.add({
        type: 'error',
        title: 'Grading failed',
        message: 'Could not reach the grading service. Please try again.'
      });
    } finally {
      grading = false;
    }
  }

  function retry() {
    answers = {};
    currentIdx = 0;
    result = null;
  }
</script>

<section class="rounded-2xl border-2 border-coral-200 dark:border-coral-900 bg-gradient-to-br from-coral-50/50 to-sunset-50/50 dark:from-coral-950/20 dark:to-sunset-950/20 p-6" in:fly={{ y: 8, duration: 400 }}>
  {#if !result}
    <!-- Header + progress -->
    <div class="flex items-start justify-between gap-4 mb-5">
      <div>
        <h3 class="text-lg font-semibold text-neutral-900 dark:text-white maritime-font flex items-center gap-2">
          <Star class="w-5 h-5 text-sunset-500" />
          {quiz.title}
        </h3>
        <p class="text-xs text-neutral-600 dark:text-neutral-400 mt-0.5">
          Question {currentIdx + 1} of {quiz.questions.length} · Pass at {quiz.passingScorePct}%
        </p>
      </div>
      <div class="text-xs text-neutral-500 dark:text-neutral-400">
        {Object.keys(answers).length} / {quiz.questions.length} answered
      </div>
    </div>

    <div class="h-1.5 w-full bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden mb-6">
      <div
        class="h-full bg-gradient-to-r from-coral-500 to-sunset-500 transition-all duration-300"
        style="width: {progressPct}%"
      ></div>
    </div>

    <!-- Question -->
    {#if currentQuestion}
      {#key currentQuestion.id}
        <div in:fly={{ x: 10, duration: 300 }} class="space-y-5">
          <p class="text-base text-neutral-900 dark:text-white font-medium leading-relaxed">
            {currentQuestion.prompt}
          </p>

          {#if currentQuestion.imageUrl}
            <img
              src={currentQuestion.imageUrl}
              alt="Question illustration"
              class="rounded-xl max-h-64 mx-auto"
            />
          {/if}

          <div class="space-y-2">
            {#each currentQuestion.choices as choice, idx}
              {@const selected = answers[currentQuestion.id] === idx}
              <button
                type="button"
                role="radio"
                aria-checked={selected}
                aria-label={`Answer ${String.fromCharCode(ASCII_UPPERCASE_A + idx)}: ${choice}`}
                onclick={() => selectChoice(currentQuestion.id, idx)}
                class="w-full text-left px-4 py-3 rounded-xl border-2 transition-all duration-150
                  {selected
                    ? 'border-coral-500 bg-coral-100 dark:bg-coral-900/40 text-coral-900 dark:text-coral-100 shadow-md'
                    : 'border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 text-neutral-700 dark:text-neutral-300 hover:border-coral-300 dark:hover:border-coral-700 hover:bg-neutral-50 dark:hover:bg-neutral-800'}"
              >
                <span class="inline-block w-6 h-6 rounded-full border-2 mr-3 text-center text-xs leading-[1.25rem] font-bold
                  {selected
                    ? 'border-coral-600 bg-coral-500 text-white'
                    : 'border-neutral-300 dark:border-neutral-700 text-neutral-400'}">
                  {String.fromCharCode(ASCII_UPPERCASE_A + idx)}
                </span>
                {choice}
              </button>
            {/each}
          </div>
        </div>
      {/key}
    {/if}

    <!-- Navigation -->
    <div class="flex items-center justify-between gap-3 mt-6">
      <button
        type="button"
        onclick={goBack}
        disabled={currentIdx === 0}
        class="px-4 py-2 rounded-xl text-sm text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800 disabled:opacity-30 disabled:cursor-not-allowed transition-colors"
      >
        Back
      </button>

      {#if isLastQuestion}
        <button
          type="button"
          onclick={submit}
          disabled={!hasAnsweredCurrent || grading}
          class="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl bg-gradient-to-r from-coral-500 to-sunset-500 text-white font-medium shadow-md hover:shadow-lg hover:-translate-y-0.5 transition-all disabled:opacity-50 disabled:cursor-not-allowed"
        >
          {#if grading}
            <Loader2 class="w-4 h-4 animate-spin" />
            Grading…
          {:else}
            <Star class="w-4 h-4" />
            Submit Quiz
          {/if}
        </button>
      {:else}
        <button
          type="button"
          onclick={goNext}
          disabled={!hasAnsweredCurrent}
          class="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl bg-gradient-to-r from-ocean-600 to-aqua-500 text-white font-medium shadow-md hover:shadow-lg hover:-translate-y-0.5 transition-all disabled:opacity-50 disabled:cursor-not-allowed"
        >
          Next
          <ArrowRight class="w-4 h-4" />
        </button>
      {/if}
    </div>
  {:else}
    <!-- Results -->
    <div class="space-y-6" in:fade>
      <div class="text-center">
        {#if result.passed}
          <div class="w-16 h-16 rounded-full bg-gradient-to-br from-sunset-400 to-coral-500 mx-auto flex items-center justify-center mb-3 shadow-lg">
            <Sparkles class="w-8 h-8 text-white" />
          </div>
          <h3 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font">
            {result.didMasterEntry ? 'Mastered!' : 'Passed!'}
          </h3>
          <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
            {result.scorePct}% — {result.correctAnswers} of {result.totalQuestions} correct
          </p>
          {#if result.xpAwarded > 0}
            <div class="inline-flex items-center gap-2 mt-4 px-4 py-2 rounded-full bg-gradient-to-r from-sunset-100 to-coral-100 dark:from-sunset-950/40 dark:to-coral-950/40">
              <Sparkles class="w-4 h-4 text-sunset-600 dark:text-sunset-400" />
              <span class="text-sm font-semibold text-sunset-700 dark:text-sunset-300">
                +{result.xpAwarded} XP mastery bonus
              </span>
            </div>
          {/if}
        {:else}
          <div class="w-16 h-16 rounded-full bg-neutral-200 dark:bg-neutral-800 mx-auto flex items-center justify-center mb-3">
            <RotateCcw class="w-8 h-8 text-neutral-500 dark:text-neutral-400" />
          </div>
          <h3 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font">
            Not quite
          </h3>
          <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
            {result.scorePct}% — pass at {result.passingScorePct}%. Review and try again.
          </p>
        {/if}
      </div>

      <!-- Per-question feedback -->
      <div class="space-y-3">
        {#each result.answers as answer, i}
          <div class="rounded-xl border p-4
            {answer.isCorrect
              ? 'border-emerald-200 dark:border-emerald-900 bg-emerald-50/50 dark:bg-emerald-950/20'
              : 'border-coral-200 dark:border-coral-900 bg-coral-50/50 dark:bg-coral-950/20'}"
          >
            <div class="flex items-start gap-3">
              {#if answer.isCorrect}
                <CheckCircle2 class="w-5 h-5 text-emerald-600 dark:text-emerald-400 flex-shrink-0 mt-0.5" />
              {:else}
                <XCircle class="w-5 h-5 text-coral-600 dark:text-coral-400 flex-shrink-0 mt-0.5" />
              {/if}
              <div class="flex-1 min-w-0">
                <p class="text-sm font-medium text-neutral-900 dark:text-white mb-1">
                  {answer.prompt}
                </p>
                {#if answer.explanation}
                  <p class="text-sm text-neutral-600 dark:text-neutral-400 italic mt-2">
                    {answer.explanation}
                  </p>
                {/if}
              </div>
            </div>
          </div>
        {/each}
      </div>

      {#if !result.passed}
        <button
          type="button"
          onclick={retry}
          class="w-full inline-flex items-center justify-center gap-2 px-5 py-3 rounded-xl bg-gradient-to-r from-ocean-600 to-aqua-500 text-white font-medium shadow-md hover:shadow-lg transition-all"
        >
          <RotateCcw class="w-4 h-4" />
          Try Again
        </button>
      {/if}
    </div>
  {/if}
</section>
