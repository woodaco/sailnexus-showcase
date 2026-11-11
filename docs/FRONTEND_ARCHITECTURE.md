# Svelte 5 Frontend Architecture

The frontend is a single-page application built with **SvelteKit** and
**Svelte 5**. It covers boat discovery, scraper management, market
analytics, the Atlas knowledge base, the Voyage journey timeline,
adaptive-learning admin tools, and the managed-LLM runtime UI.

> **For "which store / route / component lives where", reach for
> [FEATURE_MAP.md](./FEATURE_MAP.md#frontend)** first — it's the
> single-page inventory.
>
> For subsystem-specific frontend layouts, see:
> [VOYAGE.md](./VOYAGE.md),
> [ATLAS.md](./ATLAS.md),
> [ADAPTIVE_LEARNING.md](./ADAPTIVE_LEARNING.md),
> [MANAGED_LLM_SETUP.md](./MANAGED_LLM_SETUP.md),
> [ALERTS_NOTIFICATIONS.md](./ALERTS_NOTIFICATIONS.md).
> This doc covers cross-cutting patterns (state, routing, SignalR
> wiring, type generation) — not per-feature UI.

## Core Framework Stack

### SvelteKit Foundation
- **Framework**: SvelteKit (full-stack Svelte framework)
- **Svelte Version**: Svelte 5 with runes for reactive state management
- **TypeScript**: Full type safety across the application
- **Build Tool**: Vite for fast development and optimized builds
- **Routing**: File-based routing with layout hierarchy

### Styling & Components
- **CSS Framework**: TailwindCSS for utility-first styling
- **Component Library**: shadcn-svelte for consistent UI components
- **Icons**: Lucide icons via lucide-svelte
- **Animations**: Custom CSS animations and transitions

### State Management
- **Reactive State**: Svelte 5 runes (`$state`, `$derived`, `$effect`)
- **Stores**: Svelte stores for global state management
- **Real-time Updates**: SignalR integration for live data

## Application Structure

```
frontend/
├── src/
│   ├── routes/                    # File-based routing
│   │   ├── (marketing)/          # Marketing pages (landing, about)
│   │   ├── admin/                # Admin dashboard
│   │   │   ├── analytics/        # System analytics
│   │   │   ├── audit/            # Audit trails
│   │   │   ├── scrapers/         # Scraper management
│   │   │   └── monitoring/       # Health monitoring
│   │   └── app/                  # Main application
│   │       ├── dashboard/        # User dashboard
│   │       ├── search/           # Boat search
│   │       ├── analytics/        # Market analytics
│   │       ├── globe/            # 3D globe visualization
│   │       └── comparison/       # Boat comparison
│   ├── lib/
│   │   ├── components/           # Reusable components
│   │   │   ├── admin/           # Admin-specific components
│   │   │   ├── common/          # Shared components
│   │   │   ├── charts/          # Data visualization
│   │   │   └── ui/              # shadcn-svelte components
│   │   ├── services/            # API and external services
│   │   ├── stores/              # Global state stores
│   │   ├── types/               # TypeScript definitions
│   │   └── utils/               # Utility functions
│   └── styles/                  # Global styles
└── static/                      # Static assets
```

## Routing Architecture

### Layout Hierarchy
```svelte
<!-- src/routes/+layout.svelte -->
<script lang="ts">
  import { onMount } from 'svelte';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { notificationStore } from '$lib/stores/notificationStore.svelte';
  import Navigation from '$lib/components/layout/Navigation.svelte';
  
  onMount(() => {
    authStore.initialize();
    notificationStore.initialize();
  });
</script>

<div class="min-h-screen bg-background">
  <Navigation />
  <main class="container mx-auto px-4 py-8">
    <slot />
  </main>
</div>
```

### Route Groups
```typescript
// Marketing routes: (marketing)/
// - Landing page, about, pricing, contact

// Admin routes: admin/
// - Dashboard, scrapers, analytics, audit trails

// App routes: app/
// - User dashboard, search, analytics, globe view
```

## State Management with Svelte 5 Runes

### Global State Stores
```typescript
// lib/stores/authStore.svelte.ts
import { browser } from '$app/environment';

class AuthStore {
  private user = $state<User | null>(null);
  private token = $state<string | null>(null);
  private isLoading = $state(false);
  
  // Derived reactive values
  isAuthenticated = $derived(!!this.user && !!this.token);
  isAdmin = $derived(this.user?.role === 'Admin');
  
  constructor() {
    if (browser) {
      this.initialize();
    }
  }
  
  async initialize() {
    this.isLoading = true;
    
    try {
      const storedToken = localStorage.getItem('auth_token');
      if (storedToken) {
        this.token = storedToken;
        await this.fetchUser();
      }
    } finally {
      this.isLoading = false;
    }
  }
  
  async login(email: string, password: string) {
    const response = await apiService.post('/auth/login', { email, password });
    
    if (response.success) {
      this.token = response.data.token;
      this.user = response.data.user;
      localStorage.setItem('auth_token', this.token);
    }
    
    return response;
  }
  
  logout() {
    this.user = null;
    this.token = null;
    localStorage.removeItem('auth_token');
  }
}

export const authStore = new AuthStore();
```

### Component State Management
```svelte
<!-- lib/components/admin/ScraperCard.svelte -->
<script lang="ts">
  import type { ScraperConfiguration } from '$lib/types/scraper';
  import { scraperStore } from '$lib/stores/scraperStore.svelte';
  import { Button } from '$lib/components/ui/button';
  
  interface Props {
    scraper: ScraperConfiguration;
  }
  
  let { scraper }: Props = $props();
  
  // Local reactive state
  let isStarting = $state(false);
  let lastRun = $state<ScraperRun | null>(null);
  
  // Derived state
  let statusColor = $derived(() => {
    switch (scraper.status) {
      case 'Running': return 'text-green-600';
      case 'Failed': return 'text-red-600';
      case 'Paused': return 'text-yellow-600';
      default: return 'text-gray-600';
    }
  });
  
  // Effects for side effects
  $effect(() => {
    if (scraper.id) {
      loadLastRun();
    }
  });
  
  async function startScraper() {
    isStarting = true;
    
    try {
      const result = await scraperStore.startScraper(scraper.id);
      if (result.success) {
        // Success handled by store
      }
    } finally {
      isStarting = false;
    }
  }
  
  async function loadLastRun() {
    lastRun = await scraperStore.getLastRun(scraper.id);
  }
</script>

<div class="bg-white rounded-lg shadow-md p-6">
  <div class="flex justify-between items-start mb-4">
    <h3 class="text-lg font-semibold">{scraper.name}</h3>
    <span class="text-sm {statusColor}">{scraper.status}</span>
  </div>
  
  <div class="grid grid-cols-2 gap-4 mb-4">
    <div>
      <span class="text-sm text-gray-500">Last Run</span>
      <p class="font-medium">
        {lastRun ? formatDate(lastRun.startTime) : 'Never'}
      </p>
    </div>
    <div>
      <span class="text-sm text-gray-500">Items Found</span>
      <p class="font-medium">{lastRun?.itemsFound ?? 0}</p>
    </div>
  </div>
  
  <Button 
    onclick={startScraper} 
    disabled={isStarting || scraper.status === 'Running'}
    class="w-full"
  >
    {isStarting ? 'Starting...' : 'Start Scraper'}
  </Button>
</div>
```

## Real-time Communication (SignalR)

### SignalR Service Integration
```typescript
// lib/services/signalrService.svelte.ts
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { browser } from '$app/environment';

class SignalRService {
  private connection: HubConnection | null = $state(null);
  private isConnected = $state(false);
  private reconnectAttempts = $state(0);
  
  constructor() {
    if (browser) {
      this.initialize();
    }
  }
  
  async initialize() {
    this.connection = new HubConnectionBuilder()
      .withUrl('/scraperHub', {
        accessTokenFactory: () => authStore.token || ''
      })
      .withAutomaticReconnect([0, 2000, 10000, 30000])
      .configureLogging(LogLevel.Information)
      .build();
    
    // Connection event handlers
    this.connection.onreconnecting(() => {
      this.isConnected = false;
      this.reconnectAttempts++;
    });
    
    this.connection.onreconnected(() => {
      this.isConnected = true;
      this.reconnectAttempts = 0;
    });
    
    this.connection.onclose(() => {
      this.isConnected = false;
    });
    
    // Register event handlers
    this.setupEventHandlers();
    
    try {
      await this.connection.start();
      this.isConnected = true;
    } catch (error) {
      console.error('SignalR connection failed:', error);
    }
  }
  
  private setupEventHandlers() {
    if (!this.connection) return;
    
    // Scraper events
    this.connection.on('ScrapingStarted', (data) => {
      scraperStore.handleScrapingStarted(data);
      notificationStore.addNotification({
        type: 'info',
        message: `Scraper "${data.scraperName}" started`
      });
    });
    
    this.connection.on('ScrapingProgress', (data) => {
      scraperStore.handleScrapingProgress(data);
    });
    
    this.connection.on('ScrapingCompleted', (data) => {
      scraperStore.handleScrapingCompleted(data);
      notificationStore.addNotification({
        type: 'success',
        message: `Scraper "${data.scraperName}" completed: ${data.newListings} items found`
      });
    });
    
    this.connection.on('ScrapingError', (data) => {
      scraperStore.handleScrapingError(data);
      notificationStore.addNotification({
        type: 'error',
        message: `Scraper "${data.scraperName}" failed: ${data.error}`
      });
    });
  }
}

export const signalrService = new SignalRService();
```

## API Service Layer

### Centralized API Client
```typescript
// lib/services/apiService.ts
import { authStore } from '$lib/stores/authStore.svelte';

interface ApiResponse<T = any> {
  success: boolean;
  data?: T;
  error?: string;
  errors?: Record<string, string[]>;
}

class ApiService {
  private baseUrl = '/api';
  
  private async request<T>(
    method: string,
    endpoint: string,
    data?: any,
    options: RequestInit = {}
  ): Promise<ApiResponse<T>> {
    const url = `${this.baseUrl}${endpoint}`;
    
    const config: RequestInit = {
      method,
      headers: {
        'Content-Type': 'application/json',
        'Authorization': `Bearer ${authStore.token}`,
        ...options.headers
      },
      ...options
    };
    
    if (data && ['POST', 'PUT', 'PATCH'].includes(method)) {
      config.body = JSON.stringify(data);
    }
    
    try {
      const response = await fetch(url, config);
      
      if (response.status === 401) {
        authStore.logout();
        goto('/login');
        throw new Error('Unauthorized');
      }
      
      const result = await response.json();
      
      return {
        success: response.ok,
        data: response.ok ? result : undefined,
        error: !response.ok ? result.message || 'An error occurred' : undefined,
        errors: result.errors
      };
    } catch (error) {
      return {
        success: false,
        error: error instanceof Error ? error.message : 'Network error'
      };
    }
  }
  
  async get<T>(endpoint: string, options?: RequestInit): Promise<ApiResponse<T>> {
    return this.request<T>('GET', endpoint, undefined, options);
  }
  
  async post<T>(endpoint: string, data?: any, options?: RequestInit): Promise<ApiResponse<T>> {
    return this.request<T>('POST', endpoint, data, options);
  }
  
  async put<T>(endpoint: string, data?: any, options?: RequestInit): Promise<ApiResponse<T>> {
    return this.request<T>('PUT', endpoint, data, options);
  }
  
  async delete<T>(endpoint: string, options?: RequestInit): Promise<ApiResponse<T>> {
    return this.request<T>('DELETE', endpoint, undefined, options);
  }
}

export const apiService = new ApiService();
```

## Component Architecture

### shadcn-svelte UI Components
```svelte
<!-- lib/components/ui/button/button.svelte -->
<script lang="ts">
  import type { HTMLButtonAttributes } from 'svelte/elements';
  import { cn } from '$lib/utils';
  
  interface Props extends HTMLButtonAttributes {
    variant?: 'default' | 'destructive' | 'outline' | 'secondary' | 'ghost' | 'link';
    size?: 'default' | 'sm' | 'lg' | 'icon';
    class?: string;
  }
  
  let {
    variant = 'default',
    size = 'default',
    class: className,
    children,
    ...props
  }: Props = $props();
  
  const variants = {
    default: 'bg-primary text-primary-foreground hover:bg-primary/90',
    destructive: 'bg-destructive text-destructive-foreground hover:bg-destructive/90',
    outline: 'border border-input bg-background hover:bg-accent hover:text-accent-foreground',
    secondary: 'bg-secondary text-secondary-foreground hover:bg-secondary/80',
    ghost: 'hover:bg-accent hover:text-accent-foreground',
    link: 'text-primary underline-offset-4 hover:underline'
  };
  
  const sizes = {
    default: 'h-10 px-4 py-2',
    sm: 'h-9 rounded-md px-3',
    lg: 'h-11 rounded-md px-8',
    icon: 'h-10 w-10'
  };
</script>

<button
  class={cn(
    'inline-flex items-center justify-center rounded-md text-sm font-medium ring-offset-background transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 disabled:pointer-events-none disabled:opacity-50',
    variants[variant],
    sizes[size],
    className
  )}
  {...props}
>
  {@render children?.()}
</button>
```

### Data Visualization Components
```svelte
<!-- lib/components/charts/PriceTrendChart.svelte -->
<script lang="ts">
  import { onMount } from 'svelte';
  import Chart from 'chart.js/auto';
  import type { PriceTrendData } from '$lib/types/analytics';
  
  interface Props {
    data: PriceTrendData[];
    title?: string;
  }
  
  let { data, title = 'Price Trends' }: Props = $props();
  
  let canvasElement: HTMLCanvasElement;
  let chart: Chart | null = null;
  
  // Reactive chart data
  let chartData = $derived(() => ({
    labels: data.map(d => new Date(d.date).toLocaleDateString()),
    datasets: [{
      label: 'Average Price',
      data: data.map(d => d.averagePrice),
      borderColor: 'rgb(59, 130, 246)',
      backgroundColor: 'rgba(59, 130, 246, 0.1)',
      tension: 0.4
    }]
  }));
  
  // Update chart when data changes
  $effect(() => {
    if (chart && chartData) {
      chart.data = chartData;
      chart.update();
    }
  });
  
  onMount(() => {
    chart = new Chart(canvasElement, {
      type: 'line',
      data: chartData,
      options: {
        responsive: true,
        plugins: {
          title: {
            display: true,
            text: title
          }
        },
        scales: {
          y: {
            beginAtZero: false,
            ticks: {
              callback: function(value) {
                return '$' + value.toLocaleString();
              }
            }
          }
        }
      }
    });
    
    return () => {
      chart?.destroy();
    };
  });
</script>

<div class="w-full h-64">
  <canvas bind:this={canvasElement}></canvas>
</div>
```

## Advanced Features

### 3D Globe Visualization
```svelte
<!-- lib/components/globe/GlobeVisualization.svelte -->
<script lang="ts">
  import { onMount } from 'svelte';
  import * as THREE from 'three';
  import type { BoatListing } from '$lib/types/boat';
  
  interface Props {
    listings: BoatListing[];
  }
  
  let { listings }: Props = $props();
  
  let containerElement: HTMLDivElement;
  let scene: THREE.Scene;
  let camera: THREE.PerspectiveCamera;
  let renderer: THREE.WebGLRenderer;
  let globe: THREE.Mesh;
  
  onMount(() => {
    initializeGlobe();
    addBoatMarkers();
    startAnimation();
    
    return () => {
      renderer?.dispose();
    };
  });
  
  function initializeGlobe() {
    // Scene setup
    scene = new THREE.Scene();
    camera = new THREE.PerspectiveCamera(75, window.innerWidth / window.innerHeight, 0.1, 1000);
    renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
    
    renderer.setSize(containerElement.clientWidth, containerElement.clientHeight);
    containerElement.appendChild(renderer.domElement);
    
    // Globe geometry
    const geometry = new THREE.SphereGeometry(5, 32, 32);
    const material = new THREE.MeshBasicMaterial({
      map: new THREE.TextureLoader().load('/earth-texture.jpg'),
      transparent: true
    });
    
    globe = new THREE.Mesh(geometry, material);
    scene.add(globe);
    
    camera.position.z = 10;
  }
  
  function addBoatMarkers() {
    listings.forEach(listing => {
      if (listing.latitude && listing.longitude) {
        const marker = createBoatMarker(listing);
        const position = latLongToVector3(listing.latitude, listing.longitude, 5.1);
        marker.position.copy(position);
        scene.add(marker);
      }
    });
  }
  
  function createBoatMarker(listing: BoatListing): THREE.Mesh {
    const geometry = new THREE.SphereGeometry(0.05, 8, 8);
    const material = new THREE.MeshBasicMaterial({
      color: getPriceColor(listing.price)
    });
    
    const marker = new THREE.Mesh(geometry, material);
    marker.userData = { listing };
    
    return marker;
  }
  
  function latLongToVector3(lat: number, lon: number, radius: number): THREE.Vector3 {
    const phi = (90 - lat) * (Math.PI / 180);
    const theta = (lon + 180) * (Math.PI / 180);
    
    const x = -(radius * Math.sin(phi) * Math.cos(theta));
    const z = radius * Math.sin(phi) * Math.sin(theta);
    const y = radius * Math.cos(phi);
    
    return new THREE.Vector3(x, y, z);
  }
  
  function getPriceColor(price: number): number {
    // Color coding based on price ranges
    if (price < 50000) return 0x00ff00;  // Green
    if (price < 200000) return 0xffff00; // Yellow
    if (price < 500000) return 0xff8800; // Orange
    return 0xff0000; // Red
  }
  
  function startAnimation() {
    function animate() {
      requestAnimationFrame(animate);
      
      globe.rotation.y += 0.005;
      renderer.render(scene, camera);
    }
    
    animate();
  }
</script>

<div bind:this={containerElement} class="w-full h-full min-h-[600px]"></div>
```

### Responsive Data Tables
```svelte
<!-- lib/components/common/DataTable.svelte -->
<script lang="ts" generics="T">
  import { createTable, Render, Subscribe } from 'svelte-headless-table';
  import { addPagination, addSortBy, addTableFilter } from 'svelte-headless-table/plugins';
  import { readable } from 'svelte/store';
  
  interface Props {
    data: T[];
    columns: Record<string, any>;
  }
  
  let { data, columns }: Props = $props();
  
  const table = createTable(readable(data), {
    page: addPagination(),
    sort: addSortBy(),
    filter: addTableFilter({
      fn: ({ filterValue, value }) => value.toLowerCase().includes(filterValue.toLowerCase())
    })
  });
  
  const tableColumns = table.createColumns(columns);
  
  const { headerRows, pageRows, tableAttrs, tableBodyAttrs, pluginStates } = table.createViewModel(tableColumns);
  
  const { hasNextPage, hasPreviousPage, pageIndex } = pluginStates.page;
  const { filterValue } = pluginStates.filter;
</script>

<div class="space-y-4">
  <!-- Search -->
  <input
    class="w-full px-3 py-2 border border-gray-300 rounded-md"
    placeholder="Search..."
    type="text"
    bind:value={$filterValue}
  />
  
  <!-- Table -->
  <div class="overflow-x-auto">
    <table {...$tableAttrs} class="w-full border-collapse border border-gray-300">
      <thead>
        {#each $headerRows as headerRow}
          <Subscribe rowAttrs={headerRow.attrs()}>
            <tr class="bg-gray-50">
              {#each headerRow.cells as cell (cell.id)}
                <Subscribe attrs={cell.attrs()} let:attrs props={cell.props()}>
                  <th
                    {...attrs}
                    class="border border-gray-300 px-4 py-2 text-left font-medium"
                  >
                    <Render of={cell.render()} />
                  </th>
                </Subscribe>
              {/each}
            </tr>
          </Subscribe>
        {/each}
      </thead>
      
      <tbody {...$tableBodyAttrs}>
        {#each $pageRows as row (row.id)}
          <Subscribe rowAttrs={row.attrs()}>
            <tr class="hover:bg-gray-50">
              {#each row.cells as cell (cell.id)}
                <Subscribe attrs={cell.attrs()}>
                  <td class="border border-gray-300 px-4 py-2">
                    <Render of={cell.render()} />
                  </td>
                </Subscribe>
              {/each}
            </tr>
          </Subscribe>
        {/each}
      </tbody>
    </table>
  </div>
  
  <!-- Pagination -->
  <div class="flex items-center justify-between">
    <button
      class="px-4 py-2 text-sm font-medium text-gray-500 bg-white border border-gray-300 rounded-md hover:bg-gray-50 disabled:opacity-50"
      disabled={!$hasPreviousPage}
      onclick={() => pluginStates.page.previousPage()}
    >
      Previous
    </button>
    
    <span class="text-sm text-gray-700">
      Page {$pageIndex + 1}
    </span>
    
    <button
      class="px-4 py-2 text-sm font-medium text-gray-500 bg-white border border-gray-300 rounded-md hover:bg-gray-50 disabled:opacity-50"
      disabled={!$hasNextPage}
      onclick={() => pluginStates.page.nextPage()}
    >
      Next
    </button>
  </div>
</div>
```

## Performance Optimizations

### Lazy Loading and Code Splitting
```typescript
// Dynamic imports for large components
const GlobeVisualization = lazy(() => import('$lib/components/globe/GlobeVisualization.svelte'));
const AdvancedAnalytics = lazy(() => import('$lib/components/analytics/AdvancedAnalytics.svelte'));

// Route-based code splitting automatically handled by SvelteKit
```

### Virtual Scrolling for Large Lists
```svelte
<!-- lib/components/common/VirtualList.svelte -->
<script lang="ts" generics="T">
  import { onMount } from 'svelte';
  
  interface Props {
    items: T[];
    itemHeight: number;
    visibleCount?: number;
  }
  
  let { items, itemHeight, visibleCount = 10 }: Props = $props();
  
  let scrollTop = $state(0);
  let containerHeight = $state(visibleCount * itemHeight);
  
  // Calculate visible range
  let startIndex = $derived(Math.floor(scrollTop / itemHeight));
  let endIndex = $derived(Math.min(startIndex + visibleCount, items.length));
  let visibleItems = $derived(items.slice(startIndex, endIndex));
  
  // Virtual positioning
  let totalHeight = $derived(items.length * itemHeight);
  let offsetY = $derived(startIndex * itemHeight);
</script>

<div
  class="overflow-auto"
  style:height="{containerHeight}px"
  onscroll={(e) => scrollTop = e.currentTarget.scrollTop}
>
  <div style:height="{totalHeight}px" style:position="relative">
    <div style:transform="translateY({offsetY}px)">
      {#each visibleItems as item, index (startIndex + index)}
        <div style:height="{itemHeight}px">
          <slot {item} index={startIndex + index} />
        </div>
      {/each}
    </div>
  </div>
</div>
```

## Build and Deployment

### Vite Configuration
```typescript
// vite.config.ts
import { sveltekit } from '@sveltejs/kit/vite';
import { defineConfig } from 'vite';

export default defineConfig({
  plugins: [sveltekit()],
  server: {
    proxy: {
      '/api': 'http://localhost:5000',
      '/scraperHub': {
        target: 'http://localhost:5000',
        ws: true
      }
    }
  },
  build: {
    rollupOptions: {
      output: {
        manualChunks: {
          vendor: ['svelte', '@sveltejs/kit'],
          ui: ['@radix-ui/react-avatar', '@radix-ui/react-button'],
          charts: ['chart.js', 'three']
        }
      }
    }
  }
});
```

### Production Optimization
```typescript
// svelte.config.js
import adapter from '@sveltejs/adapter-static';

export default {
  kit: {
    adapter: adapter({
      pages: 'build',
      assets: 'build',
      fallback: undefined,
      precompress: false,
      strict: true
    }),
    prerender: {
      handleHttpError: 'warn',
      handleMissingId: 'warn'
    }
  }
};
```

## Generated DTO types

Backend DTO shapes surface to the frontend via an OpenAPI codegen step — no
hand-copying of request/response contracts. The workflow:

1. Start the backend stack (`./scripts/dev.sh up`) so Swagger is reachable at
   `http://127.0.0.1:7107/swagger/v1/swagger.json`.
2. From `frontend/`, run `npm run generate-types`. This calls
   `scripts/generate-frontend-types.sh`, which fetches the spec and
   regenerates `frontend/src/lib/types/generated/` using the
   `typescript-fetch` generator of `@openapitools/openapi-generator-cli`.
3. Commit the regenerated output alongside the backend DTO change.

The step is intentionally **not** wired into `prebuild` — production / CI
builds must succeed without a running backend. Run it manually whenever
backend DTOs change.

A few hand-written DTO files remain alongside the generated surface
(`scraper.ts`, `scraper.d.ts`, `scraperServiceConfiguration.ts`) for
ergonomic types that don't 1:1 mirror a backend DTO. Don't add new
hand-written files for shapes that *do* come from a backend DTO —
extend the generator output instead.

