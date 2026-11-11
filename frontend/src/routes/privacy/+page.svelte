<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import { Shield } from '@lucide/svelte';
  import SeoHead from '$lib/components/common/SeoHead.svelte';
</script>

<SeoHead
  title="Privacy Policy — SailNexus"
  description="How SailNexus handles your data, what we collect, what we never sell, and how to exercise your privacy rights."
  canonicalPath="/privacy"
/>

<div class="container-wide py-8">
  <div class="mb-8">
    <h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font">Privacy Policy</h1>
    <p class="text-neutral-600 dark:text-neutral-300 mt-2">How we protect and handle your data</p>
  </div>

  <Card>
    <div class="p-6">
      <div class="flex items-center space-x-2 mb-2">
        <Shield class="w-6 h-6 text-ocean-600 dark:text-ocean-400" />
        <h2 class="text-xl font-semibold text-neutral-900 dark:text-white">Your Privacy Matters</h2>
      </div>
      <p class="text-sm text-neutral-500 dark:text-neutral-400 mb-6">Effective Date: March 15, 2026</p>

      <div class="prose prose-neutral dark:prose-invert max-w-none">
        <p>
          This Privacy Policy describes how SailNexus ("we", "us", or "our") collects, uses, and shares information
          when you use our website at sailnexus.com and related services (collectively, the "Service").
        </p>

        <h3>1. Information We Collect</h3>
        <p>We collect the following types of information:</p>
        <ul>
          <li><strong>Account Information:</strong> When you create an account, we collect your name, email address, and password. You may optionally provide your phone number, location, sailing experience, and other profile details.</li>
          <li><strong>Usage Data:</strong> We automatically collect information about how you use the Service, including search queries, pages viewed, boats saved to favorites, price alerts created, and interaction patterns.</li>
          <li><strong>Device Information:</strong> We collect information about the devices you use to access the Service, including device type, operating system, browser type, and IP address.</li>
          <li><strong>Payment Information:</strong> If you subscribe to a paid plan, payment processing is handled by our third-party payment processor. We do not store your full credit card number or banking details.</li>
        </ul>

        <h3>2. How We Use Your Information</h3>
        <p>We use the information we collect to:</p>
        <ul>
          <li>Provide, maintain, and improve the Service, including personalized boat recommendations and deal scoring.</li>
          <li>Send you notifications about price changes, new listings, and alerts you have configured.</li>
          <li>Process your subscription payments and manage your account.</li>
          <li>Analyze usage patterns to improve our search algorithms, AI-powered features, and user experience.</li>
          <li>Communicate with you about the Service, including responding to support requests and sending essential service updates.</li>
          <li>Detect and prevent fraud, abuse, and security threats.</li>
        </ul>

        <h3>3. Data Sharing</h3>
        <p>We do not sell your personal information. We may share your information in the following limited circumstances:</p>
        <ul>
          <li><strong>Service Providers:</strong> We share data with third-party providers who help us operate the Service, such as payment processors, email delivery services, and hosting providers. These providers are contractually required to protect your data.</li>
          <li><strong>Legal Requirements:</strong> We may disclose your information if required by law, regulation, or legal process, or if we believe disclosure is necessary to protect the rights, safety, or property of SailNexus, our users, or the public.</li>
          <li><strong>Business Transfers:</strong> If SailNexus is involved in a merger, acquisition, or sale of assets, your information may be transferred as part of that transaction.</li>
        </ul>

        <h3>4. Cookies and Tracking Technologies</h3>
        <p>We use cookies and similar technologies to:</p>
        <ul>
          <li>Keep you signed in and remember your preferences.</li>
          <li>Understand how you use the Service so we can improve it.</li>
          <li>Deliver relevant content and features based on your activity.</li>
        </ul>
        <p>You can control cookie settings through your browser preferences. Disabling cookies may limit some features of the Service.</p>

        <h3>5. Your Rights</h3>
        <p>Depending on your location, you may have the following rights regarding your personal data:</p>
        <ul>
          <li><strong>Access:</strong> Request a copy of the personal data we hold about you.</li>
          <li><strong>Correction:</strong> Request correction of inaccurate or incomplete data.</li>
          <li><strong>Deletion:</strong> Request deletion of your personal data, subject to legal retention requirements.</li>
          <li><strong>Data Portability:</strong> Request an export of your data in a machine-readable format.</li>
          <li><strong>Opt-Out:</strong> Unsubscribe from marketing emails at any time using the link in those emails, or adjust your notification preferences in Settings.</li>
        </ul>
        <p>To exercise any of these rights, contact us at <a href="mailto:privacy@sailnexus.com">privacy@sailnexus.com</a> or use the data export and account deletion features in your account Settings.</p>

        <h3>6. Data Retention</h3>
        <p>
          We retain your account data for as long as your account is active or as needed to provide you the Service.
          If you delete your account, we will remove your personal data within 30 days, except where we are required
          to retain it for legal, tax, or regulatory purposes. Aggregated, anonymized data that cannot identify you
          may be retained indefinitely for analytics and service improvement.
        </p>

        <h3>7. Data Security</h3>
        <p>
          We implement appropriate technical and organizational measures to protect your personal information against
          unauthorized access, alteration, disclosure, or destruction. These measures include encryption of data in
          transit and at rest, regular security assessments, and access controls. However, no method of transmission
          over the Internet is completely secure, and we cannot guarantee absolute security.
        </p>

        <h3>8. Contact Us</h3>
        <p>
          If you have any questions about this Privacy Policy or our data practices, please contact us at
          <a href="mailto:privacy@sailnexus.com">privacy@sailnexus.com</a>.
        </p>
      </div>
    </div>
  </Card>
</div>
