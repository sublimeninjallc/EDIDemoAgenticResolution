import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/health': 'http://localhost:5000',
      '/operational': 'http://localhost:5000',
      '/events': 'http://localhost:5000',
      '/anomalies': 'http://localhost:5000',
      '/system': 'http://localhost:5000',
    },
  },
})
