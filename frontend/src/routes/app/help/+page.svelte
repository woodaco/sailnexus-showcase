<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import * as Accordion from '$lib/components/ui/accordion';
  import { LifeBuoy, Mail, Compass } from '@lucide/svelte';

  const faqItems = [
    {
      value: 'getting-started',
      question: 'How do I get started with SailNexus?',
      answer: 'Create an account and set up your profile with your sailing experience and preferences. Then use the search page to browse thousands of sailboat listings aggregated from multiple marketplaces. You can save favorites, set price alerts, and get AI-powered deal scores to help you find the best boats.'
    },
    {
      value: 'searching',
      question: 'How does boat searching work?',
      answer: 'SailNexus aggregates listings from multiple sailboat marketplaces into one searchable database. Use the search page to filter by make, model, year, price, location, and many other criteria. You can save your searches to quickly re-run them later, and enable notifications for new listings that match your criteria.'
    },
    {
      value: 'price-alerts',
      question: 'How do price alerts work?',
      answer: 'Price alerts notify you when a boat you are watching drops in price, or when new listings match your criteria below a target price. Go to a boat listing and click "Set Price Alert", or visit the Alerts page to create custom alerts. You can receive notifications via email or push notifications on your registered devices.'
    },
    {
      value: 'favorites',
      question: 'How do I save and manage favorite boats?',
      answer: 'Click the heart icon on any boat listing to save it to your favorites. You can view all your saved boats from the Favorites page in your dashboard. Favorites are synced across all your devices, and you can organize them with notes and tags.'
    },
    {
      value: 'subscriptions',
      question: 'What are the different subscription plans?',
      answer: 'SailNexus offers a free tier with basic search and limited favorites, plus premium plans that unlock unlimited searches, advanced AI-powered recommendations, market intelligence reports, deal scoring, and priority notifications. Visit the Pricing page to compare plans and features.'
    },
    {
      value: 'deal-scoring',
      question: 'How does deal scoring work?',
      answer: 'Our AI-powered deal scoring system analyzes each listing against comparable boats on the market, historical pricing data, and market trends. Each boat receives a deal score indicating whether it is priced below, at, or above fair market value. Premium subscribers get detailed breakdowns of the factors contributing to each score.'
    },
    {
      value: 'data-sources',
      question: 'Where does SailNexus get its listings?',
      answer: 'SailNexus continuously scrapes and aggregates listings from major sailboat marketplaces and brokerages. Our scrapers run regularly to ensure listings are up-to-date, and we track price changes and listing removals over time. All listing data is attributed to its original source.'
    },
    {
      value: 'account-security',
      question: 'How do I keep my account secure?',
      answer: 'We recommend enabling two-factor authentication (2FA) from your Settings page under the Security section. Use a strong, unique password and review your active sessions periodically. You can also revoke all other sessions from the Security settings if you suspect unauthorized access.'
    },
    {
      value: 'atlas',
      question: 'What is the Sailing Atlas?',
      answer: 'The Sailing Atlas is an interactive encyclopedia of sailing knowledge built into SailNexus. It covers 15 pillars — from fundamentals and seamanship to navigation, weather, COLREGS, safety, history, and more — with over 150 in-depth chapters, 500+ glossary terms, interactive labs, mastery quizzes, and a 3D constellation visualization. Browse it from the Atlas link in the navigation bar.'
    },
    {
      value: 'atlas-xp',
      question: 'How do I earn XP and advance ranks in the Atlas?',
      answer: 'Every chapter you read earns XP based on its difficulty tier. Passing a mastery quiz doubles the XP. Learning glossary terms (hover any highlighted sailing term on any page for 600ms) earns 2-25 XP depending on rarity. Completing interactive labs awards 100 XP. As your XP grows, you advance through seven ranks: Deckhand, Able Seaman, Bosun, Mate, Skipper, Captain, and Master Mariner. Each rank also requires reading across multiple pillars and completing labs.'
    },
    {
      value: 'glossary-terms',
      question: 'What are the highlighted sailing terms on boat pages?',
      answer: 'When you see a sailing term with a dotted underline on a boat listing, boat model page, or comparison view, hover over it to see its definition. These are glossary terms from the Sailing Atlas. Hovering long enough (about half a second) counts as learning the term and earns you XP toward your atlas rank. This works across the entire app — browse boats and learn sailing vocabulary at the same time.'
    },
    {
      value: 'boat-lore',
      question: 'What is the "Prepare to sail this boat" section?',
      answer: 'On authenticated boat detail pages, you will see a "Prepare to sail this boat" section powered by the Atlas. It matches codex chapters to the specific boat you are viewing — based on its rig type, keel type, hull material, designer, and builder. This gives you a personalized curriculum to understand the boat you are considering.'
    }
  ];
</script>

<svelte:head>
  <title>Help & Support — SailNexus</title>
</svelte:head>

<div class="container-wide py-8">
  <div class="mb-8">
    <h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font">Help & Support</h1>
    <p class="text-neutral-600 dark:text-neutral-300 mt-2">Get help with using SailNexus</p>
  </div>

  <!-- Getting Started Guide -->
  <Card class="mb-8">
    <div class="p-6">
      <div class="flex items-center space-x-3 mb-6">
        <Compass class="w-7 h-7 text-ocean-600 dark:text-ocean-400" />
        <h2 class="text-xl font-semibold text-neutral-900 dark:text-white">Getting Started</h2>
      </div>

      <div class="grid grid-cols-1 md:grid-cols-3 gap-6">
        <div class="flex items-start space-x-4">
          <div class="flex-shrink-0 w-10 h-10 rounded-full bg-ocean-100 dark:bg-ocean-900 flex items-center justify-center">
            <span class="text-ocean-700 dark:text-ocean-300 font-bold">1</span>
          </div>
          <div>
            <h3 class="font-medium text-neutral-900 dark:text-white mb-1">Set Up Your Profile</h3>
            <p class="text-sm text-neutral-600 dark:text-neutral-400">
              Visit your <a href="/app/profile" class="text-ocean-600 dark:text-ocean-400 hover:underline">Profile</a> to add your sailing experience, preferred boat types, and location. This helps us personalize your recommendations.
            </p>
          </div>
        </div>

        <div class="flex items-start space-x-4">
          <div class="flex-shrink-0 w-10 h-10 rounded-full bg-ocean-100 dark:bg-ocean-900 flex items-center justify-center">
            <span class="text-ocean-700 dark:text-ocean-300 font-bold">2</span>
          </div>
          <div>
            <h3 class="font-medium text-neutral-900 dark:text-white mb-1">Search & Save</h3>
            <p class="text-sm text-neutral-600 dark:text-neutral-400">
              Use the <a href="/app/search" class="text-ocean-600 dark:text-ocean-400 hover:underline">Search</a> page to find boats matching your criteria. Save your favorites by clicking the heart icon on any listing.
            </p>
          </div>
        </div>

        <div class="flex items-start space-x-4">
          <div class="flex-shrink-0 w-10 h-10 rounded-full bg-ocean-100 dark:bg-ocean-900 flex items-center justify-center">
            <span class="text-ocean-700 dark:text-ocean-300 font-bold">3</span>
          </div>
          <div>
            <h3 class="font-medium text-neutral-900 dark:text-white mb-1">Set Alerts</h3>
            <p class="text-sm text-neutral-600 dark:text-neutral-400">
              Create <a href="/app/alerts" class="text-ocean-600 dark:text-ocean-400 hover:underline">Price Alerts</a> to get notified when prices drop or new boats match your search. Configure notifications in your <a href="/app/settings" class="text-ocean-600 dark:text-ocean-400 hover:underline">Settings</a>.
            </p>
          </div>
        </div>
      </div>
    </div>
  </Card>

  <!-- FAQ Section -->
  <Card class="mb-8">
    <div class="p-6">
      <div class="flex items-center space-x-3 mb-6">
        <LifeBuoy class="w-7 h-7 text-ocean-600 dark:text-ocean-400" />
        <h2 class="text-xl font-semibold text-neutral-900 dark:text-white">Frequently Asked Questions</h2>
      </div>

      <Accordion.Root type="multiple" class="space-y-2">
        {#each faqItems as item}
          <Accordion.Item value={item.value} class="border border-neutral-200 dark:border-neutral-700 rounded-lg overflow-hidden">
            <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-neutral-50 dark:hover:bg-neutral-800/50 transition-colors text-left">
              <span class="font-medium text-neutral-900 dark:text-white">{item.question}</span>
            </Accordion.Trigger>
            <Accordion.Content class="px-4 pb-4 border-t border-neutral-200 dark:border-neutral-700">
              <p class="text-neutral-600 dark:text-neutral-400 pt-3 leading-relaxed">{item.answer}</p>
            </Accordion.Content>
          </Accordion.Item>
        {/each}
      </Accordion.Root>
    </div>
  </Card>

  <!-- Contact Support -->
  <Card>
    <div class="p-6">
      <div class="flex items-center space-x-3 mb-4">
        <Mail class="w-7 h-7 text-ocean-600 dark:text-ocean-400" />
        <h2 class="text-xl font-semibold text-neutral-900 dark:text-white">Contact Support</h2>
      </div>
      <p class="text-neutral-600 dark:text-neutral-400 mb-4">
        Can't find what you're looking for? Our support team is here to help.
      </p>
      <a
        href="mailto:support@sailnexus.com"
        class="inline-flex items-center text-ocean-600 dark:text-ocean-400 hover:text-ocean-700 dark:hover:text-ocean-300 font-medium hover:underline transition-colors"
      >
        <Mail class="w-4 h-4 mr-2" />
        support@sailnexus.com
      </a>
    </div>
  </Card>
</div>
