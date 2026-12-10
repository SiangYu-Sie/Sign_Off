import { defineConfig } from "vite";

export default defineConfig({
  build: {
    outDir: "../wwwroot",
    emptyOutDir: true,
    target: "es2022",
    sourcemap: true
  },
  server: {
    proxy: {
      "/api": "http://localhost:5099",
      "/health": "http://localhost:5099"
    }
  }
});
