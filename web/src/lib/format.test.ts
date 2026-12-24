import { expect, test } from "vitest";
import { dateTime, money, timeAgo } from "./format";

test("money uses Turkish lira format", () => {
  const text = money(410);
  expect(text).toContain("410,00");
  expect(text).toContain("₺");
  expect(money(1234.5)).toContain("1.234,50");
});

test("timeAgo in Turkish", () => {
  const now = new Date("2026-12-24T12:00:00Z");
  expect(timeAgo("2026-12-24T11:59:30Z", now)).toBe("az önce");
  expect(timeAgo("2026-12-24T11:57:00Z", now)).toBe("3 dk önce");
  expect(timeAgo("2026-12-24T09:55:00Z", now)).toBe("2 sa önce");
  expect(timeAgo("2026-12-22T12:00:00Z", now)).toBe("2 gün önce");
});

test("dateTime shows day.month.year hour:minute", () => {
  expect(dateTime("2026-12-24T11:05:00Z")).toMatch(/^24\.12\.2026 \d{2}:05$/);
});
