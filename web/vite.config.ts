/// <reference types="vitest/config" />
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// During development the panel runs on its own server (port 5173) and forwards /api calls to the ASP.NET API,
// so the browser sees a single origin and no CORS setup is needed.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      "/api": { target: "https://localhost:7089", changeOrigin: true, secure: false },
    },
  },
  test: {
    environment: "jsdom",
    setupFiles: "src/test/setup.ts",
    css: false,
  },
});
