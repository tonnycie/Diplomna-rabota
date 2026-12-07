import { fileURLToPath } from 'node:url';
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

export default defineConfig({
  plugins: [react()],

  resolve: {
    alias: {
      '@shared': fileURLToPath(new URL('../shared/src', import.meta.url)),
    },
  },

  server: {
    port: 5174,
    strictPort: true,
    proxy: {
      '/api': {
        target: 'https://localhost:7114',
        changeOrigin: true,
        secure: false,
      },

      // Снимките се отдават от /media, извън /api: отделен контролер, защото
      // отдаването е публично и не връща JSON. Без този ред плочките искат
      // снимките от Vite и получават 404.
      //
      // Ключът е регулярен израз (Vite го разпознава по началното ^), а не
      // просто '/media'. Простият префикс съвпада и с '/mediya' — адреса на
      // самата страница в панела — и тя щеше да се праща към API-то, където
      // такъв път няма. Наклонената черта в края прави разликата.
      '^/media/': {
        target: 'https://localhost:7114',
        changeOrigin: true,
        secure: false,
      },
    },
  },
});