import { ActionIcon, Badge, Button, Group, Stack, Text, TextInput } from "@mantine/core";
import type { DayName, OpeningHourDto } from "../../api/types";

const days: { day: DayName; label: string }[] = [
  { day: "Monday", label: "Pazartesi" }, { day: "Tuesday", label: "Salı" }, { day: "Wednesday", label: "Çarşamba" },
  { day: "Thursday", label: "Perşembe" }, { day: "Friday", label: "Cuma" }, { day: "Saturday", label: "Cumartesi" },
  { day: "Sunday", label: "Pazar" },
];

/** "HH:mm:ss" (API) ⇄ "HH:mm" (time input). */
const toInput = (t: string) => t.slice(0, 5);
const toApi = (t: string) => (t.length === 5 ? `${t}:00` : t);

/** A range whose open and close are equal means nothing (the API rejects it). */
export function hasInvalidHours(hours: OpeningHourDto[]): boolean {
  return hours.some(h => toInput(h.opensAt) === toInput(h.closesAt));
}

/**
 * Weekly hours, several ranges per day. A close time at or before the open time is valid: the range runs past
 * midnight into the next day (e.g. Friday 18:00–02:00), so it is labeled, not rejected.
 */
export function OpeningHoursEditor({ value, onChange }: {
  value: OpeningHourDto[]; onChange: (hours: OpeningHourDto[]) => void;
}) {
  const update = (target: OpeningHourDto, patch: Partial<OpeningHourDto>) =>
    onChange(value.map(h => (h === target ? { ...h, ...patch } : h)));

  return (
    <Stack gap="sm">
      {days.map(({ day, label }) => {
        const ranges = value.filter(h => h.day === day);
        return (
          <Group key={day} data-testid={`day-${day}`} align="flex-start" wrap="nowrap">
            <Text w={90} pt={6} fw={500}>{label}</Text>
            <Stack gap={6} style={{ flex: 1 }}>
              {ranges.length === 0 && <Text size="sm" c="dimmed" pt={6}>Kapalı</Text>}
              {ranges.map((range, i) => {
                const opens = toInput(range.opensAt);
                const closes = toInput(range.closesAt);
                return (
                  <Group key={i} gap="xs" wrap="nowrap">
                    <TextInput type="time" aria-label={`Açılış ${i + 1}`} value={opens}
                      onChange={e => update(range, { opensAt: toApi(e.currentTarget.value) })} />
                    <Text>–</Text>
                    <TextInput type="time" aria-label={`Kapanış ${i + 1}`} value={closes}
                      onChange={e => update(range, { closesAt: toApi(e.currentTarget.value) })} />
                    {opens === closes
                      ? <Text size="sm" c="red">Açılış ve kapanış aynı olamaz.</Text>
                      : closes < opens && <Badge variant="light">ertesi gün</Badge>}
                    <ActionIcon variant="subtle" color="red" aria-label={`Aralık ${i + 1} sil`}
                      onClick={() => onChange(value.filter(h => h !== range))}>✕</ActionIcon>
                  </Group>
                );
              })}
            </Stack>
            <Button size="xs" variant="subtle" aria-label={`${label} aralık ekle`}
              onClick={() => onChange([...value, { day, opensAt: "09:00:00", closesAt: "17:00:00" }])}>
              Aralık ekle
            </Button>
          </Group>
        );
      })}
    </Stack>
  );
}
