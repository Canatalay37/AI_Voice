import { expect, test } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { server } from "../../test/server";
import { ownerSession, renderWithProviders } from "../../test/render";
import { ChangePasswordForm } from "./ChangePasswordForm";

async function fill(current: string, next: string, repeat = next) {
  await userEvent.type(screen.getByLabelText(/^Mevcut şifre/), current);
  await userEvent.type(screen.getByLabelText(/^Yeni şifre( \*)?$/), next);
  await userEvent.type(screen.getByLabelText(/^Yeni şifre \(tekrar\)/), repeat);
  await userEvent.click(screen.getByRole("button", { name: "Şifreyi değiştir" }));
}

test("wrong current password keeps session", async () => {
  server.use(http.post("/api/auth/change-password", () => HttpResponse.json(
    { title: "Mevcut şifre hatalı.", status: 400, code: "INVALID_CURRENT_PASSWORD" }, { status: 400 })));
  renderWithProviders(<ChangePasswordForm />, ownerSession);
  await fill("yanlis-sifre", "YeniSifre456!");
  expect(await screen.findByText("Mevcut şifre hatalı.")).toBeInTheDocument();
  expect(localStorage.getItem("ra.session")).not.toBeNull();
});

test("successful change shows confirmation and clears form", async () => {
  let body: unknown = null;
  server.use(http.post("/api/auth/change-password", async ({ request }) => {
    body = await request.json();
    return new HttpResponse(null, { status: 204 });
  }));
  renderWithProviders(<ChangePasswordForm />, ownerSession);
  await fill("Owner123!", "YeniSifre456!");
  expect(await screen.findByText("Şifreniz değiştirildi.")).toBeInTheDocument();
  expect(body).toEqual({ currentPassword: "Owner123!", newPassword: "YeniSifre456!" });
  await waitFor(() => expect(screen.getByLabelText(/^Mevcut şifre/)).toHaveValue(""));
});

test("mismatched or short new password is caught before sending", async () => {
  let called = false;
  server.use(http.post("/api/auth/change-password", () => { called = true; return new HttpResponse(null, { status: 204 }); }));
  renderWithProviders(<ChangePasswordForm />, ownerSession);
  await fill("Owner123!", "YeniSifre456!", "Baska456!");
  expect(await screen.findByText("Yeni şifreler aynı değil.")).toBeInTheDocument();
  await userEvent.clear(screen.getByLabelText(/^Yeni şifre( \*)?$/));
  await userEvent.clear(screen.getByLabelText(/^Yeni şifre \(tekrar\)/));
  await userEvent.type(screen.getByLabelText(/^Yeni şifre( \*)?$/), "kisa");
  await userEvent.type(screen.getByLabelText(/^Yeni şifre \(tekrar\)/), "kisa");
  await userEvent.click(screen.getByRole("button", { name: "Şifreyi değiştir" }));
  expect(await screen.findByText("Yeni şifre en az 8 karakter olmalı.")).toBeInTheDocument();
  expect(called).toBe(false);
});
