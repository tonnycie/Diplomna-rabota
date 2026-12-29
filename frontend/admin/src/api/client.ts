/**
 * Клиент на панела. Access токенът живее само в паметта — не в localStorage,
 * откъдето всеки скрипт в страницата може да го прочете и където преживява
 * затварянето на таба. При презареждане новият токен се взема от refresh
 * бисквитката, която JavaScript не вижда.
 */

let accessToken: string | null = null;
let refreshing: Promise<boolean> | null = null;

export function setAccessToken(token: string | null) {
  accessToken = token;
}

export class ApiError extends Error {
  readonly status: number;
  readonly code: string | undefined;
  readonly errors: Record<string, string[]> | undefined;

  constructor(message: string, status: number, code?: string, errors?: Record<string, string[]>) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.errors = errors;
  }
}

interface ProblemDetails {
  title?: string;
  code?: string;
  errors?: Record<string, string[]>;
}

/**
 * Единична ротация наведнъж. Ако две заявки се върнат с 401 едновременно и
 * всяка пусне свой refresh, вторият ще подаде вече отменен токен — а сървърът
 * (вж. Етап 0.3) смята това за откраднат токен и отменя ЦЯЛАТА верига.
 * Потребителят би бил изхвърлен точно защото панелът е бил бърз.
 */
export function refreshAccessToken(): Promise<boolean> {
  refreshing ??= (async () => {
    try {
      const response = await edinPoEdin(() =>
        fetch('/api/auth/refresh', {
          method: 'POST',
          credentials: 'include',
          headers: { Accept: 'application/json' },
        }));

      if (!response.ok) {
        accessToken = null;
        return false;
      }

      const data = (await response.json()) as { accessToken: string };
      accessToken = data.accessToken;
      return true;
    } catch {
      accessToken = null;
      return false;
    } finally {
      refreshing = null;
    }
  })();

  return refreshing;
}

/**
 * Разделите подновяват един след друг (Р200). `refreshing` важи само в своя
 * раздел, а бисквитката е обща: два раздела, отворени заедно, биха подали един и
 * същ токен и сървърът би отменил веригата и на двата (Р12). Вторият изчаква и
 * тръгва с вече новата бисквитка.
 *
 * Без `navigator.locks` (стар браузър или `http`) се работи както преди.
 */
function edinPoEdin<T>(zayavka: () => Promise<T>): Promise<T> {
  const klyuchalki = navigator.locks as LockManager | undefined;

  return klyuchalki ? klyuchalki.request('pero-podnovyavane', zayavka) : zayavka();
}

/**
 * Формата, с която сървърът връща всяка страница от таблица. Стои тук, а не
 * при потребителите: дневникът я ползва също, а ако всеки модул си я напише,
 * двете копия ще се разминат в деня, когато се добави поле.
 */
export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
  pages: number;
}

const NYAMA_VRAZKA = 'Няма връзка със сървъра. Провери дали API-то работи.';

interface RequestOptions {
  method?: string;
  body?: unknown;
  allowRetry?: boolean;
}

async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { method = 'GET', body, allowRetry = true } = options;

  const headers: Record<string, string> = { Accept: 'application/json' };

  if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }

  if (accessToken) {
    headers.Authorization = `Bearer ${accessToken}`;
  }

  const response = await fetch(path, {
    method,
    headers,
    credentials: 'include',
    body: body === undefined ? undefined : JSON.stringify(body),
  });

  // Access токенът живее 15 минути. Изтече ли, се подновява веднъж и
  // заявката се повтаря — потребителят не вижда нищо.
  if (response.status === 401 && allowRetry) {
    const renewed = await refreshAccessToken();

    if (renewed) {
      return request<T>(path, { ...options, allowRetry: false });
    }
  }

  if (!response.ok) {
        // 502/503/504 идват от проксито, не от API-то: сървърът не отговаря.
    let title =
      response.status >= 502 && response.status <= 504
        ? NYAMA_VRAZKA
        : `Грешка ${response.status}`;
    let code: string | undefined;
    let errors: Record<string, string[]> | undefined;

    try {
      const problem = (await response.json()) as ProblemDetails;
      title = problem.title ?? title;
      code = problem.code;
      errors = problem.errors;
    } catch {
      // тялото не е ProblemDetails
    }

    throw new ApiError(title, response.status, code, errors);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export const api = {
  get: <T>(path: string) => request<T>(path),
  post: <T>(path: string, body?: unknown) => request<T>(path, { method: 'POST', body }),
  put: <T>(path: string, body?: unknown) => request<T>(path, { method: 'PUT', body }),
  delete: <T>(path: string) => request<T>(path, { method: 'DELETE' }),
};

/** Свален файл: съдържанието, името от сървъра и броячите от заглавките. */
export interface SvalenFayl {
  blob: Blob;
  imeNaFayla: string;
  redove: number | null;
  produkti: number | null;
}

/**
 * Заявка, чийто отговор е ФАЙЛ, не JSON — експортът (задача „Експорт/импорт“).
 * Не минава през `request`, защото там отговорът се чете като JSON; токенът и
 * подновяването му обаче са същите.
 */
export async function svaliFayl(
  path: string,
  body?: unknown,
  allowRetry = true,
): Promise<SvalenFayl> {
  const headers: Record<string, string> = {};

  if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }

  if (accessToken) {
    headers.Authorization = `Bearer ${accessToken}`;
  }

  const response = await fetch(path, {
    method: body === undefined ? 'GET' : 'POST',
    headers,
    credentials: 'include',
    body: body === undefined ? undefined : JSON.stringify(body),
  });

  if (response.status === 401 && allowRetry) {
    const renewed = await refreshAccessToken();

    if (renewed) {
      return svaliFayl(path, body, false);
    }
  }

  if (!response.ok) {
    let title = `Грешка ${response.status}`;
    let code: string | undefined;
    let errors: Record<string, string[]> | undefined;

    try {
      const problem = (await response.json()) as ProblemDetails;
      title = problem.title ?? title;
      code = problem.code;
      errors = problem.errors;
    } catch {
      // тялото не е ProblemDetails
    }

    throw new ApiError(title, response.status, code, errors);
  }

  return {
    blob: await response.blob(),
    imeNaFayla: imeOtZaglavkite(response.headers.get('Content-Disposition')),
    redove: chisloOtZaglavka(response.headers.get('X-Export-Rows')),
    produkti: chisloOtZaglavka(response.headers.get('X-Export-Products')),
  };
}

/** Пуска сваленото към браузъра — както би го направила обикновена връзка. */
export function predayNaBrauzara(fayl: SvalenFayl) {
  const adres = URL.createObjectURL(fayl.blob);
  const vrazka = document.createElement('a');

  vrazka.href = adres;
  vrazka.download = fayl.imeNaFayla;
  document.body.append(vrazka);
  vrazka.click();
  vrazka.remove();

  URL.revokeObjectURL(adres);
}

function imeOtZaglavkite(contentDisposition: string | null): string {
  if (!contentDisposition) {
    return 'fayl';
  }

  // Първо filename*= (UTF-8), после простото filename=.
  const utf8 = /filename\*=UTF-8''([^;]+)/i.exec(contentDisposition);

  if (utf8?.[1]) {
    return decodeURIComponent(utf8[1]);
  }

  const prosto = /filename="?([^";]+)"?/i.exec(contentDisposition);

  return prosto?.[1] ?? 'fayl';
}

function chisloOtZaglavka(stoynost: string | null): number | null {
  if (!stoynost) {
    return null;
  }

  const chislo = Number(stoynost);

  return Number.isFinite(chislo) ? chislo : null;
}

export interface ProblemSFayl {
  /** Файла го няма. При паднала връзка това не се знае. */
  lipsva: boolean;
  prichina: string;
}

/**
 * Защо публичен файл не се показва. `<img>` казва само, че не е станало, и
 * причината се пита отделно, без кеша: записаното там може да е отпреди файлът
 * да изчезне.
 *
 * Прекъсната през `signal`, отговаря като при паднала връзка. Който я прекъсва,
 * вече не чака отговора.
 */
export async function zashtoNeSePokazva(
  path: string,
  signal: AbortSignal,
): Promise<ProblemSFayl> {
  try {
    const response = await fetch(path, { cache: 'no-store', signal });

    if (response.ok) {
      // Стига, че го има: оригиналът може да е 15 MB.
      void response.body?.cancel();

      return { lipsva: false, prichina: 'Браузърът не може да покаже този файл.' };
    }

    if (response.status === 404) {
      const problem = (await response.json()) as ProblemDetails;

      return { lipsva: true, prichina: problem.title ?? 'Няма такъв файл.' };
    }
  } catch {
    // Няма отговор, или 404 не е от API-то, а от нещо пред него.
  }

  return { lipsva: false, prichina: NYAMA_VRAZKA };
}

interface UploadOptions {
  /** 0–100. Вика се многократно, докато файлът пътува. */
  onProgress?: (procent: number) => void;
  signal?: AbortSignal;
}

/**
 * Качване на файл с показване на прогреса.
 *
 * Не минава през `request`, защото `fetch` не умее прогрес при КАЧВАНЕ:
 * `ReadableStream` в тялото на заявката не се поддържа навсякъде, а
 * `Response.body` дава прогрес само при изтегляне. XMLHttpRequest си остава
 * единственото, което съобщава колко байта са излезли — а снимка от
 * петнайсет мегабайта без прогресна лента изглежда като увиснал панел.
 */
export function uploadFile<T>(path: string, file: File, options: UploadOptions = {}): Promise<T> {
  return izpratiFayl<T>(path, file, options, true);
}

function izpratiFayl<T>(
  path: string,
  file: File,
  options: UploadOptions,
  allowRetry: boolean,
): Promise<T> {
  return new Promise<T>((resolve, reject) => {
    // Прекъснато, докато токенът се е подновявал: тогава няма заявка, която да
    // чуе прекъсването, и без тази проверка файлът тръгва втори път.
    if (options.signal?.aborted) {
      reject(new DOMException('Качването беше прекъснато.', 'AbortError'));
      return;
    }

    const zayavka = new XMLHttpRequest();
    const forma = new FormData();

    // Името на полето е „file“ — така се казва и параметърът на контролера.
    forma.append('file', file);

    zayavka.open('POST', path);
    zayavka.withCredentials = true;
    zayavka.setRequestHeader('Accept', 'application/json');

    if (accessToken) {
      zayavka.setRequestHeader('Authorization', `Bearer ${accessToken}`);
    }

    // Content-Type НЕ се задава ръчно. Браузърът го слага сам заедно с
    // границата на multipart; зададен отвън, границата липсва и сървърът
    // вижда тяло, което не може да разбере.

    if (options.onProgress) {
      zayavka.upload.addEventListener('progress', (sabitie) => {
        // `lengthComputable` е false, когато размерът не е известен. Тогава
        // процент няма — по-добре нищо, отколкото измислено число.
        if (sabitie.lengthComputable) {
          options.onProgress?.(Math.round((sabitie.loaded / sabitie.total) * 100));
        }
      });
    }

    zayavka.addEventListener('load', () => {
      if (zayavka.status === 401 && allowRetry) {
        // Токенът е изтекъл, докато файлът е пътувал. Подновява се и
        // качването се повтаря — което значи, че файлът минава по мрежата
        // втори път. Приема се: токенът живее петнайсет минути, качването
        // отнема секунди, и двете да се срещнат е рядкост.
        refreshAccessToken().then(
          (podnoven) => {
            if (podnoven) {
              izpratiFayl<T>(path, file, options, false).then(resolve, reject);
              return;
            }

            reject(greshkaOtXhr(zayavka));
          },
          () => reject(greshkaOtXhr(zayavka)),
        );

        return;
      }

      if (zayavka.status >= 200 && zayavka.status < 300) {
        try {
          resolve(zayavka.responseText ? (JSON.parse(zayavka.responseText) as T) : (undefined as T));
        } catch {
          reject(new ApiError('Сървърът върна отговор, който не се чете.', zayavka.status));
        }

        return;
      }

      reject(greshkaOtXhr(zayavka));
    });

    zayavka.addEventListener('error', () =>
      reject(new ApiError('Няма връзка със сървъра.', 0)));

    zayavka.addEventListener('timeout', () =>
      reject(new ApiError('Качването отне твърде дълго.', 0)));

    zayavka.addEventListener('abort', () =>
      reject(new DOMException('Качването беше прекъснато.', 'AbortError')));

    options.signal?.addEventListener('abort', () => zayavka.abort(), { once: true });

    zayavka.send(forma);
  });
}

function greshkaOtXhr(zayavka: XMLHttpRequest): ApiError {
  let title = zayavka.status === 0 ? 'Няма връзка със сървъра.' : `Грешка ${zayavka.status}`;
  let code: string | undefined;
  let errors: Record<string, string[]> | undefined;

  try {
    const problem = JSON.parse(zayavka.responseText) as ProblemDetails;
    title = problem.title ?? title;
    code = problem.code;
    errors = problem.errors;
  } catch {
    // тялото не е ProblemDetails
  }

  return new ApiError(title, zayavka.status, code, errors);
}
