import { useState } from "react";
import { Alert, Button, Group, Modal, Stack, Switch, Table, Text, Title } from "@mantine/core";
import { notifications } from "@mantine/notifications";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "../api/client";
import type { TenantSummaryDto } from "../api/types";
import { dateTime } from "../lib/format";
import { errorMessage } from "../lib/errors";
import { ConfirmDialog } from "../lib/ConfirmDialog";
import { CreateTenantForm } from "./CreateTenantForm";

/** Admin: every restaurant on the platform, adding new ones and switching them on/off. */
export function TenantsPage() {
  const queryClient = useQueryClient();
  const tenants = useQuery({ queryKey: ["tenants"], queryFn: () => apiFetch<TenantSummaryDto[]>("/api/admin/tenants") });
  const [creating, setCreating] = useState(false);
  const [deactivating, setDeactivating] = useState<TenantSummaryDto | null>(null);

  const setStatus = useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      apiFetch<TenantSummaryDto>(`/api/admin/tenants/${id}/status`, { method: "PUT", body: { isActive } }),
    onError: e => notifications.show({ color: "red", title: "Değiştirilemedi", message: errorMessage(e) }),
    onSettled: () => queryClient.invalidateQueries({ queryKey: ["tenants"] }),
  });

  const toggle = (tenant: TenantSummaryDto) => tenant.isActive
    ? setDeactivating(tenant)
    : setStatus.mutate({ id: tenant.id, isActive: true });

  return (
    <Stack>
      <Group justify="space-between">
        <Title order={2}>Restoranlar</Title>
        <Button onClick={() => setCreating(true)}>Yeni restoran</Button>
      </Group>

      {tenants.isError && <Alert color="red">Restoranlar yüklenemedi. Sayfayı yenileyip tekrar deneyin.</Alert>}
      {tenants.data?.length === 0 && <Text c="dimmed">Henüz restoran yok.</Text>}
      {tenants.data && tenants.data.length > 0 && (
        <Table striped verticalSpacing="sm">
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Restoran</Table.Th><Table.Th>Slug</Table.Th><Table.Th>Sahip</Table.Th>
              <Table.Th>Oluşturma</Table.Th><Table.Th>Durum</Table.Th>
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {tenants.data.map(t => (
              <Table.Tr key={t.id}>
                <Table.Td><Text fw={500}>{t.name}</Text></Table.Td>
                <Table.Td><Text size="sm" c="dimmed">{t.slug}</Text></Table.Td>
                <Table.Td>{t.ownerEmail ?? "—"}</Table.Td>
                <Table.Td>{dateTime(t.createdAt)}</Table.Td>
                <Table.Td>
                  <Switch aria-label={`${t.name} aktif`} label={t.isActive ? "Aktif" : "Pasif"}
                    checked={t.isActive} onChange={() => toggle(t)} />
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      )}

      <Modal opened={creating} onClose={() => setCreating(false)} title="Yeni restoran" size="lg" centered>
        <CreateTenantForm onCreated={tenant => {
          setCreating(false);
          notifications.show({ color: "green", message: `${tenant.name} oluşturuldu. Sahip ${tenant.ownerEmail} ile giriş yapabilir.` });
        }} />
      </Modal>

      <ConfirmDialog opened={deactivating !== null} onClose={() => setDeactivating(null)} title="Restoranı pasif yap"
        message={`"${deactivating?.name}" pasif olursa restoran sahibi hemen oturumdan çıkarılır ve bu restoran için yeni sipariş görüşmesi başlatılamaz. İstediğiniz zaman tekrar aktif yapabilirsiniz.`}
        confirmLabel="Evet, pasif yap" onConfirm={() => deactivating && setStatus.mutate({ id: deactivating.id, isActive: false })} />
    </Stack>
  );
}
