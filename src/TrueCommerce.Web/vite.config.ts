import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/health': 'http://localhost:5097',
      '/operational': 'http://localhost:5097',
      '/events': 'http://localhost:5097',
      '/anomalies': 'http://localhost:5097',
      '/system': 'http://localhost:5097',
    },
  },
})
