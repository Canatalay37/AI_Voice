import { useEffect, useRef, useState } from "react";
import type { OrderDto } from "../../api/types";

const HIGHLIGHT_MS = 60_000;

/**
 * Remembers which orders have been seen. The first list only sets the baseline (those orders were already there
 * when the page opened). After that, an id seen for the first time is reported once through onNew and stays
 * highlighted for a minute. Feed it the always-on list of active orders, not the filtered list on screen.
 */
export function useNewOrderAlert(orders: OrderDto[] | undefined, onNew: (ids: string[]) => void): Set<string> {
  const seen = useRef<Set<string> | null>(null);
  const timers = useRef(new Map<string, ReturnType<typeof setTimeout>>());
  const onNewRef = useRef(onNew);
  onNewRef.current = onNew;
  const [fresh, setFresh] = useState<Set<string>>(() => new Set());

  useEffect(() => {
    if (!orders) return;
    if (seen.current === null) {
      seen.current = new Set(orders.map(o => o.id));
      return;
    }
    const added = orders.map(o => o.id).filter(id => !seen.current!.has(id));
    if (added.length === 0) return;
    added.forEach(id => seen.current!.add(id));
    setFresh(prev => new Set([...prev, ...added]));
    onNewRef.current(added);
    // One timer per order, kept outside the effect so later list changes cannot cancel it.
    added.forEach(id => timers.current.set(id, setTimeout(() => {
      timers.current.delete(id);
      setFresh(prev => {
        const next = new Set(prev);
        next.delete(id);
        return next;
      });
    }, HIGHLIGHT_MS)));
  }, [orders]);

  useEffect(() => {
    const pending = timers.current;
    return () => pending.forEach(clearTimeout);
  }, []);

  return fresh;
}
