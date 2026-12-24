import { useState } from "react";
import { Alert, Button, Group, PasswordInput, Stack } from "@mantine/core";
import { useMutation } from "@tanstack/react-query";
import { apiFetch } from "../../api/client";
import { errorMessage } from "../../lib/errors";

const MIN_LENGTH = 8;
const empty = { current: "", next: "", repeat: "" };

/** Change your own password. A wrong current password is an ordinary form error (the API answers 400, not 401). */
export function ChangePasswordForm() {
  const [values, setValues] = useState(empty);
  const [clientError, setClientError] = useState<string | null>(null);
  const [done, setDone] = useState(false);

  const change = useMutation({
    mutationFn: () => apiFetch("/api/auth/change-password", {
      method: "POST", body: { currentPassword: values.current, newPassword: values.next },
    }),
    onSuccess: () => { setValues(empty); setDone(true); },
  });

  const submit = (e: React.FormEvent) => {
    e.preventDefault();
    setDone(false);
    change.reset();
    if (values.next !== values.repeat) return setClientError("Yeni şifreler aynı değil.");
    if (values.next.length < MIN_LENGTH) return setClientError(`Yeni şifre en az ${MIN_LENGTH} karakter olmalı.`);
    setClientError(null);
    change.mutate();
  };

  const field = (key: keyof typeof empty) => ({
    value: values[key],
    onChange: (e: React.ChangeEvent<HTMLInputElement>) => setValues({ ...values, [key]: e.currentTarget.value }),
  });

  return (
    <form onSubmit={submit}>
      <Stack maw={360}>
        {clientError && <Alert color="red">{clientError}</Alert>}
        {change.isError && <Alert color="red">{errorMessage(change.error)}</Alert>}
        {done && <Alert color="green">Şifreniz değiştirildi.</Alert>}
        <PasswordInput label="Mevcut şifre" required autoComplete="current-password" {...field("current")} />
        <PasswordInput label="Yeni şifre" required autoComplete="new-password" {...field("next")} />
        <PasswordInput label="Yeni şifre (tekrar)" required autoComplete="new-password" {...field("repeat")} />
        <Group><Button type="submit" loading={change.isPending}>Şifreyi değiştir</Button></Group>
      </Stack>
    </form>
  );
}
