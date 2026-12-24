import { beforeEach, expect, test } from "vitest";
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { server } from "../../test/server";
import { ownerSession, renderWithProviders } from "../../test/render";
import { SettingsPage } from "./SettingsPage";
import type { RestaurantAdminDto, RestaurantUpdateRequest } from "../../api/types";

const restaurant: RestaurantAdminDto = {
  id: "t1", name: "Napoli Pizza", slug: "napoli-pizza", phone: "+902120000001", address: "Pizza Sok. 1",
  currency: "TRY", timeZone: "Europe/Istanbul", acceptsDelivery: true, acceptsPickup: true,
  deliveryFee: 30, minOrderAmount: 200,
  openingHours: [
    { day: "Monday", opensAt: "11:00:00", closesAt: "15:00:00" },
    { day: "Monday", opensAt: "18:00:00", closesAt: "23:00:00" },
    { day: "Friday", opensAt: "18:00:00", closesAt: "02:00:00" },
  ],
};

let saved: RestaurantUpdateRequest | null;
beforeEach(() => {
  saved = null;
  server.use(
    http.get("/api/restaurant/restaurant", () => HttpResponse.json(restaurant)),
    http.put("/api/restaurant/restaurant", async ({ request }) => {
      saved = await request.json() as RestaurantUpdateRequest;
      return HttpResponse.json({ ...restaurant, ...saved });
    }),
  );
});

const day = (name: string) => screen.findByTestId(`day-${name}`);
const setTime = (input: HTMLElement, value: string) => fireEvent.change(input, { target: { value } });

test("loads and saves restaurant info with hours", async () => {
  renderWithProviders(<SettingsPage />, ownerSession);
  const name = await screen.findByLabelText(/^Restoran adı/);
  expect(name).toHaveValue("Napoli Pizza");
  await userEvent.clear(name);
  await userEvent.type(name, "Napoli Pizza Moda");
  await userEvent.click(screen.getByRole("button", { name: "Bilgileri kaydet" }));
  await waitFor(() => expect(saved).not.toBeNull());
  expect(saved!.name).toBe("Napoli Pizza Moda");
  expect(saved!.timeZone).toBe("Europe/Istanbul");
  expect(saved!.openingHours).toEqual(expect.arrayContaining(restaurant.openingHours));
  expect(saved!.openingHours).toHaveLength(3);
});

test("overnight range is saved as is", async () => {
  renderWithProviders(<SettingsPage />, ownerSession);
  expect(within(await day("Friday")).getByText("ertesi gün")).toBeInTheDocument();

  const saturday = await day("Saturday");
  await userEvent.click(within(saturday).getByRole("button", { name: "Cumartesi aralık ekle" }));
  setTime(within(saturday).getByLabelText("Açılış 1"), "20:00");
  setTime(within(saturday).getByLabelText("Kapanış 1"), "01:00");
  expect(within(saturday).getByText("ertesi gün")).toBeInTheDocument();

  await userEvent.click(screen.getByRole("button", { name: "Bilgileri kaydet" }));
  await waitFor(() => expect(saved).not.toBeNull());
  expect(saved!.openingHours).toEqual(expect.arrayContaining([
    { day: "Friday", opensAt: "18:00:00", closesAt: "02:00:00" },
    { day: "Saturday", opensAt: "20:00:00", closesAt: "01:00:00" },
  ]));
});

test("equal open and close blocks saving", async () => {
  renderWithProviders(<SettingsPage />, ownerSession);
  const sunday = await day("Sunday");
  await userEvent.click(within(sunday).getByRole("button", { name: "Pazar aralık ekle" }));
  setTime(within(sunday).getByLabelText("Açılış 1"), "10:00");
  setTime(within(sunday).getByLabelText("Kapanış 1"), "10:00");
  expect(within(sunday).getByText("Açılış ve kapanış aynı olamaz.")).toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Bilgileri kaydet" })).toBeDisabled();
});

test("removing a range drops it from the save", async () => {
  renderWithProviders(<SettingsPage />, ownerSession);
  const monday = await day("Monday");
  await userEvent.click(within(monday).getByRole("button", { name: "Aralık 2 sil" }));
  await userEvent.click(screen.getByRole("button", { name: "Bilgileri kaydet" }));
  await waitFor(() => expect(saved).not.toBeNull());
  expect(saved!.openingHours.filter(h => h.day === "Monday")).toEqual([{ day: "Monday", opensAt: "11:00:00", closesAt: "15:00:00" }]);
});

test("settings that fail to load say so", async () => {
  server.use(http.get("/api/restaurant/restaurant", () => HttpResponse.json({ title: "x" }, { status: 500 })));
  renderWithProviders(<SettingsPage />, ownerSession);
  expect(await screen.findByText("Restoran bilgileri yüklenemedi. Sayfayı yenileyip tekrar deneyin.")).toBeInTheDocument();
});
