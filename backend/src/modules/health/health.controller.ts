import type { Request, Response } from "express";
import type { HealthResponse } from "@infinity-games/shared";
import { prisma } from "../../config/prisma.js";

export async function getHealth(_req: Request, res: Response) {
  let database: HealthResponse["database"] = "unavailable";

  try {
    await prisma.$queryRaw`SELECT 1`;
    database = "connected";
  } catch {
    console.error("Database health check failed");
    database = "unavailable";
  }

  const payload: HealthResponse = {
    status: database === "connected" ? "ok" : "degraded",
    service: "infinity-games-api",
    database,
    timestamp: new Date().toISOString(),
  };

  res.status(database === "connected" ? 200 : 503).json(payload);
}
