/**
 * Адресите на ВИТРИНАТА, видени от панела.
 *
 * Панелът и витрината са два различни произхода (5174 и 5173 в разработка),
 * затова връзката „Виж в магазина“ не може да е относителна. Основата идва
 * от променлива на средата, за да не се налага код да се пипа при качване:
 * `VITE_STOREFRONT_URL` в `.env` на панела.
 *
 * Пътищата се строят ТУК по същите правила като `PublicPaths` в домейна.
 * Това е преписано правило и то се знае — затова и двете страни имат по един
 * ред: промяна на адреса на продукта пипа и двете. Алтернативата, сървърът
 * да връща готов публичен адрес с всеки запис, би била по-чиста, но иска
 * ново поле във всяко DTO на панела.
 */
const OSNOVA = (import.meta.env['VITE_STOREFRONT_URL'] as string | undefined)
  ?? 'http://localhost:5173';

export function kamProdukt(slug: string): string {
  return `${OSNOVA}/produkt/${slug}`;
}

/**
 * Има ли продуктът страница в магазина. Черновата се отваря, с `noindex`, за да
 * се прегледа преди публикуване. Скритият, изчерпаният и този в кошчето дават
 * 410 или 404 (Р41, Р173, Р178) и връзката към тях води до „Продуктът не се
 * зареди“ (Д26).
 */
export function imaStranicaVMagazina(sastoyanie: string): boolean {
  return sastoyanie === 'Draft' || sastoyanie === 'Published';
}

export function kamKategoriya(slug: string): string {
  return `${OSNOVA}/kategoriya/${slug}`;
}
