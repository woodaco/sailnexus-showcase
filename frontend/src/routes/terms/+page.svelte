<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import { Scale } from '@lucide/svelte';
  import SeoHead from '$lib/components/common/SeoHead.svelte';
</script>

<SeoHead
  title="Terms of Service — SailNexus"
  description="The terms and conditions for using SailNexus — what we promise, what you agree to, and the legal framework that protects both sides."
  canonicalPath="/terms"
/>

<div class="container-wide py-8">
  <div class="mb-8">
    <h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font">Terms of Service</h1>
    <p class="text-neutral-600 dark:text-neutral-300 mt-2">Terms and conditions for using SailNexus</p>
  </div>

  <Card>
    <div class="p-6">
      <div class="flex items-center space-x-2 mb-2">
        <Scale class="w-6 h-6 text-ocean-600 dark:text-ocean-400" />
        <h2 class="text-xl font-semibold text-neutral-900 dark:text-white">Terms and Conditions</h2>
      </div>
      <p class="text-sm text-neutral-500 dark:text-neutral-400 mb-6">Effective Date: March 15, 2026</p>

      <div class="prose prose-neutral dark:prose-invert max-w-none">
        <h3>1. Acceptance of Terms</h3>
        <p>
          By accessing or using SailNexus at sailnexus.com (the "Service"), you agree to be bound by these Terms of Service ("Terms").
          If you do not agree to these Terms, you may not access or use the Service. We may update these Terms from time to time, and
          your continued use of the Service after such changes constitutes acceptance of the updated Terms.
        </p>

        <h3>2. Accounts</h3>
        <p>
          To use certain features of the Service, you must create an account. You are responsible for maintaining the confidentiality
          of your account credentials and for all activities that occur under your account. You must provide accurate and complete
          information when creating your account and keep it up to date. You must be at least 18 years old to create an account.
          We reserve the right to suspend or terminate accounts that violate these Terms.
        </p>

        <h3>3. Subscriptions and Payments</h3>
        <p>
          SailNexus offers both free and paid subscription plans. Paid plans are billed on a recurring basis (monthly or annually)
          at the price displayed at the time of purchase. You authorize us to charge your selected payment method for recurring
          subscription fees. You may cancel your subscription at any time; cancellation takes effect at the end of the current
          billing period, and no refunds are provided for partial periods. We reserve the right to change pricing with reasonable
          notice to subscribers.
        </p>

        <h3>4. Acceptable Use</h3>
        <p>You agree not to:</p>
        <ul>
          <li>Use the Service to violate any applicable law or regulation.</li>
          <li>Scrape, harvest, or extract data from the Service using automated tools except through our authorized API.</li>
          <li>Interfere with or disrupt the integrity or performance of the Service.</li>
          <li>Attempt to gain unauthorized access to any part of the Service or its related systems.</li>
          <li>Use the Service to transmit harmful, abusive, or objectionable content.</li>
          <li>Resell, redistribute, or sublicense access to the Service without our written consent.</li>
        </ul>

        <h3>5. User Content</h3>
        <p>
          You retain ownership of any content you submit to the Service, including saved searches, notes, and profile information.
          By submitting content, you grant SailNexus a non-exclusive, worldwide, royalty-free license to use, display, and store
          your content solely for the purpose of operating and improving the Service. We do not claim ownership of your content
          and will not use it for purposes unrelated to the Service without your consent.
        </p>

        <h3>6. Intellectual Property</h3>
        <p>
          The Service, including its design, code, features, logos, and documentation, is owned by SailNexus and protected by
          copyright, trademark, and other intellectual property laws. You may not copy, modify, distribute, or create derivative
          works from any part of the Service without our prior written consent. Boat listing data displayed on the Service is
          aggregated from third-party sources and attributed accordingly; SailNexus does not claim ownership of third-party
          listing content.
        </p>

        <h3>7. Disclaimer of Warranties</h3>
        <p>
          The Service is provided "as is" and "as available" without warranties of any kind, either express or implied.
          SailNexus does not guarantee the accuracy, completeness, or reliability of any boat listing data, pricing information,
          deal scores, or AI-generated analysis displayed on the Service. Boat listing information originates from third-party
          sources and may contain errors or be outdated. You should independently verify all information before making any
          purchasing decisions.
        </p>

        <h3>8. Limitation of Liability</h3>
        <p>
          To the maximum extent permitted by law, SailNexus and its officers, directors, employees, and agents shall not be
          liable for any indirect, incidental, special, consequential, or punitive damages, or any loss of profits, data, or
          goodwill, arising from or related to your use of the Service. Our total liability for any claim arising from these
          Terms or the Service shall not exceed the amount you paid to SailNexus in the twelve months preceding the claim.
        </p>

        <h3>9. Termination</h3>
        <p>
          We may suspend or terminate your access to the Service at any time, with or without cause, and with or without notice.
          Upon termination, your right to use the Service ceases immediately. You may request deletion of your account and
          personal data in accordance with our <a href="/privacy">Privacy Policy</a>. Sections of these Terms that by their
          nature should survive termination (including Limitation of Liability and Intellectual Property) shall continue in effect.
        </p>

        <h3>10. Governing Law</h3>
        <p>
          These Terms shall be governed by and construed in accordance with applicable law, without regard to conflict of law
          principles. Any disputes arising from these Terms or the Service shall be resolved through binding arbitration or
          in the courts of competent jurisdiction.
        </p>

        <h3>11. Contact Information</h3>
        <p>
          For questions about these Terms of Service, please contact us at
          <a href="mailto:legal@sailnexus.com">legal@sailnexus.com</a>.
        </p>
      </div>
    </div>
  </Card>
</div>
