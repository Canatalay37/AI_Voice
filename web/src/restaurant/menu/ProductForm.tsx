import { useState } from "react";
import { Alert, Button, Group, NumberInput, Stack, Switch, Textarea, TextInput } from "@mantine/core";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "../../api/client";
import type { ProductDto, ProductRequest } from "../../api/types";
import { errorMessage } from "../../lib/errors";

/** Add or edit a product's own fields. Option groups are edited separately once the product exists. */
export function ProductForm({ product, categoryId, nextSortOrder, onSaved }: {
  product: ProductDto | null; categoryId: string; nextSortOrder: number; onSaved: (saved: ProductDto) => void;
}) {
  const queryClient = useQueryClient();
  const [values, setValues] = useState<ProductRequest>(() => product
    ? { categoryId: product.categoryId, name: product.name, description: product.description,
        basePrice: product.basePrice, isAvailable: product.isAvailable, sortOrder: product.sortOrder }
    : { categoryId, name: "", description: null, basePrice: 0, isAvailable: true, sortOrder: nextSortOrder });

  const save = useMutation({
    mutationFn: (body: ProductRequest) => product
      ? apiFetch<ProductDto>(`/api/restaurant/products/${product.id}`, { method: "PUT", body })
      : apiFetch<ProductDto>("/api/restaurant/products", { method: "POST", body }),
    onSuccess: saved => {
      void queryClient.invalidateQueries({ queryKey: ["products"] });
      onSaved(saved);
    },
  });

  const set = <K extends keyof ProductRequest>(key: K, value: ProductRequest[K]) =>
    setValues(v => ({ ...v, [key]: value }));

  return (
    <form onSubmit={e => { e.preventDefault(); save.mutate(values); }}>
      <Stack>
        {save.isError && <Alert color="red">{errorMessage(save.error)}</Alert>}
        <TextInput label="Ad" required value={values.name} onChange={e => set("name", e.currentTarget.value)} />
        <Textarea label="Açıklama" value={values.description ?? ""}
          onChange={e => set("description", e.currentTarget.value || null)} />
        <Group grow>
          <NumberInput label="Taban fiyat" suffix=" ₺" decimalScale={2} min={0} decimalSeparator=","
            value={values.basePrice} onChange={v => set("basePrice", Number(v) || 0)} />
          <NumberInput label="Sıra" min={0} value={values.sortOrder} onChange={v => set("sortOrder", Number(v) || 0)} />
        </Group>
        <Switch label="Satışta" checked={values.isAvailable} onChange={e => set("isAvailable", e.currentTarget.checked)} />
        <Group justify="flex-end"><Button type="submit" loading={save.isPending}>Kaydet</Button></Group>
      </Stack>
    </form>
  );
}
