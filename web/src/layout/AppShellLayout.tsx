import { NavLink as RouterNavLink, Outlet } from "react-router";
import { AppShell, Button, Group, NavLink, Text, Title } from "@mantine/core";
import { useQuery } from "@tanstack/react-query";
import { useAuth } from "../auth/AuthContext";
import { apiFetch } from "../api/client";
import type { Role } from "../auth/session";

interface MeDto { email: string; tenantName: string | null }

const menus: Record<Role, { to: string; label: string }[]> = {
  RestaurantOwner: [
    { to: "/restaurant/orders", label: "Siparişler" },
    { to: "/restaurant/menu", label: "Menü" },
    { to: "/restaurant/settings", label: "Ayarlar" },
  ],
  Admin: [{ to: "/admin/tenants", label: "Restoranlar" }],
};

/** Top bar + side menu shared by every page after login. */
export function AppShellLayout({ role }: { role: Role }) {
  const { logout } = useAuth();
  const me = useQuery({ queryKey: ["me"], queryFn: () => apiFetch<MeDto>("/api/auth/me") });

  return (
    <AppShell header={{ height: 56 }} navbar={{ width: 200, breakpoint: "sm" }} padding="md">
      <AppShell.Header>
        <Group h="100%" px="md" justify="space-between">
          <Title order={4}>{role === "Admin" ? "Admin" : me.data?.tenantName ?? "Restoran"}</Title>
          <Group gap="sm">
            <Text size="sm" c="dimmed">{me.data?.email}</Text>
            <Button variant="subtle" size="xs" onClick={logout}>Çıkış</Button>
          </Group>
        </Group>
      </AppShell.Header>
      <AppShell.Navbar p="xs">
        {menus[role].map(item => (
          <NavLink key={item.to} component={RouterNavLink} to={item.to} label={item.label} />
        ))}
      </AppShell.Navbar>
      <AppShell.Main>
        <Outlet />
      </AppShell.Main>
    </AppShell>
  );
}
