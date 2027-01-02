import { useInfiniteQuery, useQuery } from '@tanstack/react-query';

import { apiGet, apiPost } from './client';

/**
 * Блогът в магазина (задача „Блог“, 5.1). Огледало на `BlogArticleDtos.cs`:
 * писано на ръка, както `produkt.ts`. Без ид и имейл на човек (решение 14).
 */

export interface BlogSnimka {
  id: string;
  alt: string | null;
}

export interface BlogTermin {
  name: string;
  slug: string;
}

export interface KartaNaStatiya {
  title: string;
  url: string;
  excerpt: string;
  readingMinutes: number;
  image: BlogSnimka | null;
  authorName: string;
  publishedAt: string;
  category: BlogTermin | null;
  commentsCount: number;
}

export interface StraniciNaStatii {
  items: KartaNaStatiya[];
  page: number;
  pageSize: number;
  total: number;
  pages: number;
}

export interface KategoriyaVLentata {
  name: string;
  slug: string;
  depth: number;
  postsCount: number;
}

export interface NayNova {
  title: string;
  url: string;
  publishedAt: string;
}

export interface LentaNaBloga {
  categories: KategoriyaVLentata[];
  latest: NayNova[];
}

export interface RedOtSadarzhanieto {
  id: string;
  text: string;
  level: number;
}

export interface Statiya {
  title: string;
  url: string;
  /** Готовият HTML (1.4): същият, който рисува и сървърът. */
  contentHtml: string;
  contents: RedOtSadarzhanieto[];
  readingMinutes: number;
  image: (BlogSnimka & { caption: string | null }) | null;
  authorName: string;
  publishedAt: string | null;
  /** `null` — не се пише: денят е същият като публикуването (сметнато на сървъра). */
  updatedAt: string | null;
  isPublished: boolean;
  categories: BlogTermin[];
  tags: BlogTermin[];
  commentsEnabled: boolean;
  commentsCount: number;
  related: KartaNaStatiya[];
  /** „Wide“ — без лентата на блога и без заявката за нея (довършване, Етап 3). */
  template: 'Standard' | 'Wide';
}

/** Броят на страница: 6, 12 или 24 (`BlogLimits.ListPageSizes`); по подразбиране 6. */
export const BROY_NA_STRANICA = [6, 12, 24] as const;

export const BROY_PO_PODRAZBIRANE = 6;

/** Филтрите от адреса — същите ключове, които чете и сървърът. */
export interface FiltriNaBloga {
  search: string;
  kategoriya: string;
  etiket: string;
  page: number;
  pageSize: number;
}

export function filtriOtAdresa(search: string): FiltriNaBloga {
  const parametri = new URLSearchParams(search);
  const stranica = Number(parametri.get('page'));
  const broy = Number(parametri.get('pageSize'));

  return {
    search: parametri.get('search')?.trim() ?? '',
    kategoriya: parametri.get('kategoriya')?.trim() ?? '',
    etiket: parametri.get('etiket')?.trim() ?? '',
    page: Number.isInteger(stranica) && stranica > 1 ? stranica : 1,
    pageSize: Number.isInteger(broy) && broy > 0 ? broy : BROY_PO_PODRAZBIRANE,
  };
}

/** Адресът на `/blog` с тези филтри: истински връзки, които работят заедно (5.3). */
export function adresNaBloga(filtri: FiltriNaBloga): string {
  const parametri = new URLSearchParams();

  if (filtri.search) parametri.set('search', filtri.search);
  if (filtri.kategoriya) parametri.set('kategoriya', filtri.kategoriya);
  if (filtri.etiket) parametri.set('etiket', filtri.etiket);
  if (filtri.pageSize !== BROY_PO_PODRAZBIRANE) parametri.set('pageSize', String(filtri.pageSize));
  if (filtri.page > 1) parametri.set('page', String(filtri.page));

  const zayavka = parametri.toString();

  return zayavka ? `/blog?${zayavka}` : '/blog';
}

export function useStatii(filtri: FiltriNaBloga) {
  const adres = `/api${adresNaBloga(filtri).replace('/blog', '/blog/articles')}`;

  return useQuery({
    queryKey: ['blog', 'statii', adres],
    queryFn: () => apiGet<StraniciNaStatii>(adres),
    placeholderData: (predishni) => predishni,
  });
}

export function useLentaNaBloga() {
  return useQuery({
    queryKey: ['blog', 'lenta'],
    queryFn: () => apiGet<LentaNaBloga>('/api/blog/sidebar'),
  });
}

export function useStatiya(slug: string) {
  return useQuery({
    queryKey: ['blog', 'statiya', slug],
    queryFn: () => apiGet<Statiya>(`/api/blog/articles/${encodeURIComponent(slug)}`),
    enabled: slug !== '',
    retry: false,
  });
}

export const kamKategoriya = (slug: string) => `/blog?kategoriya=${encodeURIComponent(slug)}`;

export const kamEtiket = (slug: string) => `/blog?etiket=${encodeURIComponent(slug)}`;

// --- Текстовете: същите като `BlogText` на сървъра -------------------------

const KRATKA = new Intl.DateTimeFormat('bg-BG', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  timeZone: 'Europe/Sofia',
});

const DALGA = new Intl.DateTimeFormat('bg-BG', {
  day: 'numeric',
  month: 'long',
  year: 'numeric',
  timeZone: 'Europe/Sofia',
});

/** „02.11.2026“ — денят по София, където и да е браузърът. */
export function kratkaData(moment: string): string {
  return KRATKA.format(new Date(moment)).replace(/\s*г\.$/, '');
}

/** „28 октомври 2026“, без „ г.“ накрая, както в макета. */
export function dalgaData(moment: string): string {
  return DALGA.format(new Date(moment)).replace(/\s*г\.$/, '');
}

export const minuti = (broy: number) => `${broy} мин. четене`;

export const komentari = (broy: number) => (broy === 1 ? '1 коментар' : `${broy} коментара`);

export const statii = (broy: number) => (broy === 1 ? 'статия' : 'статии');

/** Двете букви в кръгчето: „Мария Делчева“ → „МД“. */
export function initsiali(ime: string): string {
  return ime
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((duma) => duma.charAt(0).toLocaleUpperCase('bg-BG'))
    .join('');
}

// --- Коментарите (Етап 6) ------------------------------------------------------

export interface OtgovorNaKomentar {
  id: string;
  authorName: string;
  /** Знакът на магазина е по това поле, не по името (6.2). */
  isShop: boolean;
  body: string;
  createdAt: string;
}

export interface Komentar extends OtgovorNaKomentar {
  replies: OtgovorNaKomentar[];
}

export interface StraniciNaKomentari {
  items: Komentar[];
  page: number;
  pageSize: number;
  total: number;
  pages: number;
}

/** До 2000 знака (`BlogLimits.CommentMax`); под 2 сървърът отказва. */
export const NAY_MNOGO_ZNAKA = 2000;

export function useKomentari(slug: string) {
  return useInfiniteQuery({
    queryKey: ['blog', 'komentari', slug],
    queryFn: ({ pageParam }) =>
      apiGet<StraniciNaKomentari>(`/api/blog/articles/${encodeURIComponent(slug)}/comments?page=${pageParam}`),
    initialPageParam: 1,
    getNextPageParam: (posledna) => (posledna.page < posledna.pages ? posledna.page + 1 : undefined),
  });
}

export function napishiKomentar(slug: string, tyalo: { body: string; parentId: string | null; name: string | null }) {
  return apiPost<{ status: string }>(`/api/blog/articles/${encodeURIComponent(slug)}/comments`, tyalo);
}
