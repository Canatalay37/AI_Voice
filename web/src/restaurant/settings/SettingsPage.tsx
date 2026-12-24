import { useEffect, useState } from "react";
import { Alert, Button, Card, Group, NumberInput, Stack, Switch, Text, TextInput, Title } from "@mantine/core";
import { notifications } from "@mantine/notifications";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "../../api/client";
import type { RestaurantAdminDto, RestaurantUpdateRequest } from "../../api/types";
import { errorMessage } from "../../lib/errors";
import { hasInvalidHours, OpeningHoursEditor } from "./OpeningHoursEditor";
import { ChangePasswordForm } from "./ChangePasswordForm";

const toRequest = (r: RestaurantAdminDto): RestaurantUpdateRequest => ({
  name: r.name, phone: r.phone, address: r.address, timeZone: r.timeZone, acceptsDelivery: r.acceptsDelivery,
  acceptsPickup: r.acceptsPickup, deliveryFee: r.deliveryFee, minOrderAmount: r.minOrderAmount,
  openingHours: r.openingHours,
});

/** The restaurant's own details, opening hours and the owner's password. */
export function SettingsPage() {
  const queryClient = useQueryClient();
  const restaurant = useQuery({
    queryKey: ["restaurant"], queryFn: () => apiFetch<RestaurantAdminDto>("/api/restaurant/restaurant"),
  });
  const [form, setForm] = useState<RestaurantUpdateRequest | null>(null);
  useEffect(() => { if (restaurant.data) setForm(toRequest(restaurant.data)); }, [restaurant.data]);

  const save = useMutation({
    mutationFn: (body: RestaurantUpdateRequest) =>
      apiFetch<RestaurantAdminDto>("/api/restaurant/restaurant", { method: "PUT", body }),
    onSuccess: saved => {
      queryClient.setQueryData(["restaurant"], saved);
      void queryClient.invalidateQueries({ queryKey: ["me"] });
      notifications.show({ color: "green", message: "Bilgiler kaydedildi." });
    },
  });

  if (!form) return (
    <Stack>
      <Title order={2}>Ayarlar</Title>
      {restaurant.isError && (
        <Alert color="red">Restoran bilgileri yüklenemedi. Sayfayı yenileyip tekrar deneyin.</Alert>
      )}
    </Stack>
  );
  const set = <K extends keyof RestaurantUpdateRequest>(key: K, value: RestaurantUpdateRequest[K]) =>
    setForm({ ...form, [key]: value });

  return (
    <Stack>
      <Title order={2}>Ayarlar</Title>
      <Card withBorder>
        <form onSubmit={e => { e.preventDefault(); save.mutate(form); }}>
          <Stack>
            <Title order={4}>Restoran bilgileri</Title>
            {save.isError && <Alert color="red">{errorMessage(save.error)}</Alert>}
            <TextInput label="Restoran adı" required value={form.name} onChange={e => set("name", e.currentTarget.value)} />
            <Group grow>
              <TextInput label="Telefon" value={form.phone ?? ""} onChange={e => set("phone", e.currentTarget.value || null)} />
              <TextInput label="Adres" value={form.address ?? ""} onChange={e => set("address", e.currentTarget.value || null)} />
            </Group>
            <Group>
              <Switch label="Teslimat yapıyoruz" checked={form.acceptsDelivery}
                onChange={e => set("acceptsDelivery", e.currentTarget.checked)} />
              <Switch label="Gel-al kabul ediyoruz" checked={form.acceptsPickup}
                onChange={e => set("acceptsPickup", e.currentTarget.checked)} />
            </Group>
            <Group grow>
              <NumberInput label="Teslimat ücreti" suffix=" ₺" min={0} decimalScale={2} decimalSeparator=","
                value={form.deliveryFee} onChange={v => set("deliveryFee", Number(v) || 0)} />
              <NumberInput label="Minimum sipariş tutarı (teslimat)" suffix=" ₺" min={0} decimalScale={2} decimalSeparator=","
                value={form.minOrderAmount} onChange={v => set("minOrderAmount", Number(v) || 0)} />
            </Group>
            <Text size="sm" c="dimmed">Saat dilimi: {form.timeZone}</Text>

            <Title order={4} mt="md">Çalışma saatleri</Title>
            <OpeningHoursEditor value={form.openingHours} onChange={hours => set("openingHours", hours)} />

            <Group justify="flex-end">
              <Button type="submit" loading={save.isPending} disabled={hasInvalidHours(form.openingHours)}>
                Bilgileri kaydet
              </Button>
            </Group>
          </Stack>
        </form>
      </Card>

      <Card withBorder>
        <Stack>
          <Title order={4}>Şifre değiştir</Title>
          <ChangePasswordForm />
        </Stack>
      </Card>
    </Stack>
  );
}
