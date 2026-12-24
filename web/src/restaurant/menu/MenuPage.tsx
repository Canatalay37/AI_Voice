import { useState } from "react";
import { ActionIcon, Alert, Button, Divider, Grid, Group, Modal, Stack, Switch, Table, Text, Title } from "@mantine/core";
import { notifications } from "@mantine/notifications";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "../../api/client";
import type { CategoryDto, ProductDto, ProductRequest } from "../../api/types";
import { money } from "../../lib/format";
import { errorMessage } from "../../lib/errors";
import { ConfirmDialog } from "../../lib/ConfirmDialog";
import { CategoryList } from "./CategoryList";
import { ProductForm } from "./ProductForm";
import { OptionGroupEditor } from "./OptionGroupEditor";

const toRequest = (p: ProductDto, isAvailable = p.isAvailable): ProductRequest => ({
  categoryId: p.categoryId, name: p.name, description: p.description, basePrice: p.basePrice,
  isAvailable, sortOrder: p.sortOrder,
});

/** Menu management: categories on the left, the selected category's products on the right. */
export function MenuPage() {
  const queryClient = useQueryClient();
  const categories = useQuery({ queryKey: ["categories"], queryFn: () => apiFetch<CategoryDto[]>("/api/restaurant/categories") });
  const products = useQuery({ queryKey: ["products"], queryFn: () => apiFetch<ProductDto[]>("/api/restaurant/products") });
  const [chosenId, setChosenId] = useState<string | null>(null);
  const [editing, setEditing] = useState<ProductDto | "new" | null>(null);
  const [deleting, setDeleting] = useState<ProductDto | null>(null);

  const selectedId = categories.data?.some(c => c.id === chosenId) ? chosenId : categories.data?.[0]?.id ?? null;
  const shown = (products.data ?? []).filter(p => p.categoryId === selectedId);
  // While editing, show the freshest copy so new option groups appear right away.
  const editingProduct = editing && editing !== "new" ? products.data?.find(p => p.id === editing.id) ?? editing : null;

  const onError = (e: unknown) => notifications.show({ color: "red", title: "Kaydedilemedi", message: errorMessage(e) });
  const update = useMutation({
    mutationFn: (p: { id: string; body: ProductRequest }) =>
      apiFetch<ProductDto>(`/api/restaurant/products/${p.id}`, { method: "PUT", body: p.body }),
    onError, onSettled: () => queryClient.invalidateQueries({ queryKey: ["products"] }),
  });
  const remove = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/restaurant/products/${id}`, { method: "DELETE" }),
    onError, onSettled: () => queryClient.invalidateQueries({ queryKey: ["products"] }),
  });

  return (
    <Stack>
      <Title order={2}>Menü</Title>
      {(categories.isError || products.isError) && (
        <Alert color="red">Menü yüklenemedi. Sayfayı yenileyip tekrar deneyin.</Alert>
      )}
      <Grid>
        <Grid.Col span={{ base: 12, md: 4 }}>
          <CategoryList categories={categories.data ?? []} selectedId={selectedId} onSelect={setChosenId} />
        </Grid.Col>
        <Grid.Col span={{ base: 12, md: 8 }}>
          <Group justify="space-between" mb="sm">
            <Title order={4}>Ürünler</Title>
            <Button size="xs" disabled={!selectedId} onClick={() => setEditing("new")}>Ürün ekle</Button>
          </Group>
          {products.isSuccess && shown.length === 0 && <Text c="dimmed">Bu kategoride ürün yok.</Text>}
          {shown.length > 0 && (
            <Table verticalSpacing="sm">
              <Table.Tbody>
                {shown.map(p => (
                  <Table.Tr key={p.id}>
                    <Table.Td>
                      <Text fw={500}>{p.name}</Text>
                      {p.optionGroups.length > 0 && (
                        <Text size="xs" c="dimmed">{p.optionGroups.map(g => g.name).join(", ")}</Text>
                      )}
                    </Table.Td>
                    <Table.Td>{money(p.basePrice)}</Table.Td>
                    <Table.Td>
                      <Switch label="Satışta" aria-label={`${p.name} satışta`} checked={p.isAvailable}
                        onChange={e => update.mutate({ id: p.id, body: toRequest(p, e.currentTarget.checked) })} />
                    </Table.Td>
                    <Table.Td>
                      <Group gap={4} justify="flex-end">
                        <ActionIcon variant="subtle" aria-label={`${p.name} düzenle`} onClick={() => setEditing(p)}>✎</ActionIcon>
                        <ActionIcon variant="subtle" color="red" aria-label={`${p.name} sil`} onClick={() => setDeleting(p)}>✕</ActionIcon>
                      </Group>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          )}
        </Grid.Col>
      </Grid>

      <Modal opened={editing !== null} onClose={() => setEditing(null)} size="lg" centered
        title={editing === "new" ? "Yeni ürün" : `Ürünü düzenle: ${editingProduct?.name ?? ""}`}>
        {editing !== null && selectedId && (
          <Stack>
            <ProductForm key={editingProduct?.id ?? "new"} product={editingProduct} categoryId={selectedId}
              nextSortOrder={shown.length + 1}
              onSaved={saved => setEditing(editing === "new" ? saved : null)} />
            {editingProduct && (<><Divider /><OptionGroupEditor product={editingProduct} /></>)}
          </Stack>
        )}
      </Modal>

      <ConfirmDialog opened={deleting !== null} onClose={() => setDeleting(null)} title="Ürünü sil"
        message={`"${deleting?.name}" menüden kalkar; geçmiş siparişler etkilenmez.`}
        confirmLabel="Evet, sil" onConfirm={() => deleting && remove.mutate(deleting.id)} />
    </Stack>
  );
}
