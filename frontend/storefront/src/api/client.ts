/**
 * Обвивка около fetch. Описва на едно място как изглежда грешка от API-то —
 * същият ProblemDetails формат, който сложихме в 0.4a.
 */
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

export async function apiGet<T>(path: string): Promise<T> {
  const response = await fetch(path, {
    headers: { Accept: 'application/json' },
    credentials: 'include',
  });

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
      // Тялото не е ProblemDetails — оставаме с общото съобщение.
    }

    throw new ApiError(title, response.status, code, errors);
  }

  return (await response.json()) as T;
}