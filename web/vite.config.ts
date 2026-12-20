import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// In development, the browser talks to Vite and Vite sends /api to the .NET server.
export default defineConfig({
  plugins: [react()],
  build: { outDir: '../src/TributaFlow.Api/wwwroot', emptyOutDir: true },
  server: { port: 5173, proxy: { '/api': 'http://localhost:5080' } },
})
