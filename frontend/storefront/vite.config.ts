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
    port: 5173,
    strictPort: true,
    proxy: {
      // API-то слуша на 7114 с dev сертификат. Прокси в разработка значи, че
      // браузърът вижда един и същ origin — както ще е и в продукция, където
      // ASP.NET раздава и страницата, и бандъла (решение Р1). Така бисквитките
      // и CORS не се държат различно между двете среди.
      '/api': {
        target: 'https://localhost:7114',
        changeOrigin: true,
        secure: false,
      },

      // От Етап 7 витрината показва истински снимки: `/media/<ид>/<вариант>`
      // се отдава от същото API (Етап 2), не от Vite.
      '/media': {
        target: 'https://localhost:7114',
        changeOrigin: true,
        secure: false,
      },

      // Динамичните фидове (задача „Експорт/импорт“): адресът, който панелът
      // показва за копиране, е върху произхода на витрината — и в разработка
      // трябва да води до същото API, както ще е в продукция.
      '/feeds': {
        target: 'https://localhost:7114',
        changeOrigin: true,
        secure: false,
      },
    },
  },
});