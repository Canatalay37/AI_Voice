import { useState } from "react";
import { ActionIcon, Alert, Button, Card, Checkbox, Group, NumberInput, Stack, Switch, Text, TextInput, Title } from "@mantine/core";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "../../api/client";
import type { OptionDto, OptionGroupDto, OptionGroupRequest, OptionRequest, ProductDto } from "../../api/types";
import { money } from "../../lib/format";
import { errorMessage } from "../../lib/errors";

/** Option groups (e.g. "Boy", "Ekstralar") and their options for one product. */
export function OptionGroupEditor({ product }: { product: ProductDto }) {
  const queryClient = useQueryClient();
  const refresh = () => queryClient.invalidateQueries({ queryKey: ["products"] });
  const [group, setGroup] = useState<OptionGroupRequest>({ name: "", isRequired: false, minSelect: 0, maxSelect: 1, sortOrder: product.optionGroups.length + 1 });

  const call = useMutation({
    mutationFn: ({ path, method, body }: { path: string; method: "POST" | "PUT" | "DELETE"; body?: unknown }) =>
      apiFetch(path, { method, body }),
    onSettled: refresh,
  });

  const addGroup = () => call.mutate(
    { path: `/api/restaurant/products/${product.id}/option-groups`, method: "POST", body: group },
    { onSuccess: () => setGroup(g => ({ ...g, name: "", sortOrder: g.sortOrder + 1 })) });

  return (
    <Stack>
      <Title order={5}>Seçenek grupları</Title>
      {call.isError && <Alert color="red">{errorMessage(call.error)}</Alert>}
      {product.optionGroups.map(g => (
        <GroupCard key={g.id} group={g} onCall={(path, method, body) => call.mutate({ path, method, body })} />
      ))}

      <Card withBorder>
        <Stack gap="xs">
          <Text fw={500}>Yeni grup</Text>
          <Group grow>
            <TextInput label="Grup adı" placeholder="ör. Boy" value={group.name} onChange={e => setGroup({ ...group, name: e.currentTarget.value })} />
            <NumberInput label="En az" min={0} value={group.minSelect} onChange={v => setGroup({ ...group, minSelect: Number(v) || 0 })} />
            <NumberInput label="En çok" min={1} value={group.maxSelect} onChange={v => setGroup({ ...group, maxSelect: Number(v) || 1 })} />
          </Group>
          <Checkbox label="Zorunlu (müşteri seçmeden sipariş veremez)" checked={group.isRequired}
            onChange={e => setGroup({ ...group, isRequired: e.currentTarget.checked, minSelect: e.currentTarget.checked ? Math.max(1, group.minSelect) : group.minSelect })} />
          <Group justify="flex-end"><Button size="xs" disabled={!group.name.trim()} onClick={addGroup}>Grup ekle</Button></Group>
        </Stack>
      </Card>
    </Stack>
  );
}

function GroupCard({ group, onCall }: {
  group: OptionGroupDto; onCall: (path: string, method: "POST" | "PUT" | "DELETE", body?: unknown) => void;
}) {
  const [option, setOption] = useState<OptionRequest>({ name: "", priceDelta: 0, isAvailable: true, sortOrder: group.options.length + 1 });
  const optionBody = (o: OptionDto, isAvailable: boolean): OptionRequest =>
    ({ name: o.name, priceDelta: o.priceDelta, isAvailable, sortOrder: o.sortOrder });

  return (
    <Card withBorder>
      <Group justify="space-between">
        <Text fw={600}>
          {group.name} <Text span size="sm" c="dimmed">
            ({group.isRequired ? "zorunlu" : "isteğe bağlı"}, {group.minSelect}–{group.maxSelect} seçim)
          </Text>
        </Text>
        <ActionIcon variant="subtle" color="red" aria-label={`${group.name} grubunu sil`}
          onClick={() => onCall(`/api/restaurant/option-groups/${group.id}`, "DELETE")}>✕</ActionIcon>
      </Group>
      <Stack gap={4} mt="xs">
        {group.options.map(o => (
          <Group key={o.id} justify="space-between">
            <Text size="sm">{o.name} {o.priceDelta > 0 && <Text span c="dimmed">+{money(o.priceDelta)}</Text>}</Text>
            <Group gap="xs">
              <Switch size="xs" label="Satışta" checked={o.isAvailable} aria-label={`${o.name} satışta`}
                onChange={e => onCall(`/api/restaurant/options/${o.id}`, "PUT", optionBody(o, e.currentTarget.checked))} />
              <ActionIcon size="sm" variant="subtle" color="red" aria-label={`${o.name} sil`}
                onClick={() => onCall(`/api/restaurant/options/${o.id}`, "DELETE")}>✕</ActionIcon>
            </Group>
          </Group>
        ))}
        <Group align="flex-end" mt="xs">
          <TextInput size="xs" label="Seçenek" placeholder="ör. Büyük" value={option.name}
            onChange={e => setOption({ ...option, name: e.currentTarget.value })} />
          <NumberInput size="xs" label="Fiyat farkı" suffix=" ₺" min={0} decimalScale={2} decimalSeparator="," value={option.priceDelta}
            onChange={v => setOption({ ...option, priceDelta: Number(v) || 0 })} />
          <Button size="xs" variant="light" disabled={!option.name.trim()} onClick={() => {
            onCall(`/api/restaurant/option-groups/${group.id}/options`, "POST", option);
            setOption({ ...option, name: "", priceDelta: 0, sortOrder: option.sortOrder + 1 });
          }}>Ekle</Button>
        </Group>
      </Stack>
    </Card>
  );
}
