import type { JourneyEvent } from '$lib/types/journey';
import { JourneyEventCategory, JourneyEventType } from '$lib/types/journey';

export function isPriorityEvent(type: number, category: number): boolean {
	if (
		type === JourneyEventType.StageAdvanced ||
		type === JourneyEventType.MilestoneUnlocked ||
		type === JourneyEventType.BrokerInquirySent ||
		type === JourneyEventType.BrokerInquiryForwarded ||
		type === JourneyEventType.ShowingRequested ||
		type === JourneyEventType.ShowingConfirmed ||
		type === JourneyEventType.ShowingCompleted ||
		type === JourneyEventType.SurveyRequested ||
		type === JourneyEventType.SurveyScheduled ||
		type === JourneyEventType.SurveyCompleted ||
		type === JourneyEventType.FinancingInquirySent ||
		type === JourneyEventType.BrokerReviewPosted
	) {
		return true;
	}
	return (
		category === JourneyEventCategory.Commitment ||
		category === JourneyEventCategory.Commendation
	);
}

export function waypointColor(category: number): string {
	// Matches app.css journey-card-accent-* palette (the first color of each pair).
	switch (category) {
		case 0: return '#38bdf8'; // Sighting
		case 1: return '#fb7185'; // Interest
		case 2: return '#fb923c'; // Hail
		case 3: return '#34d399'; // Boarding
		case 4: return '#14b8a6'; // SeaTrial
		case 5: return '#a78bfa'; // Provisioning
		case 6: return '#fbbf24'; // Commitment
		case 7: return '#fbbf24'; // Commendation
		default: return '#94a3b8'; // System
	}
}

export function escapeHtml(raw: string): string {
	return raw
		.replace(/&/g, '&amp;')
		.replace(/</g, '&lt;')
		.replace(/>/g, '&gt;')
		.replace(/"/g, '&quot;')
		.replace(/'/g, '&#39;');
}

export function buildTooltipHtml(event: JourneyEvent): string {
	const safeTitle = escapeHtml(event.title);
	const safeSubtitle = event.subtitle ? escapeHtml(event.subtitle) : '';
	const loc = event.location?.displayName ? escapeHtml(event.location.displayName) : '';
	return /* html */ `
      <div style="min-width:180px;max-width:260px;">
        <div style="font-weight:600;color:#f1f5f9;font-size:12px;margin-bottom:2px;">${safeTitle}</div>
        ${safeSubtitle ? `<div style="color:#94a3b8;font-size:11px;">${safeSubtitle}</div>` : ''}
        ${loc ? `<div style="color:#38bdf8;font-size:10px;margin-top:3px;">${loc}</div>` : ''}
      </div>
    `;
}

export function prefersReducedMotion(): boolean {
	return typeof window !== 'undefined'
		&& window.matchMedia?.('(prefers-reduced-motion: reduce)').matches === true;
}

export interface WaypointIconOptions {
	color: string;
	isPursuing: boolean;
	dimOpacity: number;
}

export function buildWaypointIconHtml({ color, isPursuing, dimOpacity }: WaypointIconOptions): string {
	const glow = isPursuing ? 18 : 12;
	const outerRing = isPursuing
		? /* html */ `
            <div style="
              position:absolute;inset:-6px;
              border-radius:9999px;
              border:2px solid ${color};
              box-shadow: 0 0 16px ${color}, 0 0 6px rgba(255,255,255,0.4) inset;
              animation: journey-pursuit-ring 2.2s ease-in-out infinite;
              opacity:${0.85 * dimOpacity};
            "></div>`
		: '';
	return /* html */ `
          <div class="relative flex items-center justify-center" style="width:24px;height:24px;opacity:${dimOpacity};">
            ${outerRing}
            <div class="journey-waypoint-pulse" style="position:absolute;inset:0;color:${color};"></div>
            <div style="
              position:relative;
              width:${isPursuing ? 16 : 14}px;height:${isPursuing ? 16 : 14}px;border-radius:9999px;
              background:${color};
              box-shadow: 0 0 ${glow}px ${color}, 0 0 2px rgba(255,255,255,0.8) inset;
              border: 2px solid rgba(255,255,255,0.9);
            "></div>
          </div>
        `;
}

export function buildDreamGlyphIconHtml(): string {
	return /* html */ `
          <div style="position:relative;width:26px;height:26px;">
            <div style="
              position:absolute;inset:-4px;
              border-radius:9999px;
              background: radial-gradient(circle, rgba(251,191,36,0.35) 0%, transparent 70%);
              animation: -global-journey-pursuit-ring 2.6s ease-in-out infinite;
            "></div>
            <svg viewBox="0 0 24 24" width="26" height="26" style="position:relative;filter:drop-shadow(0 0 8px rgba(251,191,36,0.85));">
              <path
                d="M12 2 L14.5 9 L22 9.5 L16 14.5 L18 22 L12 17.5 L6 22 L8 14.5 L2 9.5 L9.5 9 Z"
                fill="url(#dreamGold)"
                stroke="#92400e"
                stroke-width="0.6"
                stroke-linejoin="round"
              />
              <defs>
                <linearGradient id="dreamGold" x1="0%" y1="0%" x2="0%" y2="100%">
                  <stop offset="0%" stop-color="#fde68a" />
                  <stop offset="100%" stop-color="#f59e0b" />
                </linearGradient>
              </defs>
            </svg>
          </div>
        `;
}

export function buildDreamGlyphTooltipHtml(title: string, subtitle?: string | null): string {
	const safeTitle = escapeHtml(title);
	const safeSubtitle = subtitle ? escapeHtml(subtitle) : '';
	return /* html */ `
          <div style="min-width:180px;max-width:260px;">
            <div style="font-weight:600;color:#fef3c7;font-size:11px;text-transform:uppercase;letter-spacing:0.08em;margin-bottom:3px;">
              Dream boat match
            </div>
            <div style="color:#f1f5f9;font-size:12px;font-weight:600;">${safeTitle}</div>
            ${safeSubtitle ? `<div style="color:#94a3b8;font-size:11px;">${safeSubtitle}</div>` : ''}
          </div>
        `;
}
