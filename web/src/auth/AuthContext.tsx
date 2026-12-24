import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { Navigate } from "react-router";
import { useQueryClient } from "@tanstack/react-query";
import { apiFetch, setUnauthorizedHandler } from "../api/client";
import { clearSession, loadSession, saveSession, type Role, type Session } from "./session";

interface AuthValue {
  session: Session | null;
  login(email: string, password: string): Promise<Session>;
  logout(): void;
}

const AuthContext = createContext<AuthValue | null>(null);

interface LoginResponse { token: string; expiresAt: string; role: Role; tenantId: string | null }

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(() => loadSession());
  const queryClient = useQueryClient();

  // Cached server data belongs to whoever was logged in; drop it so the next user never sees it, even briefly.
  const logout = useCallback(() => {
    clearSession();
    queryClient.clear();
    setSession(null);
  }, [queryClient]);

  // Any 401 from the API means the session is gone (expired, or the user/restaurant was deactivated).
  useEffect(() => setUnauthorizedHandler(logout), [logout]);

  const login = useCallback(async (email: string, password: string) => {
    const result = await apiFetch<LoginResponse>("/api/auth/login", { method: "POST", body: { email, password } });
    const next: Session = { token: result.token, expiresAt: result.expiresAt, role: result.role, tenantId: result.tenantId };
    queryClient.clear();
    saveSession(next);
    setSession(next);
    return next;
  }, [queryClient]);

  const value = useMemo(() => ({ session, login, logout }), [session, login, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthValue {
  const value = useContext(AuthContext);
  if (!value) throw new Error("useAuth must be used inside AuthProvider");
  return value;
}

/** Where each role starts after login. */
export function homeFor(role: Role): string {
  return role === "Admin" ? "/admin/tenants" : "/restaurant/orders";
}

/** Shows its children only to the given role; others go to login or their own home page. */
export function RequireRole({ role, children }: { role: Role; children: ReactNode }) {
  const { session } = useAuth();
  if (!session) return <Navigate to="/login" replace />;
  if (session.role !== role) return <Navigate to={homeFor(session.role)} replace />;
  return <>{children}</>;
}
