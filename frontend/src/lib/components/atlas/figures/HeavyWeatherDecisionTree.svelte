<script lang="ts">
  /**
   * Heavy Weather Decision Tree
   *
   * Visual flowchart showing the decision process as wind increases.
   * Color-coded by severity, interactive node expansion for details.
   */

  let expandedNode = $state<string | null>(null);

  function toggle(id: string) {
    expandedNode = expandedNode === id ? null : id;
  }

  interface TreeNode {
    id: string;
    label: string;
    force: string;
    color: string;
    colorBg: string;
    colorBorder: string;
    y: number;
    details: string;
    children?: TreeNode[];
  }

  const TREE: TreeNode[] = [
    {
      id: 'f4',
      label: 'Full Sail',
      force: 'F4-5 (11-21 kt)',
      color: '#22c55e',
      colorBg: 'rgba(34, 197, 94, 0.1)',
      colorBorder: 'rgba(34, 197, 94, 0.4)',
      y: 40,
      details: 'Comfortable sailing. Monitor conditions. Prepare to reef if wind builds. Ensure crew is briefed on heavy weather procedures.',
    },
    {
      id: 'f5',
      label: 'First Reef',
      force: 'F5-6 (17-27 kt)',
      color: '#eab308',
      colorBg: 'rgba(234, 179, 8, 0.1)',
      colorBorder: 'rgba(234, 179, 8, 0.4)',
      y: 110,
      details: 'Reef main early — it is always easier to reef before it becomes critical. Roll or change to smaller headsail. Clip on harnesses. Close hatches.',
    },
    {
      id: 'f6',
      label: 'Second Reef + Reduced Headsail',
      force: 'F6 (22-27 kt)',
      color: '#f97316',
      colorBg: 'rgba(249, 115, 22, 0.1)',
      colorBorder: 'rgba(249, 115, 22, 0.4)',
      y: 180,
      details: 'Deep reef in the main. Switch to storm jib or heavily furled genoa. Reduce speed to maintain control. Consider altering course for better angle to seas.',
    },
    {
      id: 'f7',
      label: 'Third Reef / Trysail + Storm Jib',
      force: 'F7 (28-33 kt)',
      color: '#ef4444',
      colorBg: 'rgba(239, 68, 68, 0.1)',
      colorBorder: 'rgba(239, 68, 68, 0.4)',
      y: 250,
      details: 'Maximum reef or switch to trysail. Storm jib only forward. Crew stays below unless essential. Safety gear mandatory. Consider tactical options below.',
    },
  ];

  interface TacticNode {
    id: string;
    label: string;
    pro: string;
    con: string;
    x: number;
  }

  const TACTICS: TacticNode[] = [
    {
      id: 'heave-to',
      label: 'Heave-to',
      pro: 'Comfortable, crew can rest. Maintains position. Easy to execute.',
      con: 'Drifts slowly downwind. Not ideal if lee shore nearby.',
      x: 60,
    },
    {
      id: 'run-off',
      label: 'Run Off',
      pro: 'Fast, reduces apparent wind. Good with sea room.',
      con: 'Risk of broaching or pitchpoling. Hard to stop.',
      x: 210,
    },
    {
      id: 'drogue',
      label: 'Deploy Drogue',
      pro: 'Controls speed when running. Prevents broaching.',
      con: 'Difficult to deploy/retrieve. Adds drag stress to stern fittings.',
      x: 360,
    },
    {
      id: 'lie-ahull',
      label: 'Lie Ahull',
      pro: 'No sail handling needed. Simple.',
      con: 'Beam-on to seas — risk of knockdown. Last resort only.',
      x: 510,
    },
  ];
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — click any node to expand its details
  </div>

  <svg viewBox="0 0 660 520" class="w-full max-w-[720px] mx-auto" role="img" aria-label="Heavy weather decision tree showing sail reduction steps and storm tactics">
    <defs>
      <marker id="hw-arrow" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#475569" />
      </marker>
      <filter id="hw-glow">
        <feGaussianBlur stdDeviation="3" result="blur" />
        <feMerge>
          <feMergeNode in="blur" />
          <feMergeNode in="SourceGraphic" />
        </feMerge>
      </filter>
    </defs>

    <!-- Background -->
    <rect x="0" y="0" width="660" height="520" rx="8" fill="#0f172a" />

    <!-- Title -->
    <text x="330" y="24" fill="#e2e8f0" font-size="12" font-weight="700" text-anchor="middle">
      Heavy Weather Sail Plan Progression
    </text>

    <!-- Main vertical flow nodes -->
    {#each TREE as node}
      <!-- Connector to next node -->
      {#if node.id !== 'f4'}
        <line x1="330" y1={node.y - 28} x2="330" y2={node.y} stroke="#475569" stroke-width="2" marker-end="url(#hw-arrow)" />
      {/if}

      <!-- Node box -->
      <g
        role="button"
        tabindex="0"
        onclick={() => toggle(node.id)}
        onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); toggle(node.id); } }}
        class="cursor-pointer"
        style="cursor: pointer;"
      >
        <rect
          x="160"
          y={node.y}
          width="340"
          height="48"
          rx="10"
          fill={expandedNode === node.id ? node.colorBg : '#1e293b'}
          stroke={expandedNode === node.id ? node.color : node.colorBorder}
          stroke-width={expandedNode === node.id ? 2 : 1.5}
          filter={expandedNode === node.id ? 'url(#hw-glow)' : ''}
        />
        <!-- Force label -->
        <text x="175" y={node.y + 20} fill={node.color} font-size="9" font-weight="700">{node.force}</text>
        <!-- Action label -->
        <text x="175" y={node.y + 36} fill="#e2e8f0" font-size="11" font-weight="600">{node.label}</text>
        <!-- Expand indicator -->
        <text x="485" y={node.y + 30} fill="#64748b" font-size="11" text-anchor="end">
          {expandedNode === node.id ? '\u25B2' : '\u25BC'}
        </text>
      </g>
    {/each}

    <!-- Expanded detail panel (below the selected main node) -->
    <!-- Using foreignObject for text wrapping -->

    <!-- Connector from last main node to tactics section -->
    <line x1="330" y1="298" x2="330" y2="320" stroke="#475569" stroke-width="2" marker-end="url(#hw-arrow)" />

    <!-- F8+ header -->
    <rect x="200" y="320" width="260" height="36" rx="10" fill="rgba(127, 29, 29, 0.3)" stroke="#dc2626" stroke-width="2" />
    <text x="220" y="336" fill="#dc2626" font-size="9" font-weight="700">F8+ (34+ kt) STORM / SURVIVAL</text>
    <text x="220" y="349" fill="#fca5a5" font-size="10" font-weight="600">Choose a tactic:</text>

    <!-- Branching lines to tactics -->
    {#each TACTICS as tactic, i}
      {@const cx = tactic.x + 60}
      <line
        x1="330"
        y1="356"
        x2={cx}
        y2="385"
        stroke="#475569"
        stroke-width="1.5"
        marker-end="url(#hw-arrow)"
      />
    {/each}

    <!-- Tactic nodes -->
    {#each TACTICS as tactic}
      {@const cx = tactic.x + 60}
      <g
        role="button"
        tabindex="0"
        onclick={() => toggle(tactic.id)}
        onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); toggle(tactic.id); } }}
        style="cursor: pointer;"
      >
        <rect
          x={tactic.x}
          y="388"
          width="120"
          height="36"
          rx="8"
          fill={expandedNode === tactic.id ? 'rgba(220, 38, 38, 0.15)' : '#1e293b'}
          stroke={expandedNode === tactic.id ? '#dc2626' : 'rgba(220, 38, 38, 0.4)'}
          stroke-width={expandedNode === tactic.id ? 2 : 1.2}
        />
        <text x={cx} y="410" fill="#fca5a5" font-size="10" font-weight="600" text-anchor="middle">{tactic.label}</text>
        <text x={cx} y="420" fill="#64748b" font-size="7" text-anchor="middle">
          {expandedNode === tactic.id ? 'click to close' : 'click for details'}
        </text>
      </g>
    {/each}

    <!-- Severity legend bar -->
    <g transform="translate(20, 485)">
      <text x="0" y="0" fill="#94a3b8" font-size="8" font-weight="600">SEVERITY</text>
      <rect x="60" y="-8" width="60" height="12" rx="3" fill="#22c55e" fill-opacity="0.4" />
      <text x="90" y="2" fill="#22c55e" font-size="7" text-anchor="middle" font-weight="600">Moderate</text>
      <rect x="125" y="-8" width="60" height="12" rx="3" fill="#eab308" fill-opacity="0.4" />
      <text x="155" y="2" fill="#eab308" font-size="7" text-anchor="middle" font-weight="600">Caution</text>
      <rect x="190" y="-8" width="60" height="12" rx="3" fill="#f97316" fill-opacity="0.4" />
      <text x="220" y="2" fill="#f97316" font-size="7" text-anchor="middle" font-weight="600">Serious</text>
      <rect x="255" y="-8" width="60" height="12" rx="3" fill="#ef4444" fill-opacity="0.4" />
      <text x="285" y="2" fill="#ef4444" font-size="7" text-anchor="middle" font-weight="600">Severe</text>
      <rect x="320" y="-8" width="60" height="12" rx="3" fill="#dc2626" fill-opacity="0.4" />
      <text x="350" y="2" fill="#dc2626" font-size="7" text-anchor="middle" font-weight="600">Survival</text>
    </g>
  </svg>

  <!-- Expandable detail panel (below SVG for better text wrapping) -->
  {#if expandedNode}
    {@const mainNode = TREE.find((n) => n.id === expandedNode)}
    {@const tacticNode = TACTICS.find((t) => t.id === expandedNode)}
    <div class="max-w-[720px] mx-auto rounded-lg border border-neutral-200 dark:border-neutral-800 bg-neutral-50 dark:bg-neutral-900 p-4">
      {#if mainNode}
        <div class="flex items-start gap-3">
          <div class="w-3 h-3 rounded-full mt-1 flex-shrink-0" style="background-color: {mainNode.color}"></div>
          <div>
            <div class="text-sm font-semibold text-neutral-900 dark:text-white">{mainNode.label} — {mainNode.force}</div>
            <div class="text-sm text-neutral-700 dark:text-neutral-300 mt-1">{mainNode.details}</div>
          </div>
        </div>
      {:else if tacticNode}
        <div>
          <div class="text-sm font-semibold text-neutral-900 dark:text-white mb-2">{tacticNode.label}</div>
          <div class="grid grid-cols-1 sm:grid-cols-2 gap-3 text-sm">
            <div class="rounded-lg bg-emerald-50 dark:bg-emerald-950/30 p-3">
              <div class="text-xs font-medium text-emerald-600 dark:text-emerald-400 uppercase tracking-wider mb-1">Advantages</div>
              <div class="text-neutral-700 dark:text-neutral-300">{tacticNode.pro}</div>
            </div>
            <div class="rounded-lg bg-coral-50 dark:bg-coral-950/30 p-3">
              <div class="text-xs font-medium text-coral-600 dark:text-coral-400 uppercase tracking-wider mb-1">Disadvantages</div>
              <div class="text-neutral-700 dark:text-neutral-300">{tacticNode.con}</div>
            </div>
          </div>
        </div>
      {/if}
    </div>
  {/if}

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Progressive sail reduction and storm tactics. Reef early, reef often. Always consider your sea room and crew capability.
  </figcaption>
</figure>
