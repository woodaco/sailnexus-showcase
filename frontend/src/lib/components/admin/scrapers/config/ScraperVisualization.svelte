<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { gsap } from 'gsap';
	import * as THREE from 'three';

	let oceanContainer: HTMLDivElement;
	let oceanScene: THREE.Scene;
	let oceanRenderer: THREE.WebGLRenderer;
	let oceanCamera: THREE.PerspectiveCamera;
	let wavesMesh: THREE.Mesh;
	let animationFrame: number;

	// Audio system
	let audioContext: AudioContext;
	let audioInitialized = false;

	function initAudioContext() {
		if (audioInitialized) return;
		try {
			audioContext = new (window.AudioContext || (window as Window & { webkitAudioContext?: typeof AudioContext }).webkitAudioContext)();
			audioInitialized = true;
		} catch {
			// Web Audio not supported
		}
	}

	export function playSound(frequency: number, duration: number, volume: number = 0.1) {
		if (!audioInitialized) {
			initAudioContext();
		}
		if (!audioContext) return;

		const oscillator = audioContext.createOscillator();
		const gainNode = audioContext.createGain();

		oscillator.connect(gainNode);
		gainNode.connect(audioContext.destination);

		oscillator.frequency.value = frequency;
		oscillator.type = 'sine';

		gainNode.gain.setValueAtTime(0, audioContext.currentTime);
		gainNode.gain.linearRampToValueAtTime(volume, audioContext.currentTime + 0.01);
		gainNode.gain.exponentialRampToValueAtTime(0.01, audioContext.currentTime + duration);

		oscillator.start(audioContext.currentTime);
		oscillator.stop(audioContext.currentTime + duration);
	}

	export function playClickSound() {
		playSound(800, 0.1, 0.05);
	}

	export function playSoundEffect() {
		playSound(1200, 0.05, 0.02);
		setTimeout(() => playSound(1400, 0.05, 0.01), 50);
	}

	export function playSuccessSound() {
		playSound(523, 0.2, 0.1);
		setTimeout(() => playSound(659, 0.2, 0.1), 100);
		setTimeout(() => playSound(783, 0.3, 0.1), 200);
	}

	export function playErrorSound() {
		playSound(200, 0.3, 0.1);
	}

	export function createParticles() {
		const colors = ['#00ff88', '#0088ff', '#ff4488', '#ffaa00'];

		for (let i = 0; i < 20; i++) {
			const particle = document.createElement('div');
			particle.className = 'particle';
			particle.style.cssText = `
				position: absolute;
				width: 4px;
				height: 4px;
				background: ${colors[Math.floor(Math.random() * colors.length)]};
				border-radius: 50%;
				pointer-events: none;
				z-index: 1000;
			`;

			document.body.appendChild(particle);

			gsap.fromTo(particle,
				{
					x: window.innerWidth / 2,
					y: window.innerHeight / 2,
					scale: 0
				},
				{
					x: Math.random() * window.innerWidth,
					y: Math.random() * window.innerHeight,
					scale: 1,
					duration: 1,
					onComplete: () => particle.remove()
				}
			);
		}
	}

	export function triggerCompletionEffect() {
		createParticles();

		const progressBar = document.querySelector('.progress-glow');
		if (progressBar) {
			gsap.to(progressBar, {
				boxShadow: '0 0 20px #00ff88, 0 0 40px #00ff88, 0 0 60px #00ff88',
				duration: 0.5,
				yoyo: true,
				repeat: 3
			});
		}
	}

	export function animateEntrance() {
		setTimeout(() => {
			const gamingCard = document.querySelector('.gaming-ocean');
			const gamingInputs = document.querySelectorAll('.gaming-input');

			if (gamingCard) {
				gsap.fromTo(gamingCard,
					{ y: 50, opacity: 0, scale: 0.9 },
					{ y: 0, opacity: 1, scale: 1, duration: 0.8, ease: 'back.out(1.7)' }
				);
			}

			if (gamingInputs.length > 0) {
				gsap.fromTo(gamingInputs,
					{ x: -30, opacity: 0 },
					{ x: 0, opacity: 1, duration: 0.6, stagger: 0.1, delay: 0.3 }
				);
			}
		}, 100);
	}

	export function handleInputFocus(fieldName: string) {
		playSound(440, 0.1, 0.03);
		const fieldElement = document.querySelector(`.field-${fieldName}`);
		if (fieldElement) {
			gsap.to(fieldElement, { scale: 1.02, duration: 0.2 });
		}
	}

	export function handleInputBlur(fieldName: string) {
		const fieldElement = document.querySelector(`.field-${fieldName}`);
		if (fieldElement) {
			gsap.to(fieldElement, { scale: 1, duration: 0.2 });
		}
	}

	export function shakeErrors() {
		gsap.to('.error-field', { keyframes: { x: [-10, 10, -10, 10, 0] }, duration: 0.4 });
	}

	// 3D Ocean Background
	function initOceanBackground() {
		if (!oceanContainer) return;

		oceanScene = new THREE.Scene();
		oceanCamera = new THREE.PerspectiveCamera(75, oceanContainer.clientWidth / oceanContainer.clientHeight, 0.1, 1000);
		oceanRenderer = new THREE.WebGLRenderer({ alpha: true, antialias: true });

		oceanRenderer.setSize(oceanContainer.clientWidth, oceanContainer.clientHeight);
		oceanRenderer.setClearColor(0x000000, 0);
		oceanContainer.appendChild(oceanRenderer.domElement);

		const geometry = new THREE.PlaneGeometry(20, 20, 100, 100);
		const material = new THREE.MeshBasicMaterial({
			color: 0x006994,
			wireframe: true,
			transparent: true,
			opacity: 0.3
		});

		wavesMesh = new THREE.Mesh(geometry, material);
		wavesMesh.rotation.x = -Math.PI / 2;
		oceanScene.add(wavesMesh);

		oceanCamera.position.y = 5;
		oceanCamera.position.z = 10;
		oceanCamera.lookAt(0, 0, 0);

		animateOcean();
	}

	function animateOcean() {
		if (!wavesMesh || !oceanRenderer) return;

		const time = Date.now() * 0.001;
		const positions = wavesMesh.geometry.attributes.position;

		for (let i = 0; i < positions.count; i++) {
			const x = positions.getX(i);
			const z = positions.getZ(i);
			const y = Math.sin(x * 0.5 + time) * 0.5 + Math.cos(z * 0.3 + time * 1.2) * 0.3;
			positions.setY(i, y);
		}

		positions.needsUpdate = true;
		oceanRenderer.render(oceanScene, oceanCamera);
		animationFrame = requestAnimationFrame(animateOcean);
	}

	onMount(() => {
		initOceanBackground();
		animateEntrance();
	});

	onDestroy(() => {
		if (animationFrame) cancelAnimationFrame(animationFrame);
		if (oceanRenderer) oceanRenderer.dispose();
	});
</script>

<!-- 3D Ocean Background -->
<div bind:this={oceanContainer} class="absolute inset-0 -z-10 opacity-60"></div>

<style>
	@keyframes particle-fade {
		to {
			opacity: 0;
			transform: scale(0);
		}
	}
</style>
