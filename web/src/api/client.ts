import { loadSession } from "../auth/session";

/** An API call that failed. `message` is the backend's Turkish explanation (ProblemDetails.title). */
export class ApiError extends Error {
  readonly status: number;
  readonly code: string | null;

  constructor(message: string, status: number, code: string | null) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.code = code;
  }
}

type Method = "GET" | "POST" | "PUT" | "DELETE";

let onUnauthorized: () => void = () => {};

/** Called whenever the API answers 401 (session missing/expired/revoked), except for the login call itself. */
export function setUnauthorizedHandler(handler: () => void): void {
  onUnauthorized = handler;
}

const LOGIN_PATH = "/api/auth/login";

/** The one way the panel talks to the API: adds the token, sends/reads JSON, turns errors into ApiError. */
export async function apiFetch<T = void>(path: string, options: { method?: Method; body?: unknown } = {}): Promise<T> {
  const headers: Record<string, string> = { Accept: "application/json" };
  const session = loadSession();
  if (session) headers.Authorization = `Bearer ${session.token}`;
  if (options.body !== undefined) headers["Content-Type"] = "application/json";

  const response = await fetch(path, {
    method: options.method ?? "GET",
    headers,
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
  });

  if (response.status === 401 && path !== LOGIN_PATH) onUnauthorized();

  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { title?: string; code?: string } | null;
    throw new ApiError(problem?.title ?? "Beklenmeyen bir hata oluştu.", response.status, problem?.code ?? null);
  }
  if (response.status === 204) return undefined as T;
  return await response.json() as T;
}
