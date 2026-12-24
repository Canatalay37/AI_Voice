import { Divider, Group, Stack, Text } from "@mantine/core";
import type { OrderDto } from "../../api/types";
import { dateTime, money } from "../../lib/format";
import { statusLabel } from "./orderRules";

/** Everything the kitchen and the courier need about one order. Customer text is shown as plain text. */
export function OrderDetail({ order }: { order: OrderDto }) {
  return (
    <Stack gap="sm">
      <Text size="sm" c="dimmed">{dateTime(order.createdAt)} · {statusLabel(order.status)}</Text>

      <Stack gap={4}>
        {order.items.map(item => (
          <div key={item.id}>
            <Group justify="space-between" wrap="nowrap">
              <Text fw={500}>{item.quantity}× {item.productName}</Text>
              <Text>{money(item.lineTotal)}</Text>
            </Group>
            {item.options.length > 0 && (
              <Text size="sm" c="dimmed">
                {item.options.map(o => `${o.optionGroupName}: ${o.optionName}`).join(", ")}
              </Text>
            )}
            {item.note && <Text size="sm" fs="italic">Not: {item.note}</Text>}
          </div>
        ))}
      </Stack>

      <Divider />
      <Group justify="space-between"><Text size="sm">Ara toplam</Text><Text size="sm">{money(order.subtotal)}</Text></Group>
      <Group justify="space-between"><Text size="sm">Teslimat</Text><Text size="sm">{money(order.deliveryFee)}</Text></Group>
      <Group justify="space-between"><Text fw={700}>Toplam</Text><Text fw={700}>{money(order.total)}</Text></Group>

      <Divider />
      <Text fw={500}>{order.orderType === "Delivery" ? "Teslimat" : "Gel-al"}</Text>
      <Text>{order.customerName}</Text>
      <Text>{order.customerPhone}</Text>
      {order.orderType === "Delivery" && order.deliveryAddress && <Text>{order.deliveryAddress}</Text>}
      {order.customerNote && <Text fs="italic">Sipariş notu: {order.customerNote}</Text>}
    </Stack>
  );
}
