import { beforeEach, expect, test } from "vitest";
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { server } from "../../test/server";
import { ownerSession, renderWithProviders } from "../../test/render";
import { MenuPage } from "./MenuPage";
import type { CategoryDto, ProductDto } from "../../api/types";

let categories: CategoryDto[];
let products: ProductDto[];

const product = (id: string, categoryId: string, name: string, basePrice: number): ProductDto => ({
  id, categoryId, name, description: null, basePrice, isAvailable: true, isActive: true, sortOrder: 1, optionGroups: [],
});

beforeEach(() => {
  categories = [
    { id: "c1", name: "Pizzalar", sortOrder: 1, isActive: true },
    { id: "c2", name: "İçecekler", sortOrder: 2, isActive: true },
  ];
  products = [product("p1", "c1", "Karışık", 260), product("p2", "c2", "Kola", 40)];
  server.use(
    http.get("/api/restaurant/categories", () => HttpResponse.json(categories)),
    http.get("/api/restaurant/products", () => HttpResponse.json(products)),
  );
});

test("lists categories and products of selected category", async () => {
  renderWithProviders(<MenuPage />, ownerSession);
  expect(await screen.findByText("Karışık")).toBeInTheDocument();
  expect(screen.queryByText("Kola")).not.toBeInTheDocument();
  await userEvent.click(screen.getByText("İçecekler"));
  expect(await screen.findByText("Kola")).toBeInTheDocument();
  expect(screen.queryByText("Karışık")).not.toBeInTheDocument();
});

test("availability toggle sends full PUT with isAvailable false", async () => {
  let body: unknown = null;
  server.use(http.put("/api/restaurant/products/p2", async ({ request }) => {
    body = await request.json();
    return HttpResponse.json({ ...products[1], isAvailable: false });
  }));
  renderWithProviders(<MenuPage />, ownerSession);
  await userEvent.click(await screen.findByText("İçecekler"));
  await userEvent.click(await screen.findByLabelText("Kola satışta"));
  await waitFor(() => expect(body).toEqual({
    categoryId: "c2", name: "Kola", description: null, basePrice: 40, isAvailable: false, sortOrder: 1,
  }));
});

test("create product appears in list", async () => {
  let posted: Record<string, unknown> | null = null;
  server.use(http.post("/api/restaurant/products", async ({ request }) => {
    posted = await request.json() as Record<string, unknown>;
    const created = product("p3", "c1", "Margarita", 220);
    products = [...products, created];
    return HttpResponse.json(created, { status: 201 });
  }));
  renderWithProviders(<MenuPage />, ownerSession);
  await userEvent.click(await screen.findByRole("button", { name: "Ürün ekle" }));
  const dialog = await screen.findByRole("dialog");
  await userEvent.type(within(dialog).getByLabelText(/^Ad/), "Margarita");
  await userEvent.clear(within(dialog).getByLabelText(/^Taban fiyat/));
  await userEvent.type(within(dialog).getByLabelText(/^Taban fiyat/), "220");
  await userEvent.click(within(dialog).getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Margarita")).toBeInTheDocument();
  expect(posted).toMatchObject({ categoryId: "c1", name: "Margarita", basePrice: 220, isAvailable: true });
});

test("backend validation error is shown in form", async () => {
  server.use(http.post("/api/restaurant/products", () => HttpResponse.json(
    { title: "Taban fiyat 0 veya daha büyük olmalı.", status: 400, code: "VALIDATION" }, { status: 400 })));
  renderWithProviders(<MenuPage />, ownerSession);
  await userEvent.click(await screen.findByRole("button", { name: "Ürün ekle" }));
  const dialog = await screen.findByRole("dialog");
  await userEvent.type(within(dialog).getByLabelText(/^Ad/), "X");
  await userEvent.click(within(dialog).getByRole("button", { name: "Kaydet" }));
  expect(await within(dialog).findByText("Taban fiyat 0 veya daha büyük olmalı.")).toBeInTheDocument();
  expect(screen.getByRole("dialog")).toBeInTheDocument();
});

test("delete asks for confirmation", async () => {
  let deleted = false;
  server.use(http.delete("/api/restaurant/products/p1", () => {
    deleted = true;
    products = products.filter(p => p.id !== "p1");
    return new HttpResponse(null, { status: 204 });
  }));
  renderWithProviders(<MenuPage />, ownerSession);
  await userEvent.click(await screen.findByLabelText("Karışık sil"));
  expect(await screen.findByText(/geçmiş siparişler etkilenmez/)).toBeInTheDocument();
  expect(deleted).toBe(false);
  await userEvent.click(screen.getByRole("button", { name: "Evet, sil" }));
  await waitFor(() => expect(deleted).toBe(true));
  await waitFor(() => expect(screen.queryByText("Karışık")).not.toBeInTheDocument());
});

test("add category", async () => {
  server.use(http.post("/api/restaurant/categories", async ({ request }) => {
    const body = await request.json() as { name: string };
    const created = { id: "c3", name: body.name, sortOrder: 3, isActive: true };
    categories = [...categories, created];
    return HttpResponse.json(created, { status: 201 });
  }));
  renderWithProviders(<MenuPage />, ownerSession);
  await userEvent.click(await screen.findByRole("button", { name: "Kategori ekle" }));
  const dialog = await screen.findByRole("dialog");
  await userEvent.type(within(dialog).getByLabelText(/^Ad/), "Tatlılar");
  await userEvent.click(within(dialog).getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Tatlılar")).toBeInTheDocument();
});

test("menu that fails to load says so", async () => {
  server.use(http.get("/api/restaurant/products", () => HttpResponse.json({ title: "x" }, { status: 500 })));
  renderWithProviders(<MenuPage />, ownerSession);
  expect(await screen.findByText("Menü yüklenemedi. Sayfayı yenileyip tekrar deneyin.")).toBeInTheDocument();
  expect(screen.queryByText("Bu kategoride ürün yok.")).not.toBeInTheDocument();
});

test("failed category delete shows the reason", async () => {
  server.use(http.delete("/api/restaurant/categories/c1", () => HttpResponse.json(
    { title: "Kategori bulunamadı.", status: 404, code: "NOT_FOUND" }, { status: 404 })));
  renderWithProviders(<MenuPage />, ownerSession);
  await userEvent.click(await screen.findByLabelText("Pizzalar sil"));
  await userEvent.click(screen.getByRole("button", { name: "Evet, sil" }));
  expect(await screen.findByText("Kategori bulunamadı.")).toBeInTheDocument();
});
