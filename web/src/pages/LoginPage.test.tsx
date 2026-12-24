import { expect, test } from "vitest";
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { server } from "../test/server";
import { renderApp } from "../test/render";

function loginReturns(role: "Admin" | "RestaurantOwner") {
  server.use(
    http.post("/api/auth/login", () => HttpResponse.json({
      token: "tok", expiresAt: "2999-01-01T00:00:00Z", role, tenantId: role === "Admin" ? null : "t-napoli",
    })),
    http.get("/api/auth/me", () => HttpResponse.json({
      id: "u1", email: "x@test.local", role, tenantId: null, tenantName: role === "Admin" ? null : "Napoli Pizza",
    })),
    http.get("/api/restaurant/orders", () => HttpResponse.json([])),
    http.get("/api/admin/tenants", () => HttpResponse.json([])),
  );
}

async function submitLogin() {
  await userEvent.type(screen.getByLabelText(/^E-posta/), "x@test.local");
  await userEvent.type(screen.getByLabelText(/^Şifre/), "Sifre123!");
  await userEvent.click(screen.getByRole("button", { name: "Giriş yap" }));
}

test("owner lands on orders, admin on tenants", async () => {
  loginReturns("RestaurantOwner");
  const first = renderApp("/login");
  await submitLogin();
  expect(await screen.findByRole("heading", { name: "Siparişler" })).toBeInTheDocument();
  first.unmount();
  localStorage.clear();

  loginReturns("Admin");
  renderApp("/login");
  await submitLogin();
  expect(await screen.findByRole("heading", { name: "Restoranlar" })).toBeInTheDocument();
});

test("wrong credentials shows backend message", async () => {
  server.use(http.post("/api/auth/login", () =>
    HttpResponse.json({ title: "E-posta veya şifre hatalı.", status: 401, code: "INVALID_CREDENTIALS" }, { status: 401 })));
  renderApp("/login");
  await submitLogin();
  expect(await screen.findByText("E-posta veya şifre hatalı.")).toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Giriş yap" })).toBeInTheDocument();
});

test("restaurant page without session goes to login", async () => {
  renderApp("/restaurant/orders");
  expect(await screen.findByRole("button", { name: "Giriş yap" })).toBeInTheDocument();
});
