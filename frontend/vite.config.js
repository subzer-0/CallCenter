import react from '@vitejs/plugin-react';
import { defineConfig, loadEnv } from 'vite';

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, '.', 'API_');
  return {
    plugins: [react()],
    server: {
      port: 5173,
      // The browser only talks to Vite, which forwards /api calls. No CORS setup is needed.
      proxy: { '/api': env.API_URL ?? 'http://localhost:5080' },
    },
  };
});
