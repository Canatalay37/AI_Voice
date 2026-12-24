import { expect, test } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { server } from "../../test/server";
import { ownerSession, renderWithProviders } from "../../test/render";
import { OptionGroupEditor } from "./OptionGroupEditor";
import type { ProductDto } from "../../api/types";

const product: ProductDto = {
  id: "p1", categoryId: "c1", name: "Karışık", description: null, basePrice: 260, isAvailable: true, isActive: true, sortOrder: 1,
  optionGroups: [{
    id: "g1", name: "Boy", isRequired: true, minSelect: 1, maxSelect: 1, sortOrder: 1,
    options: [{ id: "o1", name: "Büyük", priceDelta: 80, isAvailable: true, sortOrder: 1 }],
  }],
};

const ignoreRefetch = () => server.use(http.get("/api/restaurant/products", () => HttpResponse.json([product])));

test("edit option price sends full PUT", async () => {
  ignoreRefetch();
  let body: unknown = null;
  server.use(http.put("/api/restaurant/options/o1", async ({ request }) => {
    body = await request.json();
    return HttpResponse.json({ ...product.optionGroups[0].options[0], priceDelta: 90 });
  }));
  renderWithProviders(<OptionGroupEditor product={product} />, ownerSession);
  await userEvent.click(screen.getByRole("button", { name: "Büyük düzenle" }));
  const price = screen.getByLabelText("Büyük fiyat farkı");
  await userEvent.clear(price);
  await userEvent.type(price, "90");
  await userEvent.click(screen.getByRole("button", { name: "Büyük kaydet" }));
  await waitFor(() => expect(body).toEqual({ name: "Büyük", priceDelta: 90, isAvailable: true, sortOrder: 1 }));
  await waitFor(() => expect(screen.queryByRole("button", { name: "Büyük kaydet" })).not.toBeInTheDocument());
});

test("edit group rules sends PUT", async () => {
  ignoreRefetch();
  let body: unknown = null;
  server.use(http.put("/api/restaurant/option-groups/g1", async ({ request }) => {
    body = await request.json();
    return HttpResponse.json({ ...product.optionGroups[0], maxSelect: 2 });
  }));
  renderWithProviders(<OptionGroupEditor product={product} />, ownerSession);
  await userEvent.click(screen.getByRole("button", { name: "Boy grubunu düzenle" }));
  const max = screen.getByLabelText("Boy en çok");
  await userEvent.clear(max);
  await userEvent.type(max, "2");
  await userEvent.click(screen.getByRole("button", { name: "Boy grubunu kaydet" }));
  await waitFor(() => expect(body).toEqual({ name: "Boy", isRequired: true, minSelect: 1, maxSelect: 2, sortOrder: 1 }));
});

test("rejected group edit shows the reason and stays open", async () => {
  ignoreRefetch();
  server.use(http.put("/api/restaurant/option-groups/g1", () => HttpResponse.json(
    { title: "En az seçim, en çok seçimden büyük olamaz.", status: 400, code: "VALIDATION" }, { status: 400 })));
  renderWithProviders(<OptionGroupEditor product={product} />, ownerSession);
  await userEvent.click(screen.getByRole("button", { name: "Boy grubunu düzenle" }));
  await userEvent.click(screen.getByRole("button", { name: "Boy grubunu kaydet" }));
  expect(await screen.findByText("En az seçim, en çok seçimden büyük olamaz.")).toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Boy grubunu kaydet" })).toBeInTheDocument();
});
