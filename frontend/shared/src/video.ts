/*
 * Видеото в статията (задача „Блог“, решение 8): в текста стои сайтът и ид-то
 * (`youtube:dQw4w9WgXcQ`), не адресът. Едно правило за панела (редакторът) и за
 * витрината (плейърът) — същото като `BlogVideo` на сървъра.
 */

export type SaytNaVideo = 'youtube' | 'vimeo';

export const YOUTUBE_ID = /^[A-Za-z0-9_-]{11}$/;

export const VIMEO_ID = /^[0-9]{6,12}$/;

export const IMENA_NA_SAYTOVE: Record<SaytNaVideo, string> = { youtube: 'YouTube', vimeo: 'Vimeo' };

/** Сайтът и ид-то от `data-video`, или null, когато стойността не е точно във формата. */
export function razberiVideo(stoynost: string | null | undefined): { sayt: SaytNaVideo; id: string } | null {
  const [sayt, id, ...oshte] = (stoynost ?? '').split(':');

  if (oshte.length > 0 || !id) {
    return null;
  }

  if (sayt === 'youtube' && YOUTUBE_ID.test(id)) {
    return { sayt, id };
  }

  return sayt === 'vimeo' && VIMEO_ID.test(id) ? { sayt, id } : null;
}
