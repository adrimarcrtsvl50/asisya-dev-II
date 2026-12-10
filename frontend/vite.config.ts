import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

// Dirección de la API en desarrollo. Se cambia con API_TARGET si no corre en el puerto 8080.
const apiTarget = process.env.API_TARGET ?? "http://localhost:8080";

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    // En desarrollo la SPA llama a /api y Vite lo reenvía a la API local, igual que nginx en Docker.
    proxy: {
      "/api": {
        target: apiTarget,
        changeOrigin: true,
        rewrite: (path) => path.replace(/^\/api/, "")
      }
    }
  },
  test: {
    environment: "jsdom",
    setupFiles: ["./src/test/setup.ts"],
    css: false,
    restoreMocks: true,
    coverage: {
      provider: "v8",
      reporter: ["text-summary", "lcov"],
      include: ["src/**/*.{ts,tsx}"],
      exclude: ["src/main.tsx", "src/test/**", "src/**/*.test.{ts,tsx}", "src/**/*.d.ts", "src/services/types.ts"],
      thresholds: { lines: 90, statements: 90, functions: 85, branches: 80 }
    }
  }
});
