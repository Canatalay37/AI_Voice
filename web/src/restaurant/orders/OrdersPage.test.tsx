import { afterEach, expect, test } from "vitest";
import { focusManager } from "@tanstack/react-query";
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { server } from "../../test/server";
import { ownerSession, renderWithProviders } from "../../test/render";
import { OrdersPage } from "./OrdersPage";
import type { OrderDto, OrderStatus, OrderType } from "../../api/types";

function order(n: number, status: OrderStatus, type: OrderType = "Delivery", createdAt = new Date().toISOString()): OrderDto {
  return {
    id: `o${n}`, orderNumber: n, conversationId: "c", customerId: "u", orderType: type, status,
    subtotal: 380, deliveryFee: type === "Delivery" ? 30 : 0, total: type === "Delivery" ? 410 : 380,
    customerName: "Ayşe Yılmaz", customerPhone: "+905321234567",
    deliveryAddress: type === "Delivery" ? "Moda Cad. 5" : null, customerNote: null,
    createdAt, updatedAt: createdAt,
    items: [{ id: `i${n}`, productId: "p", productName: "Karışık", unitPrice: 340, quantity: 1, lineTotal: 340, note: null,
      options: [{ optionId: "x", optionGroupName: "Boy", optionName: "Büyük", priceDelta: 80 }] }],
  };
}

const card = (n: number) => screen.findByTestId(`order-${n}`);

test("active filter asks the API for unfinished orders of any day", async () => {
  let url = "";
  server.use(http.get("/api/restaurant/orders", ({ request }) => {
    url = request.url;
    return HttpResponse.json([order(1, "Pending", "Delivery", "2026-12-23T22:00:00Z")]);
  }));
  renderWithProviders(<OrdersPage />, ownerSession);
  expect(await card(1)).toBeInTheDocument();
  const params = new URL(url).searchParams;
  expect(params.get("active")).toBe("true");
  expect(params.has("date")).toBe(false);
});

test("shows only valid buttons", async () => {
  server.use(http.get("/api/restaurant/orders", () => HttpResponse.json([order(7, "Ready", "Pickup")])));
  renderWithProviders(<OrdersPage />, ownerSession);
  const c = within(await card(7));
  expect(c.getByRole("button", { name: "Tamamlandı" })).toBeInTheDocument();
  expect(c.getByRole("button", { name: "İptal" })).toBeInTheDocument();
  expect(c.queryByRole("button", { name: "Yolda" })).not.toBeInTheDocument();
});

test("new order after refresh is highlighted", async () => {
  let orders = [order(1, "Pending")];
  server.use(http.get("/api/restaurant/orders", () => HttpResponse.json(orders)));
  renderWithProviders(<OrdersPage refreshMs={50} />, ownerSession);
  expect(await card(1)).toHaveAttribute("data-new", "false");

  orders = [order(2, "Pending"), order(1, "Pending")];
  await waitFor(() => expect(screen.getByTestId("order-2")).toHaveAttribute("data-new", "true"));
  expect(screen.getByTestId("order-1")).toHaveAttribute("data-new", "false");
});

test("status change sends PUT and refreshes", async () => {
  let body: unknown = null;
  let status: OrderStatus = "Confirmed";
  server.use(
    http.get("/api/restaurant/orders", () => HttpResponse.json([order(3, status)])),
    http.put("/api/restaurant/orders/o3/status", async ({ request }) => {
      body = await request.json();
      status = "Preparing";
      return HttpResponse.json(order(3, "Preparing"));
    }),
  );
  renderWithProviders(<OrdersPage />, ownerSession);
  await userEvent.click(within(await card(3)).getByRole("button", { name: "Hazırlanıyor" }));
  expect(body).toEqual({ status: "Preparing" });
  await waitFor(() => expect(within(screen.getByTestId("order-3")).getByRole("button", { name: "Hazır" })).toBeInTheDocument());
});

test("status change conflict shows message", async () => {
  server.use(
    http.get("/api/restaurant/orders", () => HttpResponse.json([order(4, "Confirmed")])),
    http.put("/api/restaurant/orders/o4/status", () => HttpResponse.json(
      { title: "Sipariş durumu Ready → Preparing olarak değiştirilemez.", status: 409, code: "INVALID_STATUS_TRANSITION" },
      { status: 409 })),
  );
  renderWithProviders(<OrdersPage />, ownerSession);
  const button = within(await card(4)).getByRole("button", { name: "Hazırlanıyor" });
  await userEvent.click(button);
  expect(await screen.findByText("Sipariş durumu Ready → Preparing olarak değiştirilemez.")).toBeInTheDocument();
  await waitFor(() => expect(within(screen.getByTestId("order-4")).getByRole("button", { name: "Hazırlanıyor" })).toBeEnabled());
});

test("cancel asks for confirmation", async () => {
  let called = false;
  server.use(
    http.get("/api/restaurant/orders", () => HttpResponse.json([order(5, "Pending")])),
    http.put("/api/restaurant/orders/o5/status", () => { called = true; return HttpResponse.json(order(5, "Cancelled")); }),
  );
  renderWithProviders(<OrdersPage />, ownerSession);
  await userEvent.click(within(await card(5)).getByRole("button", { name: "İptal" }));
  expect(await screen.findByText(/#5 numaralı siparişi iptal etmek/)).toBeInTheDocument();
  expect(called).toBe(false);
  await userEvent.click(screen.getByRole("button", { name: "Evet, iptal et" }));
  await waitFor(() => expect(called).toBe(true));
});

test("clicking an order shows its details", async () => {
  server.use(http.get("/api/restaurant/orders", () => HttpResponse.json([order(6, "Pending")])));
  renderWithProviders(<OrdersPage />, ownerSession);
  await userEvent.click(within(await card(6)).getByText("#6"));
  expect(await screen.findByText("Moda Cad. 5")).toBeInTheDocument();
  expect(screen.getByText(/Boy: Büyük/)).toBeInTheDocument();
  expect(screen.getByText("+905321234567")).toBeInTheDocument();
});

test("switching filter does not mark old orders as new", async () => {
  server.use(http.get("/api/restaurant/orders", ({ request }) =>
    HttpResponse.json(new URL(request.url).searchParams.has("date")
      ? [order(9, "Completed"), order(8, "Pending")]
      : [order(8, "Pending")])));
  renderWithProviders(<OrdersPage />, ownerSession);
  expect(await card(8)).toBeInTheDocument();
  await userEvent.click(screen.getByText("Bugün"));
  expect(await card(9)).toHaveAttribute("data-new", "false");
  expect(screen.queryByText("Yeni sipariş")).not.toBeInTheDocument();
});

afterEach(() => focusManager.setFocused(undefined));

/** Active orders (the alert feed) grow over time; any other filter gets a fixed list. */
function activeFeed(initial: OrderDto[], other: OrderDto[] = []) {
  const state = { active: initial };
  server.use(http.get("/api/restaurant/orders", ({ request }) =>
    HttpResponse.json(new URL(request.url).searchParams.get("active") === "true" ? state.active : other)));
  return state;
}

test("new order is announced while another filter is shown", async () => {
  const feed = activeFeed([order(1, "Pending")], [order(20, "Completed")]);
  renderWithProviders(<OrdersPage refreshMs={50} />, ownerSession);
  expect(await card(1)).toBeInTheDocument();
  await userEvent.click(screen.getByText("Tamamlandı"));
  expect(await card(20)).toBeInTheDocument();

  feed.active = [order(2, "Pending"), order(1, "Pending")];
  expect(await screen.findByText("Yeni sipariş")).toBeInTheDocument();
});

test("keeps checking for orders while the tab is in the background", async () => {
  const feed = activeFeed([order(1, "Pending")]);
  renderWithProviders(<OrdersPage refreshMs={50} />, ownerSession);
  expect(await card(1)).toBeInTheDocument();

  focusManager.setFocused(false); // owner switched to another tab
  feed.active = [order(3, "Pending"), order(1, "Pending")];
  expect(await screen.findByText("Yeni sipariş")).toBeInTheDocument();
});
