import request from "supertest";
import { describe, expect, it } from "vitest";
import { createApp } from "../src/app.js";

describe("GET /api/health", () => {
  it("returns the Infinity Games service payload", async () => {
    const app = createApp();
    const response = await request(app).get("/api/health");

    expect([200, 503]).toContain(response.status);
    expect(response.body.service).toBe("infinity-games-api");
    expect(["ok", "degraded"]).toContain(response.body.status);
    expect(["connected", "unavailable"]).toContain(response.body.database);
  });
});
