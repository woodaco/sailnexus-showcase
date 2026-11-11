// See https://kit.svelte.dev/docs/types#app
// for information about these interfaces
declare global {
	namespace App {
		// interface Error {}
		// interface Locals {}
		// interface PageData {}
		// interface PageState {}
		// interface Platform {}
	}

	interface Window {
		THREE: typeof import('three');
		Globe: (...args: unknown[]) => unknown;
		gtag: (...args: unknown[]) => void;
		webkitAudioContext: typeof AudioContext;
		signalRConnection?: import('@microsoft/signalr').HubConnection;
		L?: typeof import('leaflet');
		gc?: () => void;
	}
}

export {};