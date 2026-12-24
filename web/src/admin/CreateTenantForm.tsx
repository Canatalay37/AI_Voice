import { useState } from "react";
import { Alert, Button, Group, NumberInput, PasswordInput, Stack, Switch, TextInput } from "@mantine/core";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "../api/client";
import type { CreateTenantRequest, TenantSummaryDto } from "../api/types";
import { errorMessage } from "../lib/errors";
import { slugify } from "./slugify";

const initial: CreateTenantRequest = {
  name: "", slug: "", phone: null, address: null, acceptsDelivery: true, acceptsPickup: true,
  deliveryFee: 0, minOrderAmount: 0, ownerEmail: "", ownerPassword: "",
};

/** New restaurant together with its owner's account. The owner logs in with the temporary password and changes it. */
export function CreateTenantForm({ onCreated }: { onCreated: (tenant: TenantSummaryDto) => void }) {
  const queryClient = useQueryClient();
  const [values, setValues] = useState(initial);
  const [slugTouched, setSlugTouched] = useState(false);

  const create = useMutation({
    mutationFn: (body: CreateTenantRequest) => apiFetch<TenantSummaryDto>("/api/admin/tenants", { method: "POST", body }),
    onSuccess: tenant => {
      void queryClient.invalidateQueries({ queryKey: ["tenants"] });
      onCreated(tenant);
    },
  });

  const set = <K extends keyof CreateTenantRequest>(key: K, value: CreateTenantRequest[K]) =>
    setValues(v => ({ ...v, [key]: value }));

  return (
    <form onSubmit={e => { e.preventDefault(); create.mutate(values); }}>
      <Stack>
        {create.isError && <Alert color="red">{errorMessage(create.error)}</Alert>}
        <TextInput label="Restoran adı" required value={values.name} onChange={e => {
          const name = e.currentTarget.value;
          setValues(v => ({ ...v, name, slug: slugTouched ? v.slug : slugify(name) }));
        }} />
        <TextInput label="Slug" description="Adres ve kayıtlarda kullanılan kısa ad (küçük harf, rakam, tire)" required
          value={values.slug} onChange={e => { setSlugTouched(true); set("slug", e.currentTarget.value); }} />
        <Group grow>
          <TextInput label="Telefon" value={values.phone ?? ""} onChange={e => set("phone", e.currentTarget.value || null)} />
          <TextInput label="Adres" value={values.address ?? ""} onChange={e => set("address", e.currentTarget.value || null)} />
        </Group>
        <Group>
          <Switch label="Teslimat" checked={values.acceptsDelivery} onChange={e => set("acceptsDelivery", e.currentTarget.checked)} />
          <Switch label="Gel-al" checked={values.acceptsPickup} onChange={e => set("acceptsPickup", e.currentTarget.checked)} />
        </Group>
        <Group grow>
          <NumberInput label="Teslimat ücreti" suffix=" ₺" min={0} decimalScale={2} decimalSeparator=","
            value={values.deliveryFee} onChange={v => set("deliveryFee", Number(v) || 0)} />
          <NumberInput label="Minimum tutar" suffix=" ₺" min={0} decimalScale={2} decimalSeparator=","
            value={values.minOrderAmount} onChange={v => set("minOrderAmount", Number(v) || 0)} />
        </Group>
        <TextInput label="Sahip e-postası" type="email" required value={values.ownerEmail}
          onChange={e => set("ownerEmail", e.currentTarget.value)} />
        <PasswordInput label="Geçici şifre" description="En az 8 karakter; sahip ilk girişte değiştirmeli" required
          value={values.ownerPassword} onChange={e => set("ownerPassword", e.currentTarget.value)} />
        <Group justify="flex-end"><Button type="submit" loading={create.isPending}>Oluştur</Button></Group>
      </Stack>
    </form>
  );
}
