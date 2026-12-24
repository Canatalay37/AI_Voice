import { useEffect, useRef, useState } from "react";
import type { OrderDto } from "../../api/types";

const HIGHLIGHT_MS = 60_000;

/**
 * Remembers which orders have been seen. The first list for each baselineKey (e.g. the selected filter) only
 * sets the baseline: those orders were already there, so they are not "new". After that, an id seen for the
 * first time is reported once through onNew and stays highlighted for a minute.
 */
export function useNewOrderAlert(
  orders: OrderDto[] | undefined, onNew: (ids: string[]) => void, baselineKey = "",
): Set<string> {
  const seen = useRef(new Set<string>());
  const baselineFor = useRef<string | null>(null);
  const onNewRef = useRef(onNew);
  onNewRef.current = onNew;
  const [fresh, setFresh] = useState<Set<string>>(() => new Set());

  useEffect(() => {
    if (!orders) return;
    if (baselineFor.current !== baselineKey) {
      orders.forEach(o => seen.current.add(o.id));
      baselineFor.current = baselineKey;
      return;
    }
    const added = orders.map(o => o.id).filter(id => !seen.current.has(id));
    if (added.length === 0) return;
    added.forEach(id => seen.current.add(id));
    setFresh(prev => new Set([...prev, ...added]));
    onNewRef.current(added);
    const timer = setTimeout(() => setFresh(prev => {
      const next = new Set(prev);
      added.forEach(id => next.delete(id));
      return next;
    }), HIGHLIGHT_MS);
    return () => clearTimeout(timer);
  }, [orders, baselineKey]);

  return fresh;
}
