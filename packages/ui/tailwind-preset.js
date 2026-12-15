/**
 * Shared design tokens for both portals.
 * `primary` is a deep teal, `ink` is the dark blue-green used for the navigation rail,
 * `accent` (amber) marks the active item and highlights.
 */
export default {
  darkMode: "class",
  theme: {
    extend: {
      fontFamily: {
        sans: ['Inter', 'ui-sans-serif', '"Segoe UI Variable"', '"Segoe UI"', 'system-ui', 'sans-serif'],
        mono: ['"JetBrains Mono"', 'ui-monospace', 'SFMono-Regular', 'Menlo', 'monospace'],
      },
      colors: {
        primary: {
          50: "#effafa", 100: "#d5f3f3", 200: "#aee6e8", 300: "#7cd2d7", 400: "#45b7bf",
          500: "#249ba5", 600: "#1a7f8a", 700: "#1a6571", 800: "#1b525c", 900: "#1b454d", 950: "#0c2c33",
        },
        ink: {
          50: "#f1f6f8", 100: "#dde8ec", 300: "#9db6bf", 400: "#6f8e9a", 500: "#4f707d",
          700: "#1c3a46", 800: "#122b35", 900: "#0b1c23", 950: "#07141a",
        },
        accent: { 300: "#fcd38a", 400: "#f7b955", 500: "#f2a33a", 600: "#d9861d" },
      },
      borderRadius: { xl: "0.875rem", "2xl": "1.125rem" },
      boxShadow: {
        card: "0 1px 2px rgb(15 40 50 / 0.05), 0 1px 3px rgb(15 40 50 / 0.04)",
        lift: "0 8px 24px -8px rgb(15 40 50 / 0.18)",
      },
      keyframes: {
        "slide-in": { from: { transform: "translateX(-100%)" }, to: { transform: "translateX(0)" } },
        "slide-in-right": { from: { transform: "translateX(100%)" }, to: { transform: "translateX(0)" } },
        "fade-in": { from: { opacity: "0" }, to: { opacity: "1" } },
      },
      animation: {
        "slide-in": "slide-in 180ms ease-out",
        "slide-in-right": "slide-in-right 200ms ease-out",
        "fade-in": "fade-in 150ms ease-out",
      },
    },
  },
};
