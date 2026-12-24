import { beforeEach, expect, test } from "vitest";
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { server } from "../test/server";
import { adminSession, renderWithProviders } from "../test/render";
import { TenantsPage } from "./TenantsPage";
import { slugify } from "./slugify";
import type { TenantSummaryDto } from "../api/types";

let tenants: TenantSummaryDto[];
beforeEach(() => {
  tenants = [{ id: "t1", name: "Napoli Pizza", slug: "napoli-pizza", isActive: true, ownerEmail: "owner@napoli-pizza.test", createdAt: "2026-12-07T10:00:00Z" }];
  server.use(http.get("/api/admin/tenants", () => HttpResponse.json(tenants)));
});

test("slugify turkish names", () => {
  expect(slugify("Çiğ Köfte Ünlü")).toBe("cig-kofte-unlu");
  expect(slugify("Kebap Evi Şişli")).toBe("kebap-evi-sisli");
  expect(slugify("  İstanbul  Döner!! ")).toBe("istanbul-doner");
});

test("lists tenants with owner email", async () => {
  renderWithProviders(<TenantsPage />, adminSession);
  expect(await screen.findByText("Napoli Pizza")).toBeInTheDocument();
  expect(screen.getByText("owner@napoli-pizza.test")).toBeInTheDocument();
});

async function fillCreateForm(dialog: HTMLElement) {
  await userEvent.type(within(dialog).getByLabelText(/^Restoran adı/), "Kebap Evi Şişli");
  expect(within(dialog).getByLabelText(/^Slug/)).toHaveValue("kebap-evi-sisli");
  await userEvent.type(within(dialog).getByLabelText(/^Sahip e-postası/), "owner@kebap.test");
  await userEvent.type(within(dialog).getByLabelText(/^Geçici şifre/), "GeciciSifre1!");
}

test("create tenant posts and shows new row", async () => {
  let body: Record<string, unknown> | null = null;
  server.use(http.post("/api/admin/tenants", async ({ request }) => {
    body = await request.json() as Record<string, unknown>;
    const created = { id: "t2", name: "Kebap Evi Şişli", slug: "kebap-evi-sisli", isActive: true, ownerEmail: "owner@kebap.test", createdAt: "2026-12-24T10:00:00Z" };
    tenants = [...tenants, created];
    return HttpResponse.json(created, { status: 201 });
  }));
  renderWithProviders(<TenantsPage />, adminSession);
  await userEvent.click(await screen.findByRole("button", { name: "Yeni restoran" }));
  const dialog = await screen.findByRole("dialog");
  await fillCreateForm(dialog);
  await userEvent.click(within(dialog).getByRole("button", { name: "Oluştur" }));
  expect(await screen.findByText("owner@kebap.test")).toBeInTheDocument();
  expect(body).toMatchObject({
    name: "Kebap Evi Şişli", slug: "kebap-evi-sisli", ownerEmail: "owner@kebap.test", ownerPassword: "GeciciSifre1!",
    acceptsDelivery: true, acceptsPickup: true,
  });
});

test("conflict shows backend message", async () => {
  server.use(http.post("/api/admin/tenants", () => HttpResponse.json(
    { title: "'kebap-evi-sisli' slug'ı zaten kullanılıyor.", status: 409, code: "CONFLICT" }, { status: 409 })));
  renderWithProviders(<TenantsPage />, adminSession);
  await userEvent.click(await screen.findByRole("button", { name: "Yeni restoran" }));
  const dialog = await screen.findByRole("dialog");
  await fillCreateForm(dialog);
  await userEvent.click(within(dialog).getByRole("button", { name: "Oluştur" }));
  expect(await within(dialog).findByText("'kebap-evi-sisli' slug'ı zaten kullanılıyor.")).toBeInTheDocument();
  expect(screen.getByRole("dialog")).toBeInTheDocument();
});

test("deactivate asks confirmation then PUTs", async () => {
  let body: unknown = null;
  server.use(http.put("/api/admin/tenants/t1/status", async ({ request }) => {
    body = await request.json();
    tenants = [{ ...tenants[0], isActive: false }];
    return HttpResponse.json(tenants[0]);
  }));
  renderWithProviders(<TenantsPage />, adminSession);
  await userEvent.click(await screen.findByLabelText("Napoli Pizza aktif"));
  expect(await screen.findByText(/hemen oturumdan çıkarılır/)).toBeInTheDocument();
  expect(body).toBeNull();
  await userEvent.click(screen.getByRole("button", { name: "Evet, pasif yap" }));
  await waitFor(() => expect(body).toEqual({ isActive: false }));
});

test("reactivate needs no confirmation", async () => {
  tenants = [{ ...tenants[0], isActive: false }];
  let body: unknown = null;
  server.use(http.put("/api/admin/tenants/t1/status", async ({ request }) => {
    body = await request.json();
    return HttpResponse.json({ ...tenants[0], isActive: true });
  }));
  renderWithProviders(<TenantsPage />, adminSession);
  await userEvent.click(await screen.findByLabelText("Napoli Pizza aktif"));
  await waitFor(() => expect(body).toEqual({ isActive: true }));
});

test("tenants that fail to load say so", async () => {
  server.use(http.get("/api/admin/tenants", () => HttpResponse.json({ title: "x" }, { status: 500 })));
  renderWithProviders(<TenantsPage />, adminSession);
  expect(await screen.findByText("Restoranlar yüklenemedi. Sayfayı yenileyip tekrar deneyin.")).toBeInTheDocument();
});
