<script lang="ts">
  /**
   * SeoHead — shared `<svelte:head>` block for public marketing pages.
   *
   * W13-5: every page reachable without authentication mounts this so
   * social-card scrapers (Facebook, Twitter/X, LinkedIn, iMessage, Slack)
   * always see canonical Open Graph + Twitter card metadata. Centralising
   * the markup keeps the 10 marketing pages consistent and avoids the
   * "one page has og:type, four have it spelled wrong" drift we saw
   * before.
   *
   * Image defaults to `/anchor.svg` (the brand mark), but pages with a
   * distinctive hero are encouraged to override via the `image` prop.
   * The component emits both relative (`/foo.svg`) and absolute URLs
   * where the scraper requires one — Twitter/Facebook both accept
   * absolute https URLs but tolerate relative when prerendered onto
   * the canonical origin.
   */

  interface Props {
    /** Page title (also becomes og:title / twitter:title). */
    title: string;
    /** Meta description (also becomes og:description / twitter:description). */
    description: string;
    /**
     * Path to share image, root-relative (e.g. `/anchor.svg`) or absolute.
     * Defaults to the SailNexus anchor mark when omitted.
     */
    image?: string;
    /** og:type — defaults to `website`. */
    ogType?: 'website' | 'article';
    /**
     * Twitter card style. Defaults to `summary_large_image`; switch to
     * `summary` for pages without a hero image worth showcasing.
     */
    twitterCard?: 'summary' | 'summary_large_image';
    /** Canonical URL path. Optional — when omitted, no og:url emitted. */
    canonicalPath?: string;
  }

  const {
    title,
    description,
    image = '/anchor.svg',
    ogType = 'website',
    twitterCard = 'summary_large_image',
    canonicalPath,
  }: Props = $props();

  // og:image scrapers prefer absolute URLs. We use the runtime origin so
  // dev / staging / prod share one component. SSR/prerender returns the
  // raw path; the scraper will resolve it against the document base.
  const absoluteImage = $derived.by(() => {
    if (typeof window === 'undefined') return image;
    try {
      return new URL(image, window.location.origin).toString();
    } catch {
      return image;
    }
  });

  const absoluteUrl = $derived.by(() => {
    if (!canonicalPath) return undefined;
    if (typeof window === 'undefined') return canonicalPath;
    try {
      return new URL(canonicalPath, window.location.origin).toString();
    } catch {
      return canonicalPath;
    }
  });
</script>

<svelte:head>
  <title>{title}</title>
  <meta name="description" content={description} />

  <!-- Open Graph -->
  <meta property="og:title" content={title} />
  <meta property="og:description" content={description} />
  <meta property="og:image" content={absoluteImage} />
  <meta property="og:type" content={ogType} />
  <meta property="og:site_name" content="SailNexus" />
  {#if absoluteUrl}
    <meta property="og:url" content={absoluteUrl} />
  {/if}

  <!-- Twitter / X -->
  <meta name="twitter:card" content={twitterCard} />
  <meta name="twitter:title" content={title} />
  <meta name="twitter:description" content={description} />
  <meta name="twitter:image" content={absoluteImage} />
</svelte:head>
