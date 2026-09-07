import { describe, expect, it } from "vitest";
import { gameListQuerySchema, gameSlugSchema } from "../src/modules/games/games.schema.js";

describe("gameListQuerySchema", () => {
  it("applies defaults and parses boolean flags", () => {
    const parsed = gameListQuerySchema.parse({ featured: "true", page: "2" });
    expect(parsed.featured).toBe(true);
    expect(parsed.page).toBe(2);
    expect(parsed.pageSize).toBe(24);
    expect(parsed.sort).toBe("featured");
  });

  it("rejects oversized page sizes", () => {
    expect(() => gameListQuerySchema.parse({ pageSize: "99" })).toThrow();
  });
});

describe("gameSlugSchema", () => {
  it("accepts fictional demo slugs", () => {
    expect(gameSlugSchema.parse({ slug: "infinity-racer" }).slug).toBe("infinity-racer");
  });

  it("rejects unsafe slugs", () => {
    expect(() => gameSlugSchema.parse({ slug: "../etc/passwd" })).toThrow();
  });
});
