import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { fileURLToPath } from "node:url";
import { defineConfig } from "vitest/config";
import { singleFile } from "./single-file.ts";

export default defineConfig({
  plugins: [react(), tailwindcss(), singleFile()],
  resolve: { alias: { "@": fileURLToPath(new URL("./src", import.meta.url)) } },
  build: { assetsInlineLimit: () => true, cssCodeSplit: false, modulePreload: false },
  test: { environment: "jsdom", include: ["src/**/*.test.{ts,tsx}"], globals: true, maxWorkers: 3 },
});
