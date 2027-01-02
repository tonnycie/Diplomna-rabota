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
const OSNOVA = ((import.meta.env['VITE_STOREFRONT_URL'] as string | undefined)
  ?? 'http://localhost:5173')
  // Пътищата започват с черта: още една в края на основата би ги удвоила.
  .replace(/\/+$/, '');

export function kamProdukt(slug: string): string {
  return `${OSNOVA}/produkt/${slug}`;
}

/**
 * Има ли продуктът страница в магазина. Черновата се отваря, с `noindex`, за да
 * се прегледа преди публикуване. Скритият, изчерпаният, този в кошчето,
 * очакващият преглед и насроченият дават 410 или 404 (Р41, Р173, Р178, Р224) и
 * връзката към тях води до „Продуктът не се зареди“ (Д26): от новите две
 * страница има само публикуваният.
 */
export function imaStranicaVMagazina(sastoyanie: string): boolean {
  return sastoyanie === 'Draft' || sastoyanie === 'Published';
}

/**
 * Статията в блога (задача „Блог“). Като при продукта, страница има само
 * публикуваната и черновата (с `noindex`): `imaStranicaVMagazina` важи и тук.
 */
export function kamStatiya(slug: string): string {
  return `${OSNOVA}/blog/${slug}`;
}

export function kamKategoriya(slug: string): string {
  return `${OSNOVA}/kategoriya/${slug}`;
}

export function kamMarka(slug: string): string {
  return `${OSNOVA}/marka/${slug}`;
}

/**
 * Пълният адрес на файл от библиотеката, за пращане на човек без вход в панела
 * (Р187). Пътят идва готов от сървъра (`media.url`) и не се сглобява тук.
 */
export function kamFayl(url: string): string {
  return `${OSNOVA}${url}`;
}

/** Адрес от описание, отворен от панела: „/marka/pero“ е страница от магазина, не оттук. */
export function adresZaOtvaryane(adres: string): string {
  return /^\/(?![/\\])/.test(adres) ? `${OSNOVA}${adres}` : adres;
}

/**
 * Пълен адрес на нашия магазин като път: „/marka/pero“. Записан цял, той би сочил
 * към разработката и след качването, а и сървърът би го броил за чужд сайт (Р196).
 * Чуждият адрес се връща какъвто е.
 */
export function patVMagazina(adres: string): string {
  if (new URL(adres).host !== new URL(OSNOVA).host) {
    return adres;
  }

  // Една черта отпред, колкото и да са: с две браузърът чете чужд сайт.
  return adres.replace(/^https?:\/\/[^/?#]*\/*/i, '/');
}
