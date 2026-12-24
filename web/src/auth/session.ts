export type Role = "Admin" | "RestaurantOwner";

/** What we keep after a successful login. The token proves who we are on every API call. */
export interface Session {
  token: string;
  expiresAt: string;
  role: Role;
  tenantId: string | null;
}

const KEY = "ra.session";

/** The stored session, or null if there is none or it has expired (an expired one is removed). */
export function loadSession(): Session | null {
  const raw = localStorage.getItem(KEY);
  if (!raw) return null;
  try {
    const session = JSON.parse(raw) as Session;
    if (new Date(session.expiresAt).getTime() <= Date.now()) {
      clearSession();
      return null;
    }
    return session;
  } catch {
    clearSession();
    return null;
  }
}

export function saveSession(session: Session): void {
  localStorage.setItem(KEY, JSON.stringify(session));
}

export function clearSession(): void {
  localStorage.removeItem(KEY);
}
