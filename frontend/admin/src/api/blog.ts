import { useQuery } from '@tanstack/react-query';

import { api } from './client';
import type { PagedResult } from './client';

/* Блогът в панела (задача „Блог“, Етап 2). Имената на полетата са тези на сървъра. */

export type StatusNaPublikaciya = 'Draft' | 'Published' | 'Trashed' | 'PendingReview' | 'Scheduled' | 'Private';

/** Целите на менюто „Статус“ (без кошчето: то има свой път). */
export type StatusOtLentata = 'Draft' | 'PendingReview' | 'Published' | 'Scheduled' | 'Private';

export const IME_NA_STATUSA: Record<StatusNaPublikaciya, string> = {
  Draft: 'Чернова',
  PendingReview: 'Очакваща преглед',
  Published: 'Публична',
  Scheduled: 'Насрочена',
  Private: 'Лична',
  Trashed: 'В кошчето',
};

/** Защо „Преглед“ е неактивен: личната не е в магазина по решение, не защото не е готова. */
export function zashtoBezPregled(status: StatusNaPublikaciya): string {
  return status === 'Private'
    ? 'Личната публикация се вижда само в панела.'
    : 'Няма страница в блога: публикацията не е публикувана.';
}

/** Шаблонът на статията в магазина (довършване, Етап 3). */
export type ShablonNaStatiya = 'Standard' | 'Wide';

export const IME_NA_SHABLONA: Record<ShablonNaStatiya, string> = {
  Standard: 'Стандартен',
  Wide: 'Широк, без странична лента',
};

export interface BlogPostRow {
  id: string;
  title: string;
  slug: string;
  status: StatusNaPublikaciya;
  authorName: string;
  categories: string[];
  tags: string[];
  approvedComments: number;
  pendingComments: number;
  /** Всички, и в спама и кошчето — толкова падат при „Изтриване завинаги“. */
  totalComments: number;
  publishedAt: string | null;
  scheduledFor: string | null;
  updatedAt: string;
}

export interface BlogPostCounts {
  all: number;
  published: number;
  drafts: number;
  pendingReview: number;
  scheduled: number;
  trashed: number;
  /** „Лични“ (довършване, 2.2): влизат и във „Всички“. */
  private: number;
}

export interface BlogPostDetail {
  id: string;
  title: string;
  slug: string;
  contentHtml: string;
  status: StatusNaPublikaciya;
  authorId: string;
  authorName: string;
  featuredImage: { id: string; alt: string | null } | null;
  categoryIds: string[];
  tagIds: string[];
  commentsEnabled: boolean;
  publishedAt: string | null;
  scheduledFor: string | null;
  createdAt: string;
  updatedAt: string | null;
  serverNow: string;
  template: ShablonNaStatiya;
}

export interface BlogPostWrite {
  title: string;
  slug: string | null;
  contentHtml: string;
  categoryIds: string[];
  tagIds: string[];
  featuredImageMediaAssetId: string | null;
  authorId: string | null;
  commentsEnabled: boolean;
  template: ShablonNaStatiya;
}

export interface BulkResult {
  succeeded: number;
  skipped: { id: string; name: string; reason: string }[];
}

export interface BlogAuthor {
  id: string;
  name: string;
}

export interface BlogProductCard {
  id: string;
  name: string;
  imageMediaAssetId: string | null;
  price: number | null;
  visible: boolean;
}

export interface BlogCategoryRow {
  id: string;
  parentId: string | null;
  name: string;
  slug: string;
  description: string | null;
  depth: number;
  postsCount: number;
}

export interface BlogTagRow {
  id: string;
  name: string;
  slug: string;
  description: string | null;
  postsCount: number;
}

export interface BlogTermWrite {
  name: string;
  slug: string | null;
  description: string | null;
  parentId?: string | null;
}

export interface BlogPostFilters {
  status: string;
  search: string;
  page: number;
  pageSize: number;
}

export function tarsiPublikacii(filtri: BlogPostFilters): Promise<PagedResult<BlogPostRow>> {
  const zayavka = new URLSearchParams({ page: String(filtri.page), pageSize: String(filtri.pageSize) });

  if (filtri.status) {
    zayavka.set('status', filtri.status);
  }

  if (filtri.search.trim()) {
    zayavka.set('search', filtri.search.trim());
  }

  return api.get(`/api/blog/posts?${zayavka}`);
}

export const vzemiBroyachite = () => api.get<BlogPostCounts>('/api/blog/posts/counts');

export const vzemiPublikaciya = (id: string) => api.get<BlogPostDetail>(`/api/blog/posts/${id}`);

export const sazdayPublikaciya = (telo: BlogPostWrite & { publish: boolean }) =>
  api.post<BlogPostDetail>('/api/blog/posts', telo);

export const redaktirayPublikaciya = (id: string, telo: BlogPostWrite) =>
  api.put<BlogPostDetail>(`/api/blog/posts/${id}`, telo);

export const zadaiStatus = (id: string, status: StatusOtLentata, scheduledFor?: string) =>
  api.post<BlogPostDetail>(`/api/blog/posts/${id}/status`, { status, scheduledFor: scheduledFor ?? null });

export const vKoshcheto = (ids: string[]) => api.post<BulkResult>('/api/blog/posts/trash', { ids });

export const otKoshcheto = (ids: string[]) => api.post<BulkResult>('/api/blog/posts/restore', { ids });

export const iztriyZavinagi = (ids: string[]) => api.post<BulkResult>('/api/blog/posts/delete', { ids });

export const vzemiAvtorite = () => api.get<BlogAuthor[]>('/api/blog/authors');

export function vzemiKartichki(ids: string[]): Promise<BlogProductCard[]> {
  const zayavka = new URLSearchParams();

  for (const id of ids) {
    zayavka.append('ids', id);
  }

  return api.get(`/api/blog/product-cards?${zayavka}`);
}

export function vzemiKategoriite(search = ''): Promise<BlogCategoryRow[]> {
  return api.get(`/api/blog/categories${search.trim() ? `?search=${encodeURIComponent(search.trim())}` : ''}`);
}

export const sazdayKategoriya = (telo: BlogTermWrite) => api.post<BlogCategoryRow>('/api/blog/categories', telo);

export const redaktirayKategoriya = (id: string, telo: BlogTermWrite) =>
  api.put<BlogCategoryRow>(`/api/blog/categories/${id}`, telo);

export const iztriyKategorii = (ids: string[]) => api.post<BulkResult>('/api/blog/categories/delete', { ids });

export function tarsiEtiketi(search: string, page: number, pageSize: number): Promise<PagedResult<BlogTagRow>> {
  const zayavka = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });

  if (search.trim()) {
    zayavka.set('search', search.trim());
  }

  return api.get(`/api/blog/tags?${zayavka}`);
}

export const vzemiVsichkiEtiketi = () => api.get<{ id: string; name: string }[]>('/api/blog/tags/options');

export const sazdayEtiket = (telo: BlogTermWrite) => api.post<BlogTagRow>('/api/blog/tags', telo);

export const redaktirayEtiket = (id: string, telo: BlogTermWrite) =>
  api.put<BlogTagRow>(`/api/blog/tags/${id}`, telo);

export const iztriyEtiketi = (ids: string[]) => api.post<BulkResult>('/api/blog/tags/delete', { ids });

/** „Успели: N. Пропуснати: …“, както в „Категории“. */
export function opishiOtcheta({ succeeded, skipped }: BulkResult): string {
  const propusnati = skipped.map((red) => (red.name ? `„${red.name}“ — ${red.reason}` : red.reason));

  return propusnati.length === 0
    ? `Успели: ${succeeded}.`
    : `Успели: ${succeeded}. Пропуснати: ${propusnati.join('; ')}`;
}

// --- Коментарите (Етап 6) ------------------------------------------------------

export type StatusNaKomentar = 'Pending' | 'Approved' | 'Spam' | 'Trashed';

export interface KomentarRed {
  id: string;
  authorName: string;
  /** Знакът на магазина — по това поле, не по името (6.2). */
  isShop: boolean;
  body: string;
  status: StatusNaKomentar;
  createdAt: string;
  postId: string;
  postTitle: string;
  parentId: string | null;
  replyTo: string | null;
  repliesCount: number;
}

export interface BroyachiNaKomentarite {
  all: number;
  pending: number;
  approved: number;
  spam: number;
  trashed: number;
}

export interface FiltriNaKomentarite {
  status: string;
  postId: string;
  search: string;
  page: number;
  pageSize: number;
}

export function tarsiKomentari(filtri: FiltriNaKomentarite): Promise<PagedResult<KomentarRed>> {
  const zayavka = new URLSearchParams({ page: String(filtri.page), pageSize: String(filtri.pageSize) });

  if (filtri.status) zayavka.set('status', filtri.status);
  if (filtri.postId) zayavka.set('postId', filtri.postId);
  if (filtri.search.trim()) zayavka.set('search', filtri.search.trim());

  return api.get(`/api/blog/comments?${zayavka}`);
}

export const vzemiBroyachiteNaKomentarite = (postId = '') =>
  api.get<BroyachiNaKomentarite>(`/api/blog/comments/counts${postId ? `?postId=${postId}` : ''}`);

export const smeniKomentari = (ids: string[], status: StatusNaKomentar) =>
  api.post<BulkResult>('/api/blog/comments/status', { ids, status });

export const otgovoriNaKomentar = (id: string, body: string) =>
  api.post<KomentarRed>(`/api/blog/comments/${id}/reply`, { body });

export const iztriyKomentari = (ids: string[]) => api.post<BulkResult>('/api/blog/comments/delete', { ids });

/**
 * Чакащите коментари за менюто (6.3): само за човек с право „съдържание“, при
 * отваряне, при връщане в раздела (фокусът на прозореца) и след всяко действие
 * (всяко действие опреснява ключовете `['blog', 'komentari', …]`).
 */
export function useChakashtiKomentari(razreshen: boolean) {
  return useQuery({
    queryKey: ['blog', 'komentari', 'menyu'],
    queryFn: () => vzemiBroyachiteNaKomentarite(),
    enabled: razreshen,
    refetchOnWindowFocus: true,
    staleTime: 0,
    select: (broyachi) => broyachi.pending,
  });
}
