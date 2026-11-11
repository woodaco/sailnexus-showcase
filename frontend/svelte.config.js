import adapter from '@sveltejs/adapter-static';
import { vitePreprocess } from '@sveltejs/vite-plugin-svelte';
import { mdsvex } from 'mdsvex';

/** @type {import('@sveltejs/kit').Config} */
const config = {
	extensions: ['.svelte', '.svx', '.md'],
	preprocess: [
		vitePreprocess(),
		mdsvex({
			extensions: ['.svx', '.md'],
			// Layouts can be added in Phase 1 when the codex reader lands.
			// For now we only wire the preprocessor so any .md/.svx files
			// added later compile without reconfiguring.
			smartypants: {
				dashes: 'oldschool'
			}
		})
	],
	compilerOptions: {
		runes: true
	},
	kit: {
		adapter: adapter({
			// Stage adapter output in `build-staging/`, not `build/`, so the
			// final `build/` directory is never atomically renamed. The
			// `postbuild` script rsyncs `build-staging/` → `build/` in-place
			// with --delete, which keeps the bind-mounted backend-e2e
			// container's view of `/app/wwwroot/dist` valid across rebuilds.
			// Without this, the rename swapped the inode that Docker's bind
			// mount pointed at and the running backend served stale (or
			// missing) assets until a container restart.
			//
			// `fallback` is the SPA shell for client-rendered routes
			// (`/app/**`, `/admin/**`, etc.). It MUST NOT collide with a
			// prerendered route's emitted filename — the previous
			// `fallback: 'index.html'` overwrote the prerendered homepage
			// every build with the empty SPA shell, which is what made
			// T-0470's "every marketing route returns the 3132-byte shell"
			// symptom appear even after `prerender = true` was set. Naming
			// the fallback `app.html` keeps SPA routing intact (the backend
			// rewrite map serves it for `/app/*` paths) while letting `/`,
			// `/pricing`, `/learn`, etc. ship their real prerendered HTML.
			pages: 'build-staging',
			assets: 'build-staging',
			fallback: 'app.html'
		}),
		alias: {
			$lib: 'src/lib'
		}
	}
};

export default config;
