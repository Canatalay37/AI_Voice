import type { OrderStatus, OrderType } from "../../api/types";

const labels: Record<OrderStatus, string> = {
  Pending: "Bekliyor",
  Confirmed: "Onaylandı",
  Preparing: "Hazırlanıyor",
  Ready: "Hazır",
  OutForDelivery: "Yolda",
  Completed: "Tamamlandı",
  Cancelled: "İptal",
};

export function statusLabel(status: OrderStatus): string {
  return labels[status];
}

export function isFinished(status: OrderStatus): boolean {
  return status === "Completed" || status === "Cancelled";
}

/**
 * The buttons shown on an order: the single next step, plus cancel while unfinished.
 * Mirrors the API rule (forward only; "on the way" only for delivery). The API may allow skipping steps,
 * but the panel offers one step at a time so staff follow the kitchen flow.
 */
export function nextStatuses(type: OrderType, status: OrderStatus): OrderStatus[] {
  if (isFinished(status)) return [];
  const flow: OrderStatus[] = type === "Delivery"
    ? ["Pending", "Confirmed", "Preparing", "Ready", "OutForDelivery", "Completed"]
    : ["Pending", "Confirmed", "Preparing", "Ready", "Completed"];
  const next = flow[flow.indexOf(status) + 1];
  return next ? [next, "Cancelled"] : ["Cancelled"];
}
