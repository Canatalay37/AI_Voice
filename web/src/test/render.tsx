import type { ReactElement } from "react";
import { render } from "@testing-library/react";
import { AppProviders, AppRoutes } from "../App";
import { saveSession, type Session } from "../auth/session";
import { MemoryRouter } from "react-router";

export const ownerSession: Session = {
  token: "owner-token", expiresAt: "2999-01-01T00:00:00Z", role: "RestaurantOwner", tenantId: "t-napoli",
};
export const adminSession: Session = {
  token: "admin-token", expiresAt: "2999-01-01T00:00:00Z", role: "Admin", tenantId: null,
};

/** Renders the whole app (all routes) at `route`, optionally already logged in. */
export function renderApp(route: string, session?: Session) {
  if (session) saveSession(session);
  return render(
    <MemoryRouter initialEntries={[route]}>
      <AppProviders>
        <AppRoutes />
      </AppProviders>
    </MemoryRouter>,
  );
}

/** Renders a single component inside the providers (no routes). */
export function renderWithProviders(ui: ReactElement, session?: Session) {
  if (session) saveSession(session);
  return render(
    <MemoryRouter>
      <AppProviders>{ui}</AppProviders>
    </MemoryRouter>,
  );
}
