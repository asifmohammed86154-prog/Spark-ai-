import type { Config } from "tailwindcss";

const config: Config = {
  content: ["./app/**/*.{ts,tsx}", "./components/**/*.{ts,tsx}"],
  theme: {
    extend: {
      colors: {
        void: "#05060d",
        ink: "#0b0d16",
        panel: "#12141f",
        mist: "#c9d0e8",
        aurora: {
          teal: "#5eead4",
          indigo: "#818cf8",
          pink: "#f0abfc",
          gold: "#fbbf24",
        },
      },
      fontFamily: {
        sans: ["var(--font-sans)", "system-ui", "sans-serif"],
        display: ["var(--font-display)", "system-ui", "sans-serif"],
      },
      boxShadow: {
        glow: "0 0 40px rgba(94, 234, 212, 0.12)",
        card: "0 20px 50px rgba(0, 0, 0, 0.35)",
      },
      backgroundImage: {
        aurora:
          "linear-gradient(120deg, #5eead4 0%, #818cf8 50%, #f0abfc 100%)",
      },
    },
  },
  plugins: [],
};

export default config;
