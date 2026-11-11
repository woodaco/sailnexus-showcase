import { sveltekit } from '@sveltejs/kit/vite';
import { defineConfig, loadEnv } from 'vite';
import type { ProxyOptions } from 'vite';

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '');

  // Proxy target URL for forwarding /api requests to the backend.
  // PROXY_TARGET_URL (non-VITE prefixed) is used by E2E tests to set the dynamic backend URL
  // without exposing it to client code (which should use relative URLs through the proxy).
  // Falls back to VITE_PUBLIC_API_URL from .env, then the default dev URL.
  const apiUrl = process.env.PROXY_TARGET_URL || env.VITE_PUBLIC_API_URL || 'http://localhost:7106';
  
  return {
  plugins: [sveltekit()],
  server: {
    port: 3456,
    open: false,  // Don't auto-open browser (F5 startup handles this)
    proxy: {
      '/api': {
        target: apiUrl,
        changeOrigin: true,
        secure: false, // Allow self-signed certificates in development
        configure: (proxy: any, options: any) => {
          proxy.on('error', (err: any, req: any, res: any) => {
            console.log('[Vite Proxy] Error:', err.message);
            // Send a proper HTTP response instead of dropping the connection.
            // Without this, the browser gets a raw NetworkError which is
            // indistinguishable from an actual network outage and cannot be
            // retried gracefully by the frontend.
            if (res && !res.headersSent) {
              res.writeHead(502, { 'Content-Type': 'application/json' });
              // Do not leak the upstream apiUrl (host:port) into the response
              // body — it ends up in user-visible toasts. Log it server-side
              // only; the client gets a generic "backend unavailable" code.
              res.end(JSON.stringify({
                error: 'Backend unavailable',
                message: 'Cannot reach backend service. Please try again shortly.',
                code: 'BACKEND_UNAVAILABLE'
              }));
            }
          });
          proxy.on('proxyReq', (proxyReq: any, req: any, res: any) => {
            console.log('[Vite Proxy] Request:', req.method, req.url, '->', apiUrl);
          });
          proxy.on('proxyRes', (proxyRes: any, req: any, res: any) => {
            console.log('[Vite Proxy] Response:', proxyRes.statusCode, req.url);
          });
        }
      },
      '/scraperHub': {
        target: apiUrl,
        changeOrigin: true,
        secure: false,
        ws: true, // Enable WebSocket proxying
        configure: (proxy: any, options: any) => {
          proxy.on('error', (err: any, req: any, res: any) => {
            console.log('[Vite SignalR Proxy] Error:', err.message);
          });
        }
      },
      '/notificationHub': {
        target: apiUrl,
        changeOrigin: true,
        secure: false,
        ws: true, // Enable WebSocket proxying
        configure: (proxy: any, options: any) => {
          proxy.on('error', (err: any, req: any, res: any) => {
            console.log('[Vite SignalR Proxy] Error:', err.message);
          });
        }
      },
      '/priceUpdateHub': {
        target: apiUrl,
        changeOrigin: true,
        secure: false,
        ws: true, // Enable WebSocket proxying
        configure: (proxy: any, options: any) => {
          proxy.on('error', (err: any, req: any, res: any) => {
            console.log('[Vite SignalR Proxy] Error:', err.message);
          });
        }
      },
      '/schedulingHub': {
        target: apiUrl,
        changeOrigin: true,
        secure: false,
        ws: true, // Enable WebSocket proxying
        configure: (proxy: any, options: any) => {
          proxy.on('error', (err: any, req: any, res: any) => {
            console.log('[Vite SignalR Proxy] Error:', err.message);
          });
        }
      },
      '/recommendationHub': {
        target: apiUrl,
        changeOrigin: true,
        secure: false,
        ws: true, // Enable WebSocket proxying
        configure: (proxy: any, options: any) => {
          proxy.on('error', (err: any, req: any, res: any) => {
            console.log('[Vite SignalR Proxy] Error:', err.message);
          });
        }
      },
      '/semanticIntelligenceHub': {
        target: apiUrl,
        changeOrigin: true,
        secure: false,
        ws: true, // Enable WebSocket proxying
        configure: (proxy: any, options: any) => {
          proxy.on('error', (err: any, req: any, res: any) => {
            console.log('[Vite SignalR Proxy] Error:', err.message);
          });
        }
      },
      '/llmActivityHub': {
        target: apiUrl,
        changeOrigin: true,
        secure: false,
        ws: true,
        configure: (proxy: any, options: any) => {
          proxy.on('error', (err: any, req: any, res: any) => {
            console.log('[Vite SignalR Proxy] Error:', err.message);
          });
        }
      }
    }
  },
  ssr: {
    noExternal: ['three', 'three-globe', 'globe.gl', 'frame-ticker']
  },
  optimizeDeps: {
    include: ['leaflet', 'leaflet.markercluster', 'three', 'three-globe', 'globe.gl', 'frame-ticker']
  },
  define: {
    global: 'globalThis'
  },
  build: {
    outDir: 'build',
    emptyOutDir: true,
    commonjsOptions: {
      include: [/node_modules/],
      transformMixedEsModules: true
    },
    rollupOptions: {
      external: [],
      output: {
        globals: {
          'frame-ticker': 'FrameTicker'
        },
        // Manual chunks split heavy vendor deps off the initial entry chunk
        // so routes that don't need them don't pay for them. Each function
        // call returns the chunk name for a given module id; modules not
        // matched fall through to Rollup's default chunking + SvelteKit's
        // per-route splitting.
        manualChunks(id: string) {
          if (!id.includes('node_modules')) return undefined;

          // 3D / WebGL stack — only the constellation atlas uses these.
          if (
            id.includes('/three/') ||
            id.includes('/three-globe/') ||
            id.includes('/globe.gl/') ||
            id.includes('/frame-ticker/')
          ) {
            return 'vendor-three';
          }

          // Leaflet + markercluster — only the globe / map / hotspot views.
          if (id.includes('/leaflet/') || id.includes('/leaflet.markercluster/')) {
            return 'vendor-leaflet';
          }

          // Chart.js + date adapter — admin analytics + perf dashboards only.
          if (id.includes('/chart.js/') || id.includes('/chartjs-adapter-date-fns/')) {
            return 'vendor-chartjs';
          }

          // GSAP — used by the voyage globe + atlas labs only.
          if (id.includes('/gsap/')) {
            return 'vendor-gsap';
          }

          // Markdown renderer — atlas pages and docs only.
          if (id.includes('/marked/')) {
            return 'vendor-marked';
          }

          // SignalR client — needed app-wide once authenticated, but heavy
          // enough to deserve its own chunk so it can cache independently.
          if (id.includes('/@microsoft/signalr/')) {
            return 'vendor-signalr';
          }

          // d3 — pulled in transitively by chart libs and layerchart; same
          // logical lifetime as charts.
          if (id.includes('/d3-') || id.includes('/d3/')) {
            return 'vendor-d3';
          }

          return undefined;
        }
      }
    }
  }
  };
});