/**
 * Обвивка около fetch. Описва на едно място как изглежда грешка от API-то —
 * същият ProblemDetails формат, който сложихме в 0.4a.
 *
 * От Етап 9 клиентът носи и access токена: витрината вече има профил. Токенът
 * живее САМО в паметта — не в localStorage, откъдето всеки скрипт в страницата
 * може да го прочете и където преживява затварянето на таба. При презареждане
 * новият токен се взема от refresh бисквитката, която JavaScript не вижда.
 *
 * Логиката е същата като в панела (`frontend/admin/src/api/client.ts`) и това
 * е ЗНАЕН дълг: двата файла трябва да се обединят в `shared`. Не се прави сега,
 * защото панелният клиент носи и качване на файлове, и формата на страниците,
 * и пренасянето му значи да се пипне всеки екран на панела. Разминаване между
 * двата файла не може да навреди на потребител — витрината и панелът не вървят
 * в един таб — но вреди на поддръжката.
 */

let accessToken: string | null = null;
let refreshing: Promise<boolean> | null = null;

export function setAccessToken(token: string | null) {
  accessToken = token;
}

export function imaToken(): boolean {
  return accessToken !== null;
}

export class ApiError extends Error {
  readonly status: number;
  readonly code: string | undefined;
  readonly errors: Record<string, string[]> | undefined;

  constructor(
    message: string,
    status: number,
    code?: string,
    errors?: Record<string, string[]>,
  ) {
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
 * смята това за откраднат токен и отменя ЦЯЛАТА верига. Посетителят би бил
 * изхвърлен точно защото страницата е била бърза.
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

  // Access токенът живее 15 минути. Изтече ли, се подновява веднъж и заявката
  // се повтаря — посетителят не вижда нищо.
  //
  // Повторението важи САМО когато вече има токен: 401 без токен значи „тази
  // страница иска вход“, и там ротация няма какво да поднови. Без тази
  // проверка всяко отваряне на профила от излязъл посетител би пускало по
  // един излишен refresh.
  if (response.status === 401 && allowRetry && accessToken !== null) {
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
      // Тялото не е ProblemDetails — оставаме с общото съобщение.
    }

    throw new ApiError(title, response.status, code, errors);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export function apiGet<T>(path: string): Promise<T> {
  return request<T>(path);
}

export function apiPost<T>(path: string, body?: unknown): Promise<T> {
  return request<T>(path, { method: 'POST', body });
}

export function apiPut<T>(path: string, body?: unknown): Promise<T> {
  return request<T>(path, { method: 'PUT', body });
}

export function apiDelete<T>(path: string): Promise<T> {
  return request<T>(path, { method: 'DELETE' });
}
