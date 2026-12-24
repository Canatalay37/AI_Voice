import { expect, test } from "vitest";
import { nextStatuses, statusLabel } from "./orderRules";
import type { OrderStatus, OrderType } from "../../api/types";

test.each<[OrderType, OrderStatus, OrderStatus[]]>([
  ["Delivery", "Pending", ["Confirmed", "Cancelled"]],
  ["Delivery", "Confirmed", ["Preparing", "Cancelled"]],
  ["Delivery", "Preparing", ["Ready", "Cancelled"]],
  ["Delivery", "Ready", ["OutForDelivery", "Cancelled"]],
  ["Delivery", "OutForDelivery", ["Completed", "Cancelled"]],
  ["Pickup", "Ready", ["Completed", "Cancelled"]],
  ["Delivery", "Completed", []],
  ["Pickup", "Cancelled", []],
])("next statuses %s %s", (type, status, expected) => {
  expect(nextStatuses(type, status)).toEqual(expected);
});

test("labels are Turkish", () => {
  expect(statusLabel("OutForDelivery")).toBe("Yolda");
  expect(statusLabel("Pending")).toBe("Bekliyor");
});
