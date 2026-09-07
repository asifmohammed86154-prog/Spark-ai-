import { describe, expect, it } from "vitest";
import { gameListQuerySchema } from "../backend/src/modules/games/games.schema.js";

describe("API contract helpers", () => {
  it("keeps catalog query defaults stable", () => {
    const parsed = gameListQuerySchema.parse({});
    expect(parsed.page).toBe(1);
    expect(parsed.sort).toBe("featured");
  });
});
