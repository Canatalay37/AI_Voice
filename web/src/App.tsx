import { useState, type ReactNode } from "react";
import { Navigate, Route, Routes } from "react-router";
import { MantineProvider } from "@mantine/core";
import { Notifications } from "@mantine/notifications";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { AuthProvider, RequireRole, homeFor, useAuth } from "./auth/AuthContext";
import { LoginPage } from "./pages/LoginPage";
import { AppShellLayout } from "./layout/AppShellLayout";
import { OrdersPage } from "./restaurant/orders/OrdersPage";
import { MenuPage } from "./restaurant/menu/MenuPage";
import { SettingsPage } from "./restaurant/settings/SettingsPage";
import { TenantsPage } from "./admin/TenantsPage";
import { theme } from "./theme";

/** Everything every page needs: look and feel, server-data cache, notifications, login state. */
export function AppProviders({ children }: { children: ReactNode }) {
  const [queryClient] = useState(() => new QueryClient({
    defaultOptions: { queries: { retry: false, refetchOnWindowFocus: false } },
  }));
  return (
    <MantineProvider theme={theme}>
      <Notifications position="top-right" />
      <QueryClientProvider client={queryClient}>
        <AuthProvider>{children}</AuthProvider>
      </QueryClientProvider>
    </MantineProvider>
  );
}

function Home() {
  const { session } = useAuth();
  return <Navigate to={session ? homeFor(session.role) : "/login"} replace />;
}

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/restaurant" element={<RequireRole role="RestaurantOwner"><AppShellLayout role="RestaurantOwner" /></RequireRole>}>
        <Route path="orders" element={<OrdersPage />} />
        <Route path="menu" element={<MenuPage />} />
        <Route path="settings" element={<SettingsPage />} />
      </Route>
      <Route path="/admin" element={<RequireRole role="Admin"><AppShellLayout role="Admin" /></RequireRole>}>
        <Route path="tenants" element={<TenantsPage />} />
      </Route>
      <Route path="*" element={<Home />} />
    </Routes>
  );
}
