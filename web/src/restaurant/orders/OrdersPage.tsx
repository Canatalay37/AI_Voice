import { useEffect, useState } from "react";
import { Alert, Badge, Button, Card, Drawer, Group, Modal, SegmentedControl, Stack, Switch, Text, Title } from "@mantine/core";
import { notifications } from "@mantine/notifications";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch, ApiError } from "../../api/client";
import type { OrderDto, OrderStatus } from "../../api/types";
import { money, timeAgo } from "../../lib/format";
import { isFinished, nextStatuses, statusLabel } from "./orderRules";
import { useNewOrderAlert } from "./useNewOrderAlert";
import { isSoundUnlocked, loadSoundEnabled, playNewOrderSound, saveSoundEnabled, unlockSound } from "./sound";
import { OrderDetail } from "./OrderDetail";

type Filter = "active" | "today" | OrderStatus;

const statusColors: Record<OrderStatus, string> = {
  Pending: "red", Confirmed: "orange", Preparing: "yellow", Ready: "teal",
  OutForDelivery: "blue", Completed: "gray", Cancelled: "gray",
};

function todayLocal(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
}

/** Any other filter than "active": today's orders, optionally of one status. */
function filteredUrl(filter: Exclude<Filter, "active">): string {
  const params = new URLSearchParams({ date: todayLocal() });
  if (filter !== "today") params.set("status", filter);
  return `/api/restaurant/orders?${params}`;
}

/** Live order board: refreshes itself, highlights and (optionally) beeps for new orders. */
export function OrdersPage({ refreshMs = 10_000 }: { refreshMs?: number }) {
  const queryClient = useQueryClient();
  const [filter, setFilter] = useState<Filter>("active");
  const [soundOn, setSoundOn] = useState(loadSoundEnabled);
  const [soundUnlocked, setSoundUnlocked] = useState(isSoundUnlocked);

  // Sound was left on but the browser has not allowed audio yet (e.g. after a reload): the first click anywhere on
  // the page unlocks it.
  useEffect(() => {
    if (!soundOn || soundUnlocked) return;
    const onFirstClick = () => void unlockSound().then(() => setSoundUnlocked(isSoundUnlocked()));
    document.addEventListener("pointerdown", onFirstClick);
    return () => document.removeEventListener("pointerdown", onFirstClick);
  }, [soundOn, soundUnlocked]);
  const [selected, setSelected] = useState<OrderDto | null>(null);
  const [cancelling, setCancelling] = useState<OrderDto | null>(null);

  // Always-on feed of unfinished orders (any day): drives the alert whatever filter is on screen, and keeps polling
  // while the tab is in the background — the whole point is not to miss an order nobody is looking at.
  const active = useQuery({
    queryKey: ["orders", "active"],
    queryFn: () => apiFetch<OrderDto[]>("/api/restaurant/orders?active=true"),
    refetchInterval: refreshMs,
    refetchIntervalInBackground: true,
  });
  const filtered = useQuery({
    queryKey: ["orders", filter],
    queryFn: () => apiFetch<OrderDto[]>(filteredUrl(filter as Exclude<Filter, "active">)),
    enabled: filter !== "active",
    refetchInterval: refreshMs,
  });
  const orders = filter === "active" ? active : filtered;

  const fresh = useNewOrderAlert(active.data, ids => {
    const numbers = active.data?.filter(o => ids.includes(o.id)).map(o => `#${o.orderNumber}`) ?? [];
    notifications.show({ title: "Yeni sipariş", message: numbers.join(", ") || "Yeni sipariş geldi", color: "red" });
    if (soundOn) playNewOrderSound();
  });

  const changeStatus = useMutation({
    mutationFn: ({ id, status }: { id: string; status: OrderStatus }) =>
      apiFetch<OrderDto>(`/api/restaurant/orders/${id}/status`, { method: "PUT", body: { status } }),
    onError: e => notifications.show({
      color: "red", title: "Durum değiştirilemedi",
      message: e instanceof ApiError ? e.message : "Beklenmeyen bir hata oluştu.",
    }),
    onSettled: () => queryClient.invalidateQueries({ queryKey: ["orders"] }),
  });

  const toggleSound = (on: boolean) => {
    setSoundOn(on);
    saveSoundEnabled(on);
    if (on) void unlockSound().then(() => {
      setSoundUnlocked(isSoundUnlocked());
      playNewOrderSound(); // test beep
    });
  };

  const onStatusClick = (order: OrderDto, status: OrderStatus) =>
    status === "Cancelled" ? setCancelling(order) : changeStatus.mutate({ id: order.id, status });

  return (
    <Stack>
      <Group justify="space-between">
        <Title order={2}>Siparişler</Title>
        <Switch label="Sesli uyarı" checked={soundOn} onChange={e => toggleSound(e.currentTarget.checked)} />
      </Group>

      {soundOn && !soundUnlocked && (
        <Alert color="yellow">Sesli uyarının çalışması için sayfaya bir kez tıklayın (tarayıcı izni).</Alert>
      )}

      <SegmentedControl
        value={filter}
        onChange={v => setFilter(v as Filter)}
        data={[
          { value: "active", label: "Aktif" },
          { value: "today", label: "Bugün" },
          ...(["Pending", "Preparing", "Ready", "OutForDelivery", "Completed", "Cancelled"] as OrderStatus[])
            .map(s => ({ value: s, label: statusLabel(s) })),
        ]}
      />

      {orders.isError && <Text c="red">Siparişler yüklenemedi.</Text>}
      {orders.data?.length === 0 && <Text c="dimmed">Bu filtrede sipariş yok.</Text>}

      {orders.data?.map(order => {
        const isNew = fresh.has(order.id);
        const busy = changeStatus.isPending && changeStatus.variables?.id === order.id;
        return (
          <Card key={order.id} withBorder padding="md" data-testid={`order-${order.orderNumber}`}
            data-new={String(isNew)} bg={isNew ? "orange.0" : undefined}
            style={{ borderColor: isNew ? "var(--mantine-color-orange-6)" : undefined, opacity: isFinished(order.status) ? 0.6 : 1 }}>
            <Group justify="space-between" wrap="nowrap">
              <Group gap="sm" style={{ cursor: "pointer" }} onClick={() => setSelected(order)}>
                <Text fw={700} size="lg">#{order.orderNumber}</Text>
                <Badge color={statusColors[order.status]}>{statusLabel(order.status)}</Badge>
                <Text size="sm">{order.orderType === "Delivery" ? "Teslimat" : "Gel-al"}</Text>
                <Text size="sm" fw={500}>{money(order.total)}</Text>
                <Text size="sm" c="dimmed">{timeAgo(order.createdAt)}</Text>
                {isNew && <Badge color="red" variant="filled">Yeni</Badge>}
              </Group>
              <Group gap="xs">
                {nextStatuses(order.orderType, order.status).map(next => (
                  <Button key={next} size="xs" disabled={busy}
                    variant={next === "Cancelled" ? "subtle" : "filled"} color={next === "Cancelled" ? "red" : undefined}
                    onClick={() => onStatusClick(order, next)}>
                    {statusLabel(next)}
                  </Button>
                ))}
              </Group>
            </Group>
          </Card>
        );
      })}

      <Drawer opened={selected !== null} onClose={() => setSelected(null)} position="right"
        title={selected ? `Sipariş #${selected.orderNumber}` : ""}>
        {selected && <OrderDetail order={selected} />}
      </Drawer>

      <Modal opened={cancelling !== null} onClose={() => setCancelling(null)} title="Siparişi iptal et" centered>
        <Stack>
          <Text>#{cancelling?.orderNumber} numaralı siparişi iptal etmek istediğinize emin misiniz? Bu geri alınamaz.</Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setCancelling(null)}>Vazgeç</Button>
            <Button color="red" onClick={() => {
              if (cancelling) changeStatus.mutate({ id: cancelling.id, status: "Cancelled" });
              setCancelling(null);
            }}>Evet, iptal et</Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
