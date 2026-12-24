import { ApiError } from "../api/client";

/** The text to show the user for a failed call: the backend's Turkish message when there is one. */
export function errorMessage(error: unknown): string {
  return error instanceof ApiError ? error.message : "Beklenmeyen bir hata oluştu.";
}
