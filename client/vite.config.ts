import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  devtools: {
    // Remove this `apply` property to enable devtools for build as well
    apply: 'serve',
  },
  plugins: [react()],
  server: {
    port: 5271,
    proxy: {
      '/api': {
        target: 'https://localhost:7097',
        changeOrigin: true,
        secure:false,
      },
    },
  },
})
