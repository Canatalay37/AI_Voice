import { useState } from "react";
import { ActionIcon, Alert, Button, Group, Modal, NavLink, Stack, TextInput, Title } from "@mantine/core";
import { notifications } from "@mantine/notifications";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "../../api/client";
import type { CategoryDto, CategoryRequest } from "../../api/types";
import { ConfirmDialog } from "../../lib/ConfirmDialog";
import { errorMessage } from "../../lib/errors";

/** Left column of the menu page: pick, add, rename or delete a category. */
export function CategoryList({ categories, selectedId, onSelect }: {
  categories: CategoryDto[]; selectedId: string | null; onSelect: (id: string) => void;
}) {
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState<CategoryDto | "new" | null>(null);
  const [name, setName] = useState("");
  const [deleting, setDeleting] = useState<CategoryDto | null>(null);

  const save = useMutation({
    mutationFn: (body: CategoryRequest) => editing && editing !== "new"
      ? apiFetch<CategoryDto>(`/api/restaurant/categories/${editing.id}`, { method: "PUT", body })
      : apiFetch<CategoryDto>("/api/restaurant/categories", { method: "POST", body }),
    onSuccess: created => {
      void queryClient.invalidateQueries({ queryKey: ["categories"] });
      if (editing === "new") onSelect(created.id);
      setEditing(null);
    },
  });

  const remove = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/restaurant/categories/${id}`, { method: "DELETE" }),
    onError: e => notifications.show({ color: "red", title: "Silinemedi", message: errorMessage(e) }),
    onSettled: () => queryClient.invalidateQueries({ queryKey: ["categories"] }),
  });

  const open = (target: CategoryDto | "new") => {
    save.reset();
    setName(target === "new" ? "" : target.name);
    setEditing(target);
  };

  return (
    <Stack gap="xs">
      <Group justify="space-between">
        <Title order={4}>Kategoriler</Title>
        <Button size="xs" variant="light" onClick={() => open("new")}>Kategori ekle</Button>
      </Group>
      {categories.map(c => (
        <Group key={c.id} gap={4} wrap="nowrap">
          <NavLink style={{ flex: 1 }} label={c.name} active={c.id === selectedId} onClick={() => onSelect(c.id)} />
          <ActionIcon variant="subtle" aria-label={`${c.name} düzenle`} onClick={() => open(c)}>✎</ActionIcon>
          <ActionIcon variant="subtle" color="red" aria-label={`${c.name} sil`} onClick={() => setDeleting(c)}>✕</ActionIcon>
        </Group>
      ))}

      <Modal opened={editing !== null} onClose={() => setEditing(null)} centered
        title={editing === "new" ? "Yeni kategori" : "Kategoriyi düzenle"}>
        <form onSubmit={e => {
          e.preventDefault();
          const sortOrder = editing && editing !== "new" ? editing.sortOrder : categories.length + 1;
          save.mutate({ name, sortOrder });
        }}>
          <Stack>
            {save.isError && <Alert color="red">{errorMessage(save.error)}</Alert>}
            <TextInput label="Ad" required value={name} onChange={e => setName(e.currentTarget.value)} />
            <Group justify="flex-end"><Button type="submit" loading={save.isPending}>Kaydet</Button></Group>
          </Stack>
        </form>
      </Modal>

      <ConfirmDialog opened={deleting !== null} onClose={() => setDeleting(null)} title="Kategoriyi sil"
        message={`"${deleting?.name}" kategorisi menüden kalkar; içindeki ürünler müşteriye gösterilmez. Geçmiş siparişler etkilenmez.`}
        confirmLabel="Evet, sil" onConfirm={() => deleting && remove.mutate(deleting.id)} />
    </Stack>
  );
}
