// Ocean energy model — drives interactive footer waves
// Events pulse energy in, tick() decays it each frame

let energy = $state(0);
let tintColor = $state<string | null>(null);
let tintOpacity = $state(0);

function pulse(amount: number, color?: string) {
	energy = Math.min(1, energy + amount);
	if (color) {
		tintColor = color;
		tintOpacity = 1;
	}
}

function tick() {
	energy *= 0.997;
	tintOpacity *= 0.96;
	// Zero out tiny values to avoid endless micro-updates
	if (energy < 0.001) energy = 0;
	if (tintOpacity < 0.01) tintOpacity = 0;
}

export const oceanState = {
	get energy() { return energy; },
	get tintColor() { return tintColor; },
	get tintOpacity() { return tintOpacity; },
	pulse,
	tick
};
