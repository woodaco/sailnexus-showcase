/**
 * Admin sidebar menu — single source of truth for IA.
 *
 * Group LABELS and ORDER define the admin information architecture. Any parent
 * `AdminMenuItem` with a `children:` array models a tabbed page: the children
 * are both the sidebar sub-items AND the in-page tab strip (rendered through
 * `AdminPage.tabs` via `tabsForParent(name)`). This is the only correct way to
 * add tabs to an admin page — never hand-roll a tabs array in a page file, or
 * the sidebar and the tab bar will drift out of order.
 *
 * The `description` field on every leaf item is what the command palette shows
 * below the title.
 */
import {
    Activity,
    Anchor,
    BarChart3,
    Bell,
    Bot,
    Boxes,
    Brain,
    ClipboardCheck,
    Clock,
    Cog,
    CreditCard,
    Cpu,
    Database,
    DollarSign,
    Eye,
    FileText,
    Filter,
    Flag,
    GitCompare,
    HardDrive,
    Lightbulb,
    ListChecks,
    Home,
    KeyRound,
    Layers,
    LineChart,
    Map,
    MessageSquare,
    Network,
    Plug,
    Plus,
    Receipt,
    Server,
    ShieldAlert,
    ShieldCheck,
    Siren,
    Sliders,
    Stethoscope,
    Target,
    UserCog,
    Users,
    Waves,
    Wrench,
    Zap
} from '@lucide/svelte';
import type { Component } from 'svelte';
import type { AdminPageTab } from '$lib/components/admin/shell';

export interface AdminMenuItem {
    name: string;
    href?: string;
    icon?: Component;
    /** Match this route only by exact path equality (not prefix). */
    exact?: boolean;
    requiresRole?: string[];
    children?: AdminMenuItem[];
    /** Reactive badge count rendered next to the label. */
    badge?: number;
    /** One-line description used by the command palette. */
    description?: string;
    /**
     * `true` means the destination route is part of the approved IA plan but
     * the page hasn't shipped yet. The sidebar hides these items until the
     * page exists so the menu can't link to a 404. Search / command palette
     * may still surface them as "coming soon".
     */
    pending?: boolean;
}

export interface AdminMenuGroup {
    label: string;
    requiresRole?: string[];
    items: AdminMenuItem[];
}

const ic = (c: unknown) => c as unknown as Component;

const ROLES: Record<'admin' | 'adminMod' | 'adminModSupport' | 'adminSupport', string[]> = {
    admin: ['Admin', 'SuperAdmin'],
    adminMod: ['Admin', 'SuperAdmin', 'Moderator'],
    adminModSupport: ['Admin', 'SuperAdmin', 'Moderator', 'Support'],
    adminSupport: ['Admin', 'SuperAdmin', 'Support']
};

export function buildAdminMenuGroups(): AdminMenuGroup[] {
    return [
        {
            label: 'Overview',
            items: [
                {
                    name: 'Dashboard',
                    href: '/admin',
                    icon: ic(Home),
                    exact: true,
                    description: 'System health HUD, incidents now, live activity'
                }
            ]
        },
        {
            label: 'Operations',
            requiresRole: ROLES.adminMod,
            items: [
                {
                    name: 'Incidents',
                    href: '/admin/incidents',
                    icon: ic(Siren),
                    description: 'Stuck runs, failed jobs, unhonored cancellations'
                },
                {
                    name: 'Contact',
                    href: '/admin/contact',
                    icon: ic(MessageSquare),
                    description: 'Messages submitted through the public contact form'
                },
                {
                    name: 'Moderation',
                    icon: ic(ClipboardCheck),
                    description: 'Review user submissions and extracted listings',
                    children: [
                        {
                            name: 'User submissions',
                            href: '/admin/moderation',
                            exact: true,
                            icon: ic(Users),
                            description: 'Listings + boats submitted by SailNexus users'
                        },
                        {
                            name: 'Extracted',
                            href: '/admin/moderation/extracted',
                            icon: ic(Eye),
                            description: 'Listings + boats extracted by scrapers, awaiting review',
                            // Sub-tabs surfaced as an in-page strip inside /admin/moderation/extracted.
                            // The sidebar itself renders Extracted as a leaf link (see AdminSidebar
                            // — when an item has both href and children, the href wins for sidebar
                            // rendering and the children flow through `tabsForParent`).
                            children: [
                                {
                                    name: 'Listings',
                                    href: '/admin/moderation/extracted',
                                    exact: true,
                                    icon: ic(FileText),
                                    description: 'Extracted listings pending review'
                                },
                                {
                                    name: 'Boats',
                                    href: '/admin/moderation/extracted/boats',
                                    icon: ic(Anchor),
                                    description: 'Extracted boat models pending review'
                                }
                            ]
                        }
                    ]
                },
                {
                    name: 'Scrapers',
                    icon: ic(Server),
                    description: 'Manage the scraper fleet',
                    children: [
                        {
                            name: 'All scrapers',
                            href: '/admin/scrapers',
                            exact: true,
                            description: 'List + live status of every scraper'
                        },
                        {
                            name: 'Create new',
                            href: '/admin/scrapers/new',
                            icon: ic(Plus),
                            description: 'Author a new scraper config'
                        },
                        {
                            name: 'Bulk actions',
                            href: '/admin/scrapers/bulk',
                            description: 'Enable / disable / delete in bulk'
                        },
                        {
                            name: 'Compare',
                            href: '/admin/scrapers/compare',
                            icon: ic(GitCompare),
                            description: 'Diff configs side-by-side'
                        },
                        {
                            name: 'Extraction pipeline',
                            href: '/admin/scrapers/extractions',
                            icon: ic(Eye),
                            description: 'Capture → parse → enrich → persist'
                        },
                        {
                            name: 'Model lab',
                            href: '/admin/scrapers/model-lab/new',
                            icon: ic(Layers),
                            description: 'Compare extractions across LLM models'
                        },
                        {
                            name: 'Promoted fixtures',
                            href: '/admin/scrapers/promoted-fixtures',
                            description: 'Manage promoted training fixtures'
                        }
                    ]
                },
                {
                    name: 'Enrichment',
                    href: '/admin/enrichment',
                    icon: ic(Anchor),
                    description: 'Spec resolution, ratios, descriptions, validation',
                    // Sub-tabs render as an in-page strip via tabsForParent.
                    // Sidebar renders Enrichment as a leaf link (href wins when
                    // both are set, see Moderation › Extracted above).
                    children: [
                        {
                            name: 'Jobs',
                            href: '/admin/enrichment',
                            exact: true,
                            icon: ic(Anchor),
                            description: 'Active + recent enrichment runs'
                        },
                        {
                            name: 'DLQ',
                            href: '/admin/enrichment/dlq',
                            icon: ic(ShieldAlert),
                            description: 'Dead-lettered enrichment jobs awaiting replay'
                        }
                    ]
                },
                {
                    name: 'Schedule',
                    icon: ic(Clock),
                    description: 'Maritime task orchestration — scheduled jobs across the platform',
                    children: [
                        {
                            name: 'Dashboard',
                            href: '/admin/schedule',
                            exact: true,
                            icon: ic(Activity),
                            description: 'Scheduling overview + KPI strip'
                        },
                        {
                            name: 'Timeline',
                            href: '/admin/schedule/timeline',
                            icon: ic(Activity),
                            description: 'Chronological feed of scheduled jobs'
                        },
                        {
                            name: 'Calendar',
                            href: '/admin/schedule/calendar',
                            icon: ic(Clock),
                            description: 'Calendar view of scheduled jobs'
                        },
                        {
                            name: 'Analytics',
                            href: '/admin/schedule/analytics',
                            icon: ic(BarChart3),
                            description: 'Throughput, success rate, health trends'
                        },
                        {
                            name: 'Conflicts',
                            href: '/admin/schedule/conflicts',
                            icon: ic(ShieldAlert),
                            description: 'Schedule overlap detection + resolution'
                        }
                    ]
                },
                {
                    name: 'System jobs',
                    href: '/admin/system-jobs',
                    icon: ic(Activity),
                    description: 'Hangfire job queue, retries, failed jobs'
                }
            ]
        },
        {
            label: 'Intelligence',
            requiresRole: ROLES.adminSupport,
            items: [
                {
                    name: 'Analytics',
                    icon: ic(BarChart3),
                    description: 'Volumes, success rates, quality trends',
                    children: [
                        {
                            name: 'Overview',
                            href: '/admin/analytics',
                            exact: true,
                            icon: ic(BarChart3),
                            description: 'Topline metrics across the platform'
                        },
                        {
                            name: 'Performance',
                            href: '/admin/analytics/performance',
                            icon: ic(LineChart),
                            description: 'Scraper performance, response times, throughput'
                        },
                        {
                            name: 'Quality',
                            href: '/admin/analytics/quality',
                            icon: ic(ShieldAlert),
                            description: 'Data quality monitoring + violations'
                        },
                        {
                            name: 'Scrapers',
                            href: '/admin/analytics/scrapers',
                            icon: ic(Server),
                            description: 'Per-scraper success rates and trends'
                        }
                    ]
                },
                {
                    name: 'Adaptive learning',
                    icon: ic(Brain),
                    description: 'Rejection insights, learning rules, profiles',
                    children: [
                        {
                            name: 'Dashboard',
                            href: '/admin/adaptive-learning',
                            exact: true,
                            icon: ic(BarChart3),
                            description: 'Adaptive learning overview metrics'
                        },
                        {
                            name: 'Rejections',
                            href: '/admin/adaptive-learning/rejections',
                            icon: ic(ShieldAlert),
                            description: 'Inspect rejected extractions + categories'
                        },
                        {
                            name: 'Rules',
                            href: '/admin/adaptive-learning/rules',
                            icon: ic(Sliders),
                            description: 'Learning rules + thresholds'
                        },
                        {
                            name: 'Scrapers',
                            href: '/admin/adaptive-learning/scrapers',
                            icon: ic(Server),
                            description: 'Per-scraper adaptive profiles'
                        },
                        {
                            name: 'Events',
                            href: '/admin/adaptive-learning/events',
                            icon: ic(Activity),
                            description: 'Learning-event stream'
                        },
                        {
                            name: 'Performance',
                            href: '/admin/adaptive-learning/performance',
                            icon: ic(LineChart),
                            description: 'Rule fire rate, model drift, accuracy'
                        },
                        {
                            name: 'Recommendations',
                            href: '/admin/adaptive-learning/recommendations',
                            icon: ic(ListChecks),
                            description: 'Optimizer-proposed rule changes, accept or dismiss'
                        },
                        {
                            name: 'Insights',
                            href: '/admin/adaptive-learning/insights',
                            icon: ic(Lightbulb),
                            description: 'Cross-rule patterns + opportunities'
                        },
                        {
                            name: 'Configuration',
                            href: '/admin/adaptive-learning/configuration',
                            icon: ic(Cog),
                            description: 'Global adaptive-learning settings'
                        }
                    ]
                },
                {
                    name: 'Semantic health',
                    href: '/admin/semantic-health',
                    icon: ic(Stethoscope),
                    description: 'Qdrant ↔ DB consistency, embedding quality'
                },
                {
                    name: 'Clusters',
                    href: '/admin/clusters',
                    icon: ic(Layers),
                    description: 'Browse, drill into, and operate on market segments',
                    children: [
                        {
                            name: 'Overview',
                            href: '/admin/clusters',
                            icon: ic(Map),
                            description: 'Active analysis, embedding coverage, recluster trigger'
                        },
                        {
                            name: 'Browse',
                            href: '/admin/clusters/browse',
                            icon: ic(Layers),
                            description: 'Sortable, filterable cluster grid'
                        },
                        {
                            name: 'Quality',
                            href: '/admin/clusters/quality',
                            icon: ic(LineChart),
                            description: 'Silhouette / coherence histograms'
                        },
                        {
                            name: 'Evolution',
                            href: '/admin/clusters/evolution',
                            icon: ic(Lightbulb),
                            description: 'Cluster lineage across analyses'
                        },
                        {
                            name: 'Health',
                            href: '/admin/clusters/health',
                            icon: ic(Stethoscope),
                            description: 'Embedding coverage, Qdrant/SQL drift'
                        },
                        {
                            name: 'Analyses',
                            href: '/admin/clusters/analyses',
                            icon: ic(ListChecks),
                            description: 'Past analysis runs + compare'
                        }
                    ]
                },
                {
                    name: 'Boat normalization',
                    href: '/admin/boat-normalization',
                    icon: ic(Waves),
                    description: 'Preview + apply make/model normalization runs'
                }
            ]
        },
        {
            label: 'LLM & AI',
            requiresRole: ROLES.admin,
            items: [
                {
                    name: 'Live LLM activity',
                    href: '/admin/llm/activity',
                    icon: ic(Zap),
                    description: 'Real-time per-request LLM lifecycle dashboard'
                },
                {
                    name: 'AI configuration',
                    icon: ic(Cog),
                    description: 'Servers, providers, models, costs, semantic clustering',
                    children: [
                        {
                            name: 'General',
                            href: '/admin/config/ai',
                            exact: true,
                            icon: ic(Cog),
                            description: 'Global LLM knobs (budgets, defaults, context windows)'
                        },
                        {
                            name: 'Servers',
                            href: '/admin/config/ai/servers',
                            icon: ic(Server),
                            description: 'Local LLM servers (Ollama, llama-server, …)'
                        },
                        {
                            name: 'Providers',
                            href: '/admin/config/ai/providers',
                            icon: ic(Plug),
                            description: 'Cloud LLM providers (OpenAI, Anthropic, Azure)'
                        },
                        {
                            name: 'Managed instances',
                            href: '/admin/config/ai/managed',
                            icon: ic(Boxes),
                            description: 'Spawn, monitor, retire managed llama-server containers'
                        },
                        {
                            name: 'Model catalog',
                            href: '/admin/config/ai/models',
                            icon: ic(HardDrive),
                            description: 'Curated GGUF catalog + downloads'
                        },
                        {
                            name: 'Tool calling',
                            href: '/admin/config/ai/tool-calling',
                            icon: ic(Wrench),
                            description: 'Tool-call format compatibility matrix'
                        },
                        {
                            name: 'Request logs',
                            href: '/admin/config/ai/logs',
                            icon: ic(FileText),
                            description: 'Per-request trace tree + routing rationale'
                        },
                        {
                            name: 'Usage & costs',
                            href: '/admin/config/ai/usage',
                            icon: ic(DollarSign),
                            description: 'Per-caller spend, budget, projections'
                        },
                        {
                            name: 'Fixture pipeline',
                            href: '/admin/config/ai/fixtures',
                            icon: ic(Eye),
                            description: 'Capture + extract fixtures for training data'
                        },
                        {
                            name: 'Infrastructure',
                            href: '/admin/config/ai/infrastructure',
                            icon: ic(Cpu),
                            description: 'Docker engines, GPU capacity, allocation grid'
                        },
                        {
                            name: 'Semantic clustering',
                            href: '/admin/config/ai/semantic',
                            icon: ic(Brain),
                            description: 'Clustering thresholds, market intelligence weights'
                        }
                    ]
                }
            ]
        },
        {
            label: 'Scraper config',
            requiresRole: ROLES.admin,
            items: [
                {
                    name: 'Anti-bot',
                    href: '/admin/anti-bot',
                    icon: ic(ShieldCheck),
                    description: 'Circuit breakers, domain policies, session pool'
                },
                {
                    name: 'Proxy providers',
                    href: '/admin/config/proxy-providers',
                    icon: ic(Network),
                    description: 'Proxy rotation + reachability'
                },
                {
                    name: 'URL exclusions',
                    href: '/admin/config/url-exclusions',
                    icon: ic(Filter),
                    description: 'Regex / domain rules to skip URLs'
                },
                {
                    name: 'URL ranking',
                    href: '/admin/config/url-ranking-calibration',
                    icon: ic(Target),
                    description: 'Ranking algorithm calibration'
                },
                {
                    name: 'Scraping behavior',
                    href: '/admin/scraper-config/behavior',
                    icon: ic(Sliders),
                    description: 'Page timeouts, request delays, template + image limits'
                },
                {
                    name: 'Quality thresholds',
                    href: '/admin/scraper-config/quality',
                    icon: ic(ShieldAlert),
                    description: 'Auto-approve / review / reject + range guards'
                }
            ]
        },
        {
            label: 'Infrastructure',
            requiresRole: ROLES.adminSupport,
            items: [
                {
                    name: 'System status',
                    icon: ic(Eye),
                    description: 'CPU / MEM / disk / service health',
                    children: [
                        {
                            name: 'Resources',
                            href: '/admin/system',
                            exact: true,
                            icon: ic(Cpu),
                            description: 'CPU, memory, disk, network utilisation'
                        },
                        {
                            name: 'Services',
                            href: '/admin/system/services',
                            icon: ic(Server),
                            description: 'Per-service health + restart counters'
                        },
                        {
                            name: 'Performance',
                            href: '/admin/system/performance',
                            icon: ic(LineChart),
                            description: 'Latency, throughput, error rate'
                        },
                        {
                            name: 'Alerts',
                            href: '/admin/system/alerts',
                            icon: ic(Siren),
                            description: 'Active alerts, recent history, ack/resolve'
                        }
                    ]
                },
                {
                    name: 'Database',
                    href: '/admin/database',
                    icon: ic(Database),
                    description: 'DB health + destructive maintenance (SuperAdmin)'
                },
                {
                    name: 'Containers',
                    href: '/admin/infra/containers',
                    icon: ic(Boxes),
                    description: 'List + restart + tail logs for every container'
                },
                {
                    name: 'Audit & logs',
                    icon: ic(FileText),
                    description: 'Audit log, LLM logs, scraper logs, container logs',
                    children: [
                        {
                            name: 'System audit',
                            href: '/admin/audit',
                            exact: true,
                            icon: ic(FileText),
                            description: 'Operator actions, role grants, destructive ops'
                        },
                        {
                            name: 'LLM logs',
                            href: '/admin/audit/llm',
                            icon: ic(Wrench),
                            description: 'Per-request LLM trace + routing rationale'
                        }
                    ]
                },
                {
                    name: 'Autonomy',
                    href: '/admin/autonomy',
                    icon: ic(Bot),
                    description: 'Backlog, runs, cost — continuous-dev control plane'
                }
            ]
        },
        {
            label: 'Billing',
            requiresRole: ROLES.admin,
            items: [
                {
                    name: 'Overview',
                    href: '/admin/subscriptions',
                    exact: true,
                    icon: ic(CreditCard),
                    description: 'MRR, churn, ARPU, trial conversion'
                },
                {
                    name: 'Plans',
                    href: '/admin/subscriptions/plans',
                    icon: ic(Receipt),
                    description: 'Subscription plan CRUD'
                },
                {
                    name: 'Subscribers',
                    href: '/admin/subscriptions/users',
                    icon: ic(Users),
                    description: 'Per-user plan + payment state'
                },
                {
                    name: 'Payments',
                    href: '/admin/billing/payments',
                    icon: ic(DollarSign),
                    description: 'Invoices + failed charges, sourced live from Stripe'
                }
            ]
        },
        {
            label: 'Identity & access',
            requiresRole: ROLES.admin,
            items: [
                {
                    name: 'Users',
                    href: '/admin/users',
                    icon: ic(Users),
                    description: 'User CRUD, roles, lock, impersonate, MFA, API keys'
                },
                {
                    name: 'Roles & permissions',
                    href: '/admin/roles',
                    icon: ic(UserCog),
                    description: 'Role catalog + endpoint permission matrix'
                },
                {
                    name: 'OAuth providers',
                    href: '/admin/config/oauth',
                    icon: ic(KeyRound),
                    description: 'Google / Apple sign-in config + test handshake'
                }
            ]
        },
        {
            label: 'Settings',
            requiresRole: ROLES.admin,
            items: [
                {
                    name: 'System settings',
                    href: '/admin/config/system',
                    icon: ic(Cog),
                    description: 'Global app settings (logging, cache, DB pool, email)'
                },
                {
                    name: 'Feature flags',
                    href: '/admin/config/features',
                    icon: ic(Flag),
                    description: 'Rollout %, targeting, scheduled flips, audit'
                },
                {
                    name: 'Web push',
                    href: '/admin/push',
                    icon: ic(Bell),
                    description: 'VAPID keypair + test delivery'
                },
                {
                    name: 'Notifications',
                    href: '/admin/settings/notifications',
                    icon: ic(Bell),
                    description: 'Email / SMS / web push channel health + test send'
                },
                {
                    name: 'Import / export',
                    href: '/admin/settings/import-export',
                    icon: ic(GitCompare),
                    description: 'Export / import system configuration as JSON'
                }
            ]
        }
    ];
}

/** Flat list of every leaf item, used by the command palette + nav lookups. */
export function flattenMenuItems(groups: AdminMenuGroup[]): AdminMenuItem[] {
    const out: AdminMenuItem[] = [];
    for (const g of groups) {
        for (const i of g.items) {
            out.push(i);
            if (i.children) out.push(...i.children);
        }
    }
    return out;
}

/**
 * Find a menu item by name across all groups, recursing into children. Used by
 * `tabsForParent` to derive in-page tab strips from the menu config — works
 * for both top-level parents (e.g. "Analytics") and nested ones (e.g.
 * "Extracted" under Moderation).
 */
export function findMenuItem(name: string): AdminMenuItem | undefined {
    function search(items: AdminMenuItem[]): AdminMenuItem | undefined {
        for (const item of items) {
            if (item.name === name) return item;
            if (item.children) {
                const hit = search(item.children);
                if (hit) return hit;
            }
        }
        return undefined;
    }
    for (const g of buildAdminMenuGroups()) {
        const hit = search(g.items);
        if (hit) return hit;
    }
    return undefined;
}

/**
 * Returns the `AdminPage.tabs`-shaped array for the parent menu item with the
 * given name. Pending children are filtered out. Pages should call this in
 * place of hand-rolling a tab array so the sidebar order and the in-page tab
 * order stay locked together — change one, change both.
 *
 * Returns `[]` if no such parent exists or it has no children.
 */
export function tabsForParent(name: string): AdminPageTab[] {
    const parent = findMenuItem(name);
    if (!parent?.children) return [];
    return parent.children
        .filter((c) => !c.pending && c.href)
        .map((c) => ({
            id: c.href!,
            label: c.name,
            href: c.href!,
            icon: c.icon,
            exact: c.exact,
            badge: c.badge
        }));
}
