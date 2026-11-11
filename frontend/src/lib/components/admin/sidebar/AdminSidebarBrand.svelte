<script lang="ts">
    import { Sailboat } from '@lucide/svelte';

    interface Props {
        collapsed: boolean;
    }

    let { collapsed }: Props = $props();
</script>

<div class="admin-brand-wrap p-4">
    <a
        href="/app/dashboard"
        class="admin-brand-lockup group {collapsed ? 'admin-brand-collapsed' : ''}"
        title={collapsed ? 'SailNexus — exit admin to main site' : 'Return to main site'}
        aria-label="Exit admin and return to SailNexus main site"
    >
        <div class="admin-brand-icon-wrap">
            <div class="admin-brand-glow" aria-hidden="true"></div>
            <div class="admin-brand-icon">
                <Sailboat class="w-6 h-6 text-white" />
            </div>
        </div>

        {#if !collapsed}
            <div class="admin-brand-text">
                <div class="admin-brand-row">
                    <h1 class="admin-brand-wordmark text-gradient font-display">SailNexus</h1>
                    <span class="admin-brand-mode-pill" aria-label="Admin mode">ADMIN</span>
                </div>
                <p class="admin-brand-subtitle">
                    <span class="admin-brand-subtitle-default">Command Bridge</span>
                    <span class="admin-brand-subtitle-hover">← Return to main site</span>
                </p>
            </div>
        {/if}
    </a>
</div>

<style>
    .admin-brand-wrap {
        position: relative;
        border-bottom: 1px solid hsl(213 27% 84%);
    }

    :global(.dark) .admin-brand-wrap {
        border-bottom-color: rgba(6, 182, 212, 0.2);
    }

    .admin-brand-wrap::after {
        content: '';
        position: absolute;
        bottom: -1px;
        left: 0;
        right: 0;
        height: 1px;
        background: linear-gradient(
            90deg,
            transparent 0%,
            rgba(14, 165, 233, 0.45) 25%,
            rgba(6, 182, 212, 0.55) 50%,
            rgba(14, 165, 233, 0.45) 75%,
            transparent 100%
        );
    }

    .admin-brand-lockup {
        display: flex;
        align-items: center;
        gap: 0.75rem;
        text-decoration: none;
        padding: 0.375rem;
        margin: -0.375rem;
        border-radius: 0.625rem;
        transition: background 0.2s ease;
    }

    .admin-brand-lockup:hover {
        background: rgba(14, 165, 233, 0.08);
    }

    .admin-brand-collapsed {
        justify-content: center;
        gap: 0;
    }

    .admin-brand-icon-wrap {
        position: relative;
        flex-shrink: 0;
    }

    .admin-brand-glow {
        position: absolute;
        inset: 0;
        background: hsl(var(--primary));
        border-radius: 0.75rem;
        filter: blur(16px);
        opacity: 0.3;
        transition: opacity 0.3s ease;
    }

    .admin-brand-lockup:hover .admin-brand-glow {
        opacity: 0.55;
    }

    .admin-brand-icon {
        position: relative;
        padding: 0.5rem;
        background: linear-gradient(135deg, #0ea5e9 0%, #06b6d4 100%);
        border-radius: 0.75rem;
        box-shadow: 0 4px 14px 0 rgba(14, 165, 233, 0.35);
        transition: transform 0.3s ease, box-shadow 0.3s ease;
    }

    .admin-brand-lockup:hover .admin-brand-icon {
        transform: scale(1.05) rotate(-3deg);
        box-shadow: 0 8px 24px 0 rgba(14, 165, 233, 0.5);
    }

    .admin-brand-text {
        min-width: 0;
        flex: 1;
    }

    .admin-brand-row {
        display: flex;
        align-items: center;
        gap: 0.4rem;
        min-width: 0;
    }

    .admin-brand-wordmark {
        font-size: 1rem;
        font-weight: 700;
        line-height: 1.15;
        letter-spacing: -0.01em;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
        /* Light-mode default: solid dark slate (the .text-gradient class
         * applied on this element uses a cyan→cyan gradient that washes out
         * to nothing on white). In dark mode we restore the gradient via
         * the :global(.dark) override below. */
        color: hsl(222 47% 11%);
        background: none !important;
        -webkit-background-clip: initial !important;
        background-clip: initial !important;
        -webkit-text-fill-color: initial !important;
    }

    :global(.dark) .admin-brand-wordmark {
        color: transparent;
        background: linear-gradient(135deg, #0ea5e9 0%, #06b6d4 50%, #22d3ee 100%) !important;
        -webkit-background-clip: text !important;
        background-clip: text !important;
        -webkit-text-fill-color: transparent !important;
    }

    .admin-brand-mode-pill {
        display: inline-flex;
        align-items: center;
        font-size: 0.5625rem;
        font-weight: 800;
        letter-spacing: 0.1em;
        line-height: 1;
        padding: 0.1875rem 0.375rem;
        border-radius: 9999px;
        flex-shrink: 0;
        white-space: nowrap;
        /* Light-mode default: solid saturated cyan chip readable on white */
        background: hsl(192 91% 36%);
        color: white;
        border: 1px solid hsl(192 91% 30%);
        box-shadow: 0 1px 3px rgba(0, 0, 0, 0.1);
    }

    :global(.dark) .admin-brand-mode-pill {
        background: linear-gradient(
            135deg,
            rgba(6, 182, 212, 0.25) 0%,
            rgba(59, 130, 246, 0.3) 100%
        );
        color: rgb(165, 243, 252);
        border: 1px solid rgba(6, 182, 212, 0.45);
        text-shadow: 0 0 10px rgba(6, 182, 212, 0.6);
        box-shadow:
            inset 0 0 8px rgba(6, 182, 212, 0.15),
            0 0 12px rgba(6, 182, 212, 0.2);
    }

    .admin-brand-subtitle {
        font-size: 0.6875rem;
        margin-top: 0.125rem;
        color: hsl(215 16% 47%);
        transition: color 0.2s ease;
        line-height: 1.3;
    }

    :global(.dark) .admin-brand-subtitle {
        color: rgba(165, 243, 252, 0.6);
    }

    .admin-brand-subtitle-default {
        display: inline;
    }

    .admin-brand-subtitle-hover {
        display: none;
        color: rgb(103, 232, 249);
    }

    .admin-brand-lockup:hover .admin-brand-subtitle-default {
        display: none;
    }

    .admin-brand-lockup:hover .admin-brand-subtitle-hover {
        display: inline;
    }

    @media (prefers-reduced-motion: reduce) {
        .admin-brand-lockup:hover .admin-brand-icon {
            transform: none;
        }
    }
</style>
