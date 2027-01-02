/**
 * Логата на куриерите (задача „Доставка с карта …“, 5.4).
 *
 * Само официалните файлове, без промяна на цвят и пропорции, в
 * `assets/kurieri/` — `ekont.svg` / `ekont.png` и `spidi.svg` / `spidi.png`:
 *
 * - `ekont.png` — „Econt_Palen_Logotip_bg_RGB_blue.png“ (пълно лого, кирилица,
 *   RGB, синьо, 2000×539) от папката с логата, към която води „Лого с наръчник
 *   за употреба“ на Еконт (`static-content.econt.com/.../Econt_logo_guide.pdf`,
 *   стр. 2 „Тук ›“), свален на 02.01.2027. Наръчникът иска на екран височина
 *   над 15 px и празно поле около логото — файлът го носи.
 * - `spidi.*` — липсва: сайтът на Спиди пуска проверка за роботи, а тя не се
 *   заобикаля. Докато собственикът не даде файла, стои името „Спиди“.
 *
 * Файловете се намират с `import.meta.glob`, не с `import`: липсващ файл не
 * бива да чупи билда или екрана — тогава стои името на куриера.
 */
const FAYLOVE = import.meta.glob('./assets/kurieri/*.{svg,png}', {
  eager: true,
  query: '?url',
  import: 'default',
}) as Record<string, string>;

/** Името на файла по името на куриера, както се пази в поръчката. */
const IMENA_NA_FAYLA: Record<string, string> = {
  Еконт: 'ekont',
  Спиди: 'spidi',
};

/**
 * Адресът на логото или `null`, когато файлът липсва или куриерът е друг.
 * SVG бие PNG, ако има и двата.
 */
export function logoNaKurier(kurier: string | null | undefined): string | null {
  const fayl = kurier ? IMENA_NA_FAYLA[kurier] : undefined;

  if (fayl === undefined) {
    return null;
  }

  return FAYLOVE[`./assets/kurieri/${fayl}.svg`] ?? FAYLOVE[`./assets/kurieri/${fayl}.png`] ?? null;
}
