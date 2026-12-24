import { expect, test, vi } from "vitest";
import { renderHook } from "@testing-library/react";
import { useNewOrderAlert } from "./useNewOrderAlert";
import type { OrderDto } from "../../api/types";

const order = (id: string) => ({ id }) as OrderDto;

test("first load is not new; later unseen ids are new once", () => {
  const onNew = vi.fn();
  const { result, rerender } = renderHook(({ orders }) => useNewOrderAlert(orders, onNew), {
    initialProps: { orders: undefined as OrderDto[] | undefined },
  });

  rerender({ orders: [order("A")] });
  expect(onNew).not.toHaveBeenCalled();
  expect(result.current.has("A")).toBe(false);

  rerender({ orders: [order("A"), order("B")] });
  expect(onNew).toHaveBeenCalledTimes(1);
  expect(onNew).toHaveBeenCalledWith(["B"]);
  expect(result.current.has("B")).toBe(true);

  rerender({ orders: [order("A"), order("B")] });
  expect(onNew).toHaveBeenCalledTimes(1);
});
