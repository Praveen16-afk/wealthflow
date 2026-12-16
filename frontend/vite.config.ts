import { defineConfig, loadEnv } from 'vite'

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, '.', '')
  const proxy = { '/api': env.WEALTHFLOW_API_ORIGIN || 'http://127.0.0.1:5250' }
  return {
    server: { proxy },
    preview: { proxy },
  }
})
