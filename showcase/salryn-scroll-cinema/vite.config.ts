import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// This static showcase intentionally has NO backend/API proxy.
export default defineConfig({
  plugins: [react()],
  base: "./",
  build: { outDir: "dist", emptyOutDir: true },
  server: { host: "127.0.0.1", port: 5175 },
});
