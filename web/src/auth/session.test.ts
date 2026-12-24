import { expect, test } from "vitest";
import { clearSession, loadSession, saveSession } from "./session";

test("saved session is loaded back", () => {
  saveSession({ token: "t", expiresAt: "2999-01-01T00:00:00Z", role: "RestaurantOwner", tenantId: "x" });
  expect(loadSession()?.token).toBe("t");
  clearSession();
  expect(loadSession()).toBeNull();
});

test("expired session is ignored", () => {
  saveSession({ token: "old", expiresAt: "2000-01-01T00:00:00Z", role: "Admin", tenantId: null });
  expect(loadSession()).toBeNull();
  expect(localStorage.getItem("ra.session")).toBeNull();
});
