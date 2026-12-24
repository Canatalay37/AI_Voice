const turkish: Record<string, string> = { ç: "c", ğ: "g", ı: "i", İ: "i", I: "i", ö: "o", ş: "s", ü: "u", Ç: "c", Ğ: "g", Ö: "o", Ş: "s", Ü: "u" };

/** "Kebap Evi Şişli" → "kebap-evi-sisli": lowercase ASCII letters, digits and single dashes (what the API accepts). */
export function slugify(name: string): string {
  return name
    .replace(/[çğıİIöşüÇĞÖŞÜ]/g, ch => turkish[ch])
    .normalize("NFD").replace(/[\u0300-\u036f]/g, "")
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-+|-+$/g, "")
    .slice(0, 100);
}
