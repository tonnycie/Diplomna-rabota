/*
 * Видеото в статията е само връзка към YouTube или Vimeo (решение 8). В текста
 * стои сайтът и ид-то (`youtube:dQw4w9WgXcQ`), не адресът: плейърът се строи от
 * тях и не може да сочи другаде. Чисти функции — проверяват се със скрипт.
 */

import { IMENA_NA_SAYTOVE, razberiVideo, VIMEO_ID, YOUTUBE_ID } from '@shared/video';

export const LOSHO_VIDEO = 'Сложи връзка към видео в YouTube или Vimeo.';

/** Стойността за `data-video` от написания адрес, или null, когато не е видео. */
export function videoOtAdres(napisano: string): string | null {
  const tekst = napisano.trim();

  if (tekst === '' || /\s/.test(tekst)) {
    return null;
  }

  let adres: URL;

  try {
    adres = new URL(/^https?:\/\//i.test(tekst) ? tekst : `https://${tekst}`);
  } catch {
    return null;
  }

  if (adres.protocol !== 'https:' && adres.protocol !== 'http:') {
    return null;
  }

  const host = adres.hostname.toLowerCase().replace(/^www\./, '');
  const chasti = adres.pathname.split('/').filter(Boolean);
  const youtube = (id: string | null | undefined) => (id && YOUTUBE_ID.test(id) ? `youtube:${id}` : null);
  const vimeo = (id: string | undefined) => (id && VIMEO_ID.test(id) ? `vimeo:${id}` : null);

  if (host === 'youtube.com' || host === 'm.youtube.com') {
    if (chasti[0] === 'watch' && chasti.length === 1) {
      return youtube(adres.searchParams.get('v'));
    }

    if ((chasti[0] === 'shorts' || chasti[0] === 'embed' || chasti[0] === 'live') && chasti.length === 2) {
      return youtube(chasti[1]);
    }

    return null;
  }

  if (host === 'youtu.be') {
    return chasti.length === 1 ? youtube(chasti[0]) : null;
  }

  if (host === 'vimeo.com') {
    return chasti.length === 1 ? vimeo(chasti[0]) : null;
  }

  if (host === 'player.vimeo.com') {
    return chasti[0] === 'video' && chasti.length === 2 ? vimeo(chasti[1]) : null;
  }

  return null;
}

/** Точно формата, която сървърът пази (`BlogVideo`). */
export function dobroVideo(stoynost: string | null | undefined): boolean {
  return razberiVideo(stoynost) !== null;
}

/** „YouTube“ или „Vimeo“ — за тъмната плочка в редактора. */
export function imeNaSayta(stoynost: string): string {
  return IMENA_NA_SAYTOVE[razberiVideo(stoynost)?.sayt ?? 'youtube'];
}
