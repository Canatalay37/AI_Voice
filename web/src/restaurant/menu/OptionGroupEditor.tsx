import { useState } from "react";
import { ActionIcon, Alert, Button, Card, Checkbox, Group, NumberInput, Stack, Switch, Text, TextInput, Title } from "@mantine/core";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "../../api/client";
import type { OptionDto, OptionGroupDto, OptionGroupRequest, OptionRequest, ProductDto } from "../../api/types";
import { money } from "../../lib/format";
import { errorMessage } from "../../lib/errors";

type Method = "POST" | "PUT" | "DELETE";
/** Sends one change; resolves when saved, rejects (and the error is shown at the top) when the API refuses. */
type Call = (path: string, method: Method, body?: unknown) => Promise<void>;

/** Option groups (e.g. "Boy", "Ekstralar") and their options for one product: add, edit, delete. */
export function OptionGroupEditor({ product }: { product: ProductDto }) {
  const queryClient = useQueryClient();
  const [group, setGroup] = useState<OptionGroupRequest>({ name: "", isRequired: false, minSelect: 0, maxSelect: 1, sortOrder: product.optionGroups.length + 1 });

  const mutation = useMutation({
    mutationFn: ({ path, method, body }: { path: string; method: Method; body?: unknown }) => apiFetch(path, { method, body }),
    onSettled: () => queryClient.invalidateQueries({ queryKey: ["products"] }),
  });
  const call: Call = (path, method, body) => mutation.mutateAsync({ path, method, body }).then(() => undefined);
  const quiet = (p: Promise<void>) => void p.catch(() => {}); // the error is already shown by the Alert below

  const addGroup = () => quiet(call(`/api/restaurant/products/${product.id}/option-groups`, "POST", group)
    .then(() => setGroup(g => ({ ...g, name: "", sortOrder: g.sortOrder + 1 }))));

  return (
    <Stack>
      <Title order={5}>Seçenek grupları</Title>
      {mutation.isError && <Alert color="red">{errorMessage(mutation.error)}</Alert>}
      {product.optionGroups.map(g => <GroupCard key={g.id} group={g} call={call} />)}

      <Card withBorder>
        <Stack gap="xs">
          <Text fw={500}>Yeni grup</Text>
          <GroupFields value={group} onChange={setGroup} labelPrefix="" />
          <Group justify="flex-end"><Button size="xs" disabled={!group.name.trim()} onClick={addGroup}>Grup ekle</Button></Group>
        </Stack>
      </Card>
    </Stack>
  );
}

/** Name, required flag and min/max picks of a group; shared by "new group" and "edit group". */
function GroupFields({ value, onChange, labelPrefix }: {
  value: OptionGroupRequest; onChange: (v: OptionGroupRequest) => void; labelPrefix: string;
}) {
  const aria = (label: string) => (labelPrefix ? `${labelPrefix} ${label}` : undefined);
  return (
    <>
      <Group grow>
        <TextInput label="Grup adı" placeholder="ör. Boy" aria-label={aria("grup adı")} value={value.name}
          onChange={e => onChange({ ...value, name: e.currentTarget.value })} />
        <NumberInput label="En az" aria-label={aria("en az")} min={0} value={value.minSelect}
          onChange={v => onChange({ ...value, minSelect: Number(v) || 0 })} />
        <NumberInput label="En çok" aria-label={aria("en çok")} min={1} value={value.maxSelect}
          onChange={v => onChange({ ...value, maxSelect: Number(v) || 1 })} />
      </Group>
      <Checkbox label="Zorunlu (müşteri seçmeden sipariş veremez)" checked={value.isRequired}
        onChange={e => onChange({ ...value, isRequired: e.currentTarget.checked, minSelect: e.currentTarget.checked ? Math.max(1, value.minSelect) : value.minSelect })} />
    </>
  );
}

function GroupCard({ group, call }: { group: OptionGroupDto; call: Call }) {
  const [editing, setEditing] = useState<OptionGroupRequest | null>(null);
  const [option, setOption] = useState<OptionRequest>({ name: "", priceDelta: 0, isAvailable: true, sortOrder: group.options.length + 1 });
  const quiet = (p: Promise<void>) => void p.catch(() => {});

  const startEdit = () => setEditing({ name: group.name, isRequired: group.isRequired, minSelect: group.minSelect, maxSelect: group.maxSelect, sortOrder: group.sortOrder });
  const saveGroup = () => editing && quiet(call(`/api/restaurant/option-groups/${group.id}`, "PUT", editing).then(() => setEditing(null)));
  const addOption = () => quiet(call(`/api/restaurant/option-groups/${group.id}/options`, "POST", option)
    .then(() => setOption(o => ({ ...o, name: "", priceDelta: 0, sortOrder: o.sortOrder + 1 }))));

  return (
    <Card withBorder>
      {editing ? (
        <Stack gap="xs">
          <GroupFields value={editing} onChange={setEditing} labelPrefix={group.name} />
          <Group justify="flex-end" gap="xs">
            <Button size="xs" variant="default" onClick={() => setEditing(null)}>Vazgeç</Button>
            <Button size="xs" aria-label={`${group.name} grubunu kaydet`} onClick={saveGroup}>Kaydet</Button>
          </Group>
        </Stack>
      ) : (
        <Group justify="space-between">
          <Text fw={600}>
            {group.name} <Text span size="sm" c="dimmed">
              ({group.isRequired ? "zorunlu" : "isteğe bağlı"}, {group.minSelect}–{group.maxSelect} seçim)
            </Text>
          </Text>
          <Group gap={4}>
            <ActionIcon variant="subtle" aria-label={`${group.name} grubunu düzenle`} onClick={startEdit}>✎</ActionIcon>
            <ActionIcon variant="subtle" color="red" aria-label={`${group.name} grubunu sil`}
              onClick={() => quiet(call(`/api/restaurant/option-groups/${group.id}`, "DELETE"))}>✕</ActionIcon>
          </Group>
        </Group>
      )}

      <Stack gap={4} mt="xs">
        {group.options.map(o => <OptionRow key={o.id} option={o} call={call} />)}
        <Group align="flex-end" mt="xs">
          <TextInput size="xs" label="Seçenek" placeholder="ör. Büyük" value={option.name}
            onChange={e => setOption({ ...option, name: e.currentTarget.value })} />
          <NumberInput size="xs" label="Fiyat farkı" suffix=" ₺" min={0} decimalScale={2} decimalSeparator="," value={option.priceDelta}
            onChange={v => setOption({ ...option, priceDelta: Number(v) || 0 })} />
          <Button size="xs" variant="light" disabled={!option.name.trim()} onClick={addOption}>Ekle</Button>
        </Group>
      </Stack>
    </Card>
  );
}

function OptionRow({ option, call }: { option: OptionDto; call: Call }) {
  const [editing, setEditing] = useState<OptionRequest | null>(null);
  const quiet = (p: Promise<void>) => void p.catch(() => {});
  const body = (patch: Partial<OptionRequest>): OptionRequest =>
    ({ name: option.name, priceDelta: option.priceDelta, isAvailable: option.isAvailable, sortOrder: option.sortOrder, ...patch });
  const path = `/api/restaurant/options/${option.id}`;

  if (editing) {
    return (
      <Group align="flex-end" gap="xs">
        <TextInput size="xs" label="Seçenek adı" aria-label={`${option.name} adı`} value={editing.name}
          onChange={e => setEditing({ ...editing, name: e.currentTarget.value })} />
        <NumberInput size="xs" label="Fiyat farkı" aria-label={`${option.name} fiyat farkı`} suffix=" ₺" min={0}
          decimalScale={2} decimalSeparator="," value={editing.priceDelta}
          onChange={v => setEditing({ ...editing, priceDelta: Number(v) || 0 })} />
        <Button size="xs" variant="default" onClick={() => setEditing(null)}>Vazgeç</Button>
        <Button size="xs" aria-label={`${option.name} kaydet`} disabled={!editing.name.trim()}
          onClick={() => quiet(call(path, "PUT", editing).then(() => setEditing(null)))}>Kaydet</Button>
      </Group>
    );
  }

  return (
    <Group justify="space-between">
      <Text size="sm">{option.name} {option.priceDelta > 0 && <Text span c="dimmed">+{money(option.priceDelta)}</Text>}</Text>
      <Group gap="xs">
        <Switch size="xs" label="Satışta" checked={option.isAvailable} aria-label={`${option.name} satışta`}
          onChange={e => quiet(call(path, "PUT", body({ isAvailable: e.currentTarget.checked })))} />
        <ActionIcon size="sm" variant="subtle" aria-label={`${option.name} düzenle`} onClick={() => setEditing(body({}))}>✎</ActionIcon>
        <ActionIcon size="sm" variant="subtle" color="red" aria-label={`${option.name} sil`}
          onClick={() => quiet(call(path, "DELETE"))}>✕</ActionIcon>
      </Group>
    </Group>
  );
}
