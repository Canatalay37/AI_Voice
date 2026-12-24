import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { server } from "../../test/server";
import { ownerSession, renderWithProviders } from "../../test/render";
import { OrdersPage } from "./OrdersPage";
import { resetSoundForTests } from "./sound";

/** A browser audio context that starts suspended, as it does after a page reload with no click yet. */
class FakeAudioContext {
  static instances: FakeAudioContext[] = [];
  state: "suspended" | "running" = "suspended";
  currentTime = 0;
  destination = {};
  resume = vi.fn(async () => { this.state = "running"; });
  close = vi.fn(async () => {});
  constructor() { FakeAudioContext.instances.push(this); }
  createOscillator() { return { frequency: {}, connect: (n: unknown) => n, start: () => {}, stop: () => {} }; }
  createGain() { return { gain: { setValueAtTime: () => {}, exponentialRampToValueAtTime: () => {} }, connect: (n: unknown) => n }; }
}

beforeEach(() => {
  FakeAudioContext.instances = [];
  vi.stubGlobal("AudioContext", FakeAudioContext);
  resetSoundForTests();
  server.use(http.get("/api/restaurant/orders", () => HttpResponse.json([])));
});
afterEach(() => vi.unstubAllGlobals());

test("sound on after reload asks for one click and unlocks audio on it", async () => {
  localStorage.setItem("ra.sound", "on");
  renderWithProviders(<OrdersPage />, ownerSession);
  expect(await screen.findByText(/Sesli uyarının çalışması için sayfaya bir kez tıklayın/)).toBeInTheDocument();

  await userEvent.click(screen.getByRole("heading", { name: "Siparişler" }));
  await waitFor(() => expect(FakeAudioContext.instances[0]?.resume).toHaveBeenCalled());
  await waitFor(() => expect(screen.queryByText(/sayfaya bir kez tıklayın/)).not.toBeInTheDocument());
});

test("no click hint when sound is off", async () => {
  renderWithProviders(<OrdersPage />, ownerSession);
  expect(await screen.findByRole("heading", { name: "Siparişler" })).toBeInTheDocument();
  expect(screen.queryByText(/sayfaya bir kez tıklayın/)).not.toBeInTheDocument();
});
