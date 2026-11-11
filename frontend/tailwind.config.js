import { fontFamily } from "tailwindcss/defaultTheme";

/** @type {import('tailwindcss').Config} */
module.exports = {
  darkMode: ["class"],
  content: [
	"./src/**/*.{html,js,svelte,ts}",
	"./src/lib/components/**/*.{html,js,svelte,ts}",
	"./index.html"
  ],
  safelist: [
	"dark",
	"rounded-lg", "rounded-md", "rounded-sm", "rounded-xl", "rounded-2xl", "rounded-3xl", "rounded-full",
	// Opacity classes for maritime styling
	{ pattern: /(bg|border|text)-(slate|cyan|blue|red|green|emerald|yellow|orange|purple|amber)-(100|200|300|400|500|600|700|800|900)\/(5|8|10|15|20|30|40|50|60|70|80|90)/ },
	{ pattern: /(from|to|via)-(slate|cyan|blue|red|green|emerald|yellow|orange|purple|amber)-(100|200|300|400|500|600|700|800|900)\/(5|8|10|15|20|30|40|50|60|70|80|90)/ }
  ],
  theme: {
	container: {
	  center: true,
	  padding: "2rem",
	  screens: {
		"2xl": "1400px",
		"xlp": "1150px",
	  },
	},
	extend: {
	  screens: {
		"3xl": "1920px",
		"4xl": "2560px",
		"5xl": "3200px",
	  },
	  colors: {
		border: "hsl(var(--border))",
		input: "hsl(var(--input))",
		ring: "hsl(var(--ring))",
		background: "hsl(var(--background))",
		foreground: "hsl(var(--foreground))",
		primary: {
		  DEFAULT: "hsl(var(--primary))",
		  foreground: "hsl(var(--primary-foreground))",
		},
		secondary: {
		  DEFAULT: "hsl(var(--secondary))",
		  foreground: "hsl(var(--secondary-foreground))",
		},
		destructive: {
		  DEFAULT: "hsl(var(--destructive))",
		  foreground: "hsl(var(--destructive-foreground))",
		},
		muted: {
		  DEFAULT: "hsl(var(--muted))",
		  foreground: "hsl(var(--muted-foreground))",
		},
		accent: {
		  DEFAULT: "hsl(var(--accent))",
		  foreground: "hsl(var(--accent-foreground))",
		},
		popover: {
		  DEFAULT: "hsl(var(--popover))",
		  foreground: "hsl(var(--popover-foreground))",
		},
		card: {
		  DEFAULT: "hsl(var(--card))",
		  foreground: "hsl(var(--card-foreground))",
		},
		ocean: {
		  50: "var(--color-ocean-50)",
		  100: "var(--color-ocean-100)",
		  200: "var(--color-ocean-200)",
		  300: "var(--color-ocean-300)",
		  400: "var(--color-ocean-400)",
		  500: "var(--color-ocean-500)",
		  600: "var(--color-ocean-600)",
		  700: "var(--color-ocean-700)",
		  800: "var(--color-ocean-800)",
		  900: "var(--color-ocean-900)",
		  950: "var(--color-ocean-950)",
		},
		aqua: {
		  50: "var(--color-aqua-50)",
		  100: "var(--color-aqua-100)",
		  200: "var(--color-aqua-200)",
		  300: "var(--color-aqua-300)",
		  400: "var(--color-aqua-400)",
		  500: "var(--color-aqua-500)",
		  600: "var(--color-aqua-600)",
		  700: "var(--color-aqua-700)",
		  800: "var(--color-aqua-800)",
		  900: "var(--color-aqua-900)",
		  950: "var(--color-aqua-950)",
		},
		coral: {
		  50: "var(--color-coral-50)",
		  100: "var(--color-coral-100)",
		  200: "var(--color-coral-200)",
		  300: "var(--color-coral-300)",
		  400: "var(--color-coral-400)",
		  500: "var(--color-coral-500)",
		  600: "var(--color-coral-600)",
		  700: "var(--color-coral-700)",
		  800: "var(--color-coral-800)",
		  900: "var(--color-coral-900)",
		  950: "var(--color-coral-950)",
		},
		sunset: {
		  50: "var(--color-sunset-50)",
		  100: "var(--color-sunset-100)",
		  200: "var(--color-sunset-200)",
		  300: "var(--color-sunset-300)",
		  400: "var(--color-sunset-400)",
		  500: "var(--color-sunset-500)",
		  600: "var(--color-sunset-600)",
		  700: "var(--color-sunset-700)",
		  800: "var(--color-sunset-800)",
		  900: "var(--color-sunset-900)",
		  950: "var(--color-sunset-950)",
		},
	  },
	  borderRadius: {
		lg: "0.625rem",
		md: "0.5rem",
		sm: "0.375rem",
	  },
	  fontFamily: {
		sans: ["Inter", ...fontFamily.sans],
		display: ["Cal Sans", "Inter", ...fontFamily.sans],
		serif: ["Merriweather", "Georgia", ...fontFamily.serif],
		mono: ["JetBrains Mono", "Consolas", ...fontFamily.mono],
	  },
	},
  },
  plugins: [require("@tailwindcss/typography"), require("@tailwindcss/container-queries")],
};