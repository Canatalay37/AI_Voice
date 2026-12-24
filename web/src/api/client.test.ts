import { describe, expect, test, vi } from "vitest";
import { http, HttpResponse } from "msw";
import { server } from "../test/server";
import { apiFetch, ApiError, setUnauthorizedHandler } from "./client";
import { saveSession } from "../auth/session";

describe("apiFetch", () => {
  test("adds bearer token and parses json", async () => {
    saveSession({ token: "t1", expiresAt: "2999-01-01T00:00:00Z", role: "Admin", tenantId: null });
    let auth: string | null = null;
    server.use(http.get("/api/auth/me", ({ request }) => {
      auth = request.headers.get("Authorization");
      return HttpResponse.json({ email: "a@test.local" });
    }));
    const me = await apiFetch<{ email: string }>("/api/auth/me");
    expect(auth).toBe("Bearer t1");
    expect(me.email).toBe("a@test.local");
  });

  test("problem details become ApiError", async () => {
    server.use(http.put("/api/restaurant/orders/1/status", () =>
      HttpResponse.json({ title: "Sipariş durumu Ready → Confirmed olarak değiştirilemez.", status: 409, code: "INVALID_STATUS_TRANSITION" }, { status: 409 })));
    const error = await apiFetch("/api/restaurant/orders/1/status", { method: "PUT", body: { status: "Confirmed" } }).catch(e => e);
    expect(error).toBeInstanceOf(ApiError);
    expect(error.status).toBe(409);
    expect(error.code).toBe("INVALID_STATUS_TRANSITION");
    expect(error.message).toBe("Sipariş durumu Ready → Confirmed olarak değiştirilemez.");
  });

  test("401 calls unauthorized handler except login", async () => {
    const handler = vi.fn();
    setUnauthorizedHandler(handler);
    server.use(
      http.get("/api/restaurant/orders", () => HttpResponse.json({ title: "x", code: "UNAUTHORIZED" }, { status: 401 })),
      http.post("/api/auth/login", () => HttpResponse.json({ title: "E-posta veya şifre hatalı.", code: "INVALID_CREDENTIALS" }, { status: 401 })),
    );
    await apiFetch("/api/restaurant/orders").catch(() => {});
    expect(handler).toHaveBeenCalledTimes(1);
    await apiFetch("/api/auth/login", { method: "POST", body: {} }).catch(() => {});
    expect(handler).toHaveBeenCalledTimes(1);
  });

  test("204 returns undefined", async () => {
    server.use(http.post("/api/auth/change-password", () => new HttpResponse(null, { status: 204 })));
    expect(await apiFetch("/api/auth/change-password", { method: "POST", body: {} })).toBeUndefined();
  });
});
