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
      const response = await fetch('/api/auth/refresh', {
        method: 'POST',
        credentials: 'include',
        headers: { Accept: 'application/json' },
      });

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
        ? 'Няма връзка със сървъра. Провери дали API-то работи.'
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