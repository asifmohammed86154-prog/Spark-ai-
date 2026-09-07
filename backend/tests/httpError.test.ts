import { describe, expect, it } from "vitest";
import { HttpError, sanitizeErrorMessage } from "../src/utils/httpError.js";

describe("HttpError", () => {
  it("preserves status and code", () => {
    const error = new HttpError(404, "Missing", "GAME_NOT_FOUND");
    expect(error.status).toBe(404);
    expect(error.code).toBe("GAME_NOT_FOUND");
  });
});

describe("sanitizeErrorMessage", () => {
  it("redacts connection strings", () => {
    const message = sanitizeErrorMessage(
      "Can't reach postgresql://infinity:secret@localhost:5432/infinity_games",
    );
    expect(message).not.toContain("secret");
    expect(message).toContain("[redacted]");
  });
});
