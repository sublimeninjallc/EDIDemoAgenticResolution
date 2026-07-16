import { copyFileSync, existsSync, mkdirSync, readFileSync, readdirSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { defineConfig, type Plugin } from 'vite'
import react from '@vitejs/plugin-react'

// The assignment documents live ONLY in <repo root>/assignment — they are the
// canonical deliverables (including the ADR) and are intentionally not
// duplicated into public/. This plugin serves them at /assignment/*.md during
// development and copies them into dist/assignment at build time so the
// in-app Deliverables viewer works in every environment (dev, static build,
// Docker).
const assignmentDir = fileURLToPath(new URL('../../assignment', import.meta.url))

function assignmentDocsPlugin(): Plugin {
  return {
    name: 'serve-assignment-docs',
    configureServer(server) {
      server.middlewares.use((req, res, next) => {
        const url = req.url?.split('?')[0] ?? ''
        if (url.startsWith('/assignment/') && url.endsWith('.md') && !url.includes('..')) {
          const file = path.join(assignmentDir, decodeURIComponent(url.slice('/assignment/'.length)))
          if (existsSync(file)) {
            res.setHeader('Content-Type', 'text/markdown; charset=utf-8')
            res.end(readFileSync(file))
            return
          }
        }
        next()
      })
    },
    closeBundle() {
      if (!existsSync(assignmentDir)) {
        console.warn(`[serve-assignment-docs] ${assignmentDir} not found; Deliverables viewer will have no documents`)
        return
      }
      const outDir = fileURLToPath(new URL('./dist/assignment', import.meta.url))
      mkdirSync(outDir, { recursive: true })
      for (const file of readdirSync(assignmentDir)) {
        if (file.endsWith('.md')) {
          copyFileSync(path.join(assignmentDir, file), path.join(outDir, file))
        }
      }
    },
  }
}

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), assignmentDocsPlugin()],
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
