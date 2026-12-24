import { useState } from "react";
import { Navigate, useNavigate } from "react-router";
import { Alert, Button, Center, Paper, PasswordInput, Stack, TextInput, Title } from "@mantine/core";
import { useForm } from "@mantine/form";
import { homeFor, useAuth } from "../auth/AuthContext";
import { ApiError } from "../api/client";

export function LoginPage() {
  const { session, login } = useAuth();
  const navigate = useNavigate();
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const form = useForm({ initialValues: { email: "", password: "" } });

  if (session) return <Navigate to={homeFor(session.role)} replace />;

  const submit = form.onSubmit(async ({ email, password }) => {
    setError(null);
    setBusy(true);
    try {
      const next = await login(email, password);
      navigate(homeFor(next.role), { replace: true });
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "Sunucuya ulaşılamadı.");
    } finally {
      setBusy(false);
    }
  });

  return (
    <Center mih="100vh" bg="gray.0">
      <Paper withBorder shadow="sm" p="xl" w={380} radius="md">
        <form onSubmit={submit}>
          <Stack>
            <Title order={2}>Restoran Paneli</Title>
            {error && <Alert color="red">{error}</Alert>}
            <TextInput label="E-posta" type="email" required autoComplete="username" {...form.getInputProps("email")} />
            <PasswordInput label="Şifre" required autoComplete="current-password" {...form.getInputProps("password")} />
            <Button type="submit" loading={busy}>Giriş yap</Button>
          </Stack>
        </form>
      </Paper>
    </Center>
  );
}
