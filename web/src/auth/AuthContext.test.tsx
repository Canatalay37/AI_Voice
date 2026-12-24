import { expect, test } from "vitest";
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { delay, http, HttpResponse } from "msw";
import { server } from "../test/server";
import { ownerSession, renderApp } from "../test/render";

const anOrder = (n: number) => ({
  id: `o${n}`, orderNumber: n, conversationId: "c", customerId: "u", orderType: "Pickup", status: "Pending",
  subtotal: 80, deliveryFee: 0, total: 80, customerName: "X", customerPhone: "+905320000000",
  deliveryAddress: null, customerNote: null, createdAt: new Date().toISOString(), updatedAt: new Date().toISOString(), items: [],
});

test("next user never sees the previous user's cached data", async () => {
  server.use(
    http.get("/api/auth/me", () => HttpResponse.json({ id: "u", email: "x@test.local", role: "RestaurantOwner", tenantId: "t", tenantName: "R" })),
    http.get("/api/restaurant/orders", async ({ request }) => {
      if (request.headers.get("Authorization") === "Bearer owner-token") return HttpResponse.json([anOrder(1)]);
      await delay(300); // the second owner's data is slow to arrive
      return HttpResponse.json([anOrder(7)]);
    }),
    http.post("/api/auth/login", () => HttpResponse.json({ token: "tok-b", expiresAt: "2999-01-01T00:00:00Z", role: "RestaurantOwner", tenantId: "t-b" })),
  );

  renderApp("/restaurant/orders", ownerSession);
  expect(await screen.findByTestId("order-1")).toBeInTheDocument();
  await userEvent.click(screen.getByRole("button", { name: "Çıkış" }));

  await userEvent.type(await screen.findByLabelText(/^E-posta/), "b@test.local");
  await userEvent.type(screen.getByLabelText(/^Şifre/), "Sifre123!");
  await userEvent.click(screen.getByRole("button", { name: "Giriş yap" }));

  expect(await screen.findByRole("heading", { name: "Siparişler" })).toBeInTheDocument();
  expect(screen.queryByTestId("order-1")).not.toBeInTheDocument();
  expect(await screen.findByTestId("order-7")).toBeInTheDocument();
});
