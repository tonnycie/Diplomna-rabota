import { api, uploadFile } from './client';
import type { PagedResult } from './client';

/** Имената на вариантите. Трябва да съвпадат с `MediaVariants` на сървъра. */
export const VARIANTI = ['thumb', 'card', 'gallery', 'zoom'] as const;

export type Variant = (typeof VARIANTI)[number];

/**
 * Видовете записи в библиотеката. Съвпадат с `MediaKind` на сървъра.
 *
 * Какво е записът се решава само по `kind`. Типът на файла е подробност на
 * формата, а нулевата ширина е следствие, не признак.
 */
export const VID_SNIMKA = 'Image';
export const VID_DOKUMENT = 'Document';

export function eDokument(zapis: { kind: string }): boolean {
  return zapis.kind === VID_DOKUMENT;
}

export interface MediaRendition {
  variant: string;
  width: number;
  height: number;
  format: string;
  sizeBytes: number;
  url: string;
}

export interface MediaListItem {
  id: string;
  kind: string;
  originalFileName: string;
  contentType: string;
  sizeBytes: number;
  width: number;
  height: number;
  altText: string | null;
  title: string | null;
  createdAt: string;

  /** Оригиналът. */
  url: string;

  /**
   * Миниатюрата, или null, ако няма: документът не е снимка и версии от него
   * не се правят (Р183).
   */
  thumbUrl: string | null;
}

export interface MediaDetail extends Omit<MediaListItem, 'thumbUrl'> {
  sha256: string;
  shortDescription: string | null;
  longDescription: string | null;
  uploadedByUserId: string | null;

  /**
   * Името на първия качил, а без име имейлът му. Null значи, че профилът вече
   * го няма.
   */
  uploadedByName: string | null;

  /** Оригиналът като прикачен файл, с истинското си разширение. */
  downloadUrl: string;
  updatedAt: string | null;
  renditions: MediaRendition[];
}

/**
 * `alreadyExisted` казва, че файлът вече е бил в библиотеката и е върнат
 * същият запис. Без него панелът показва „качено“, а в решетката не се
 * появява нова плочка и човекът не разбира защо.
 */
export interface MediaUploadResult {
  media: MediaDetail;
  alreadyExisted: boolean;
}

export interface MediaFilters {
  search: string;
  page: number;
  pageSize: number;

  /** Само този вид. Без него идват и снимките, и документите. */
  kind?: string;

  /** Филтърът по дата (Р226): двете вървят само заедно, иначе сървърът отказва. */
  year?: number;
  month?: number;
}

export function tarsiMediya(filtri: MediaFilters): Promise<PagedResult<MediaListItem>> {
  const zapitvane = new URLSearchParams({
    page: String(filtri.page),
    pageSize: String(filtri.pageSize),
  });

  const tarsene = filtri.search.trim();

  if (tarsene) {
    zapitvane.set('search', tarsene);
  }

  if (filtri.kind) {
    zapitvane.set('kind', filtri.kind);
  }

  if (filtri.year !== undefined && filtri.month !== undefined) {
    zapitvane.set('year', String(filtri.year));
    zapitvane.set('month', String(filtri.month));
  }

  return api.get<PagedResult<MediaListItem>>(`/api/media?${zapitvane}`);
}

/** Месец, в който има качени файлове (Р226): за филтъра по дата в прозореца. */
export interface MediaMonth {
  year: number;
  month: number;
}

/** Месеците с файлове, най-новият пръв, по `CreatedAt` в UTC (Д40). */
export function vzemiMesecite(): Promise<MediaMonth[]> {
  return api.get<MediaMonth[]>('/api/media/months');
}

export function vzemiFayl(id: string): Promise<MediaDetail> {
  return api.get<MediaDetail>(`/api/media/${id}`);
}

/**
 * `spin` значи кадър за 360° изглед: същият запис в библиотеката, но файлът
 * отива във физическата под-папка `360` на хранилището.
 */
export function kachiFayl(
  file: File,
  onProgress?: (procent: number) => void,
  signal?: AbortSignal,
  spin = false,
): Promise<MediaUploadResult> {
  return uploadFile<MediaUploadResult>(
    spin ? '/api/media?spin=true' : '/api/media',
    file,
    { onProgress, signal },
  );
}

export interface MediaChange {
  altText: string | null;
  title: string | null;
  shortDescription: string | null;
  longDescription: string | null;
}

export function redaktirayFayl(id: string, promyana: MediaChange): Promise<MediaDetail> {
  return api.put<MediaDetail>(`/api/media/${id}`, promyana);
}

export function iztriyFayl(id: string): Promise<void> {
  return api.delete<void>(`/api/media/${id}`);
}

/**
 * Приетите формати, за атрибута `accept` на полето за файл. Това е само
 * удобство в диалога за избор — истинската проверка е на сървъра, по
 * подписа на самото съдържание.
 *
 * HEIC е и с разширенията си: на Windows браузърът често не знае типа му и
 * само по тип диалогът скрива файла.
 */
export const PRIETI_TIPOVE =
  'image/jpeg,image/png,image/gif,image/webp,image/avif,image/heic,image/heif,'
  + 'application/pdf,'
  + 'application/vnd.openxmlformats-officedocument.wordprocessingml.document,'
  + '.heic,.heif,.docx';

/** Същите формати за човек. Редът е като в отказа на сървъра. */
export const PRIETI_FORMATI = 'JPEG, PNG, WebP, AVIF, GIF, HEIC, PDF и DOCX';

/** Таванът на файла. Същото число като `MediaLimits.MaxFileBytes`. */
export const TAVAN_BAYTOVE = 15 * 1024 * 1024;

const FORMAT_RAZMER = new Intl.NumberFormat('bg-BG', { maximumFractionDigits: 1 });

/** Размер за човек: „2,4 MB“, „184 KB“. */
export function razmerPaleno(baytove: number): string {
  if (baytove < 1024) {
    return `${baytove} B`;
  }

  if (baytove < 1024 * 1024) {
    return `${FORMAT_RAZMER.format(baytove / 1024)} KB`;
  }

  return `${FORMAT_RAZMER.format(baytove / (1024 * 1024))} MB`;
}

const FORMAT_KB = new Intl.NumberFormat('bg-BG', {
  maximumFractionDigits: 0,
  useGrouping: false,
});

const FORMAT_MALKO_KB = new Intl.NumberFormat('bg-BG', {
  minimumFractionDigits: 1,
  maximumFractionDigits: 1,
});

/**
 * Винаги в килобайти: „0,3 KB“, „34 KB“, „2458 KB“. За страницата на файла,
 * където размерът се сравнява с друг; навсякъде другаде е `razmerPaleno`.
 */
export function razmerVKb(baytove: number): string {
  const kb = baytove / 1024;

  // Границата е след закръглянето: 9,96 иначе излиза „10,0 KB“.
  return `${(kb < 9.95 ? FORMAT_MALKO_KB : FORMAT_KB).format(kb)} KB`;
}

/** Типът с думата, която човек вижда в края на името на файла. */
const TIPOVE: Record<string, string> = {
  'image/png': 'PNG',
  'image/jpeg': 'JPG',
  'image/webp': 'WEBP',
  'image/avif': 'AVIF',
  'image/gif': 'GIF',
  'application/pdf': 'PDF',
  'application/vnd.openxmlformats-officedocument.wordprocessingml.document': 'DOCX',
};

export function tipNaFayla(contentType: string): string {
  return TIPOVE[contentType] ?? contentType;
}

/**
 * Името без разширението. Маха се само познато: в „26.12.2026_12.21.40_REC“
 * след последната точка няма разширение. Списъкът е и в `MediaDownloadName` на
 * сървъра.
 */
export function bezRazshirenie(ime: string): string {
  return ime.replace(/(?<=.)\.(jpe?g|png|webp|avif|gif|hei[cf]|pdf|docx)$/i, '');
}

/**
 * Адресът за показване в решетката. Миниатюрата, ако има такава; иначе
 * оригиналът.
 */
export function adresZaPlochka(red: MediaListItem): string {
  return red.thumbUrl ?? red.url;
}

/**
 * Проверка преди изпращане. Връща текста на грешката или null. Дублира
 * част от проверките на сървъра нарочно: по-добре да се откаже тук,
 * отколкото човекът да чака петнайсет мегабайта да минат по мрежата, за
 * да му се каже същото.
 */
export function kakvoNeENaredSFayla(file: File): string | null {
  if (file.size === 0) {
    return `„${file.name}“ е празен файл.`;
  }

  if (file.size > TAVAN_BAYTOVE) {
    return `„${file.name}“ е ${razmerPaleno(file.size)}, а таванът е ${razmerPaleno(TAVAN_BAYTOVE)}.`;
  }

  // Типът от браузъра не е доказателство — затова и сървърът не му вярва.
  // Тук служи само да отбие очевидното: видео или Word, пуснати в зоната.
  // Файл с ПРАЗЕН тип минава: така пристига HEIC на Windows и решава сървърът.
  if (file.type && !PRIETI_TIPOVE.split(',').includes(file.type)) {
    return `„${file.name}“ не е в приет формат. Приемат се ${PRIETI_FORMATI}.`;
  }

  return null;
}
