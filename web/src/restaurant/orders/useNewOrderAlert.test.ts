import { afterEach, expect, test, vi } from "vitest";
import { act, renderHook } from "@testing-library/react";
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

afterEach(() => vi.useRealTimers());

test("highlight ends after a minute even if the list changes meanwhile", () => {
  vi.useFakeTimers();
  const { result, rerender } = renderHook(({ orders }) => useNewOrderAlert(orders, () => {}), {
    initialProps: { orders: [order("A")] as OrderDto[] | undefined },
  });
  rerender({ orders: [order("A"), order("B")] });
  expect(result.current.has("B")).toBe(true);

  act(() => vi.advanceTimersByTime(20_000));
  rerender({ orders: [order("A"), { ...order("B"), status: "Confirmed" } as OrderDto] }); // staff confirmed it
  act(() => vi.advanceTimersByTime(41_000));
  expect(result.current.has("B")).toBe(false);
});
