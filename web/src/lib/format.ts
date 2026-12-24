const moneyFormat = new Intl.NumberFormat("tr-TR", { style: "currency", currency: "TRY" });
const dateTimeFormat = new Intl.DateTimeFormat("tr-TR", {
  day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit",
});

/** 410 → "₺410,00" */
export function money(amount: number): string {
  return moneyFormat.format(amount);
}

/** ISO time → "24.12.2026 14:05" in the browser's time zone. */
export function dateTime(iso: string): string {
  return dateTimeFormat.format(new Date(iso)).replace(",", "").replace(/\s+/, " ");
}

/** How long ago, in short Turkish: "az önce", "3 dk önce", "2 sa önce", "2 gün önce". */
export function timeAgo(iso: string, now: Date = new Date()): string {
  const minutes = Math.floor((now.getTime() - new Date(iso).getTime()) / 60_000);
  if (minutes < 1) return "az önce";
  if (minutes < 60) return `${minutes} dk önce`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `${hours} sa önce`;
  return `${Math.floor(hours / 24)} gün önce`;
}
