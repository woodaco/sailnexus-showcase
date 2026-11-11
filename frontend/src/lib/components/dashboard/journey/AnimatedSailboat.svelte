<script lang="ts" module>
  /**
   * Raw HTML template used by Leaflet divIcons. An outer HTML `<div>` wraps
   * the SVG so rotation can hang off a CSS element with a stable
   * `transform-origin: 50% 50%` — SVG `<g>` elements default to a
   * user-coordinate origin of (0,0), which on this viewBox is offset from
   * the visual centroid and would make the boat swing in a wide arc every
   * time the bearing changed. Matches the plane template's shape so both
   * markers share one rotation contract in JourneySailboatMarker.
   */
  export const SAILBOAT_HTML_TEMPLATE = /* html */ `
<div class="boat-wrapper" style="
  width: 72px; height: 90px;
  transform-origin: 50% 50%;
  transition: transform 200ms ease-out, filter 400ms ease;
  filter: drop-shadow(0 6px 14px rgba(14, 165, 233, 0.35));
">
  <svg class="journey-sailboat-svg" viewBox="-40 -55 80 100" width="72" height="90" xmlns="http://www.w3.org/2000/svg" style="width: 100%; height: 100%; overflow: visible;">
    <defs>
      <linearGradient id="jb-hull" x1="0%" y1="0%" x2="0%" y2="100%">
        <stop offset="0%" stop-color="#1e293b"/>
        <stop offset="100%" stop-color="#0f172a"/>
      </linearGradient>
      <linearGradient id="jb-sail" x1="0%" y1="0%" x2="100%" y2="100%">
        <stop offset="0%" stop-color="#ffffff"/>
        <stop offset="100%" stop-color="#bae6fd"/>
      </linearGradient>
      <radialGradient id="jb-wake" cx="50%" cy="50%" r="50%">
        <stop offset="0%" stop-color="#ffffff" stop-opacity="0.9"/>
        <stop offset="60%" stop-color="#7dd3fc" stop-opacity="0.4"/>
        <stop offset="100%" stop-color="#0ea5e9" stop-opacity="0"/>
      </radialGradient>
      <filter id="jb-shadow" x="-50%" y="-50%" width="200%" height="200%">
        <feGaussianBlur stdDeviation="1.2"/>
      </filter>
    </defs>

    <!-- Wake ripples BEHIND the hull — three concentric ellipses with
         staggered pulse animations, giving the impression of water
         rippling out as the boat moves. -->
    <g class="sailboat-wake" opacity="0.85">
      <ellipse class="wake-ring wake-ring-1" cx="0" cy="14" rx="14" ry="2.5" fill="url(#jb-wake)"/>
      <ellipse class="wake-ring wake-ring-2" cx="0" cy="18" rx="22" ry="3.5" fill="url(#jb-wake)"/>
      <ellipse class="wake-ring wake-ring-3" cx="0" cy="22" rx="30" ry="4.5" fill="url(#jb-wake)"/>
    </g>
    <g class="sailboat-bob">
      <ellipse cx="0" cy="8" rx="20" ry="2.5" fill="rgba(0,0,0,0.35)" filter="url(#jb-shadow)"/>
      <path class="hull"
        d="M -22 0 Q 0 10 22 0 L 18 6 Q 0 9 -18 6 Z"
        fill="url(#jb-hull)" stroke="#0b1220" stroke-width="1"/>
      <line x1="0" y1="0" x2="0" y2="-46" stroke="#0b1220" stroke-width="1.6" stroke-linecap="round"/>
      <path class="sail-main"
        d="M 1.5 -2 L 1.5 -45 Q 15 -25 13 -2 Z"
        fill="url(#jb-sail)" stroke="#0f172a" stroke-width="0.8" stroke-linejoin="round"/>
      <path class="jib"
        d="M -1.5 -2 L -1.5 -38 Q -12 -18 -10 -2 Z"
        fill="url(#jb-sail)" stroke="#0f172a" stroke-width="0.8" stroke-linejoin="round"/>
      <rect class="pennant" x="0" y="-50" width="6" height="3" fill="#fb923c" stroke="#c2410c" stroke-width="0.4"/>
    </g>
  </svg>
</div>`;
</script>

<script lang="ts">
  /**
   * Component form of the sailboat. Used outside Leaflet — e.g. the empty state
   * illustration and any static decorative placement. Inside Leaflet we embed
   * the raw SAILBOAT_HTML_TEMPLATE string via divIcon instead.
   */
  let { size = 64 }: { size?: number } = $props();
</script>

<div class="journey-sailboat-inline" style:width={`${size}px`} style:height={`${size}px`}>
  {@html SAILBOAT_HTML_TEMPLATE}
</div>

<style>
  /* Sails gently sway, hull gently bobs. Both run independently of the
     Leaflet marker translation so the boat always looks "alive". */
  :global(.journey-sailboat-svg .sail-main),
  :global(.journey-sailboat-svg .jib) {
    transform-origin: center bottom;
    animation: journey-sail-sway 3.2s ease-in-out infinite;
  }
  :global(.journey-sailboat-svg .jib) {
    animation-duration: 2.6s;
    animation-delay: -0.4s;
  }
  :global(.journey-sailboat-svg .pennant) {
    transform-origin: left center;
    animation: journey-sail-sway 1.4s ease-in-out infinite;
  }
  :global(.journey-sailboat-svg .sailboat-bob) {
    animation: journey-hull-bob 3.4s ease-in-out infinite;
  }

  /* Wake ring pulses — three concentric ripples with staggered timing so
     they appear to emanate outward from the hull. */
  @keyframes journey-wake-ripple {
    0%   { transform: scale(0.4); opacity: 0.9; }
    60%  { opacity: 0.5; }
    100% { transform: scale(1.5); opacity: 0; }
  }
  :global(.journey-sailboat-svg .wake-ring) {
    transform-origin: 0 14px;
    transform-box: fill-box;
  }
  :global(.journey-sailboat-svg .wake-ring-1) {
    animation: journey-wake-ripple 2.2s ease-out infinite;
  }
  :global(.journey-sailboat-svg .wake-ring-2) {
    animation: journey-wake-ripple 2.2s ease-out 0.4s infinite;
  }
  :global(.journey-sailboat-svg .wake-ring-3) {
    animation: journey-wake-ripple 2.2s ease-out 0.8s infinite;
  }

  @media (prefers-reduced-motion: reduce) {
    :global(.journey-sailboat-svg .sail-main),
    :global(.journey-sailboat-svg .jib),
    :global(.journey-sailboat-svg .pennant),
    :global(.journey-sailboat-svg .sailboat-bob),
    :global(.journey-sailboat-svg .wake-ring) {
      animation: none !important;
    }
  }
</style>
