<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import { LifeBuoy, Mail, BookOpen, MessageSquare } from '@lucide/svelte';
  import SeoHead from '$lib/components/common/SeoHead.svelte';
</script>

<SeoHead
  title="Support — SailNexus"
  description="Get help with your SailNexus account, billing, alerts, or the AI-powered search experience."
  canonicalPath="/support"
/>

<div class="container-wide py-8 max-w-5xl">
  <div class="mb-8">
    <h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font">Support</h1>
    <p class="text-neutral-600 dark:text-neutral-300 mt-2">
      We're here to help — pick the lane that fits your question.
    </p>
  </div>

  <div class="grid gap-6 md:grid-cols-2">
    <Card>
      <div class="p-6">
        <div class="flex items-center space-x-2 mb-2">
          <Mail class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
          <h2 class="font-semibold text-neutral-900 dark:text-white">Email support</h2>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-300 mb-3">
          The fastest way to reach a human. Average response within one business day.
        </p>
        <a
          href="mailto:support@sailnexus.com"
          class="inline-flex items-center gap-2 text-sm text-ocean-600 dark:text-ocean-400 hover:underline"
        >
          support@sailnexus.com
        </a>
      </div>
    </Card>

    <Card>
      <div class="p-6">
        <div class="flex items-center space-x-2 mb-2">
          <MessageSquare class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
          <h2 class="font-semibold text-neutral-900 dark:text-white">Contact form</h2>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-300 mb-3">
          Prefer a form? Our contact page sorts your message by topic.
        </p>
        <a
          href="/contact"
          class="inline-flex items-center gap-2 text-sm text-ocean-600 dark:text-ocean-400 hover:underline"
        >
          Open the contact form
        </a>
      </div>
    </Card>

    <Card>
      <div class="p-6">
        <div class="flex items-center space-x-2 mb-2">
          <BookOpen class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
          <h2 class="font-semibold text-neutral-900 dark:text-white">FAQ</h2>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-300 mb-3">
          Quick answers to the questions we hear most often.
        </p>
        <a
          href="/faq"
          class="inline-flex items-center gap-2 text-sm text-ocean-600 dark:text-ocean-400 hover:underline"
        >
          Browse the FAQ
        </a>
      </div>
    </Card>

    <Card>
      <div class="p-6">
        <div class="flex items-center space-x-2 mb-2">
          <LifeBuoy class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
          <h2 class="font-semibold text-neutral-900 dark:text-white">Help center</h2>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-300 mb-3">
          Quick-start tips, common workflows, and how-tos.
        </p>
        <a
          href="/help"
          class="inline-flex items-center gap-2 text-sm text-ocean-600 dark:text-ocean-400 hover:underline"
        >
          Open the help center
        </a>
      </div>
    </Card>
  </div>

  <Card>
    <div class="p-6 mt-6">
      <h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-3">
        When to use which lane
      </h2>
      <div class="prose prose-neutral dark:prose-invert max-w-none">
        <ul>
          <li>
            <strong>Account or billing question?</strong> Email
            <a href="mailto:support@sailnexus.com">support@sailnexus.com</a>
            — please include the email address on the account.
          </li>
          <li>
            <strong>"How do I…" question?</strong> Start with the <a href="/faq">FAQ</a> or
            the <a href="/help">help center</a>.
          </li>
          <li>
            <strong>Found a bug or wrong data?</strong> Use the
            <a href="/contact">contact form</a> with the listing URL and a screenshot if
            you have one. We feed every bug report into the daily triage queue.
          </li>
          <li>
            <strong>Press, partnerships, or enterprise?</strong> Email
            <a href="mailto:sales@sailnexus.com">sales@sailnexus.com</a>.
          </li>
        </ul>
      </div>
    </div>
  </Card>
</div>
