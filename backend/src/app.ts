import cors from "cors";
import express from "express";
import helmet from "helmet";
import { env } from "./config/env.js";
import { errorHandler } from "./middleware/errorHandler.js";
import { notFound } from "./middleware/notFound.js";
import { categoriesRouter } from "./modules/categories/categories.routes.js";
import { gamesRouter } from "./modules/games/games.routes.js";
import { genresRouter } from "./modules/genres/genres.routes.js";
import { healthRouter } from "./modules/health/health.routes.js";

export function createApp() {
  const app = express();

  app.disable("x-powered-by");
  app.use(
    helmet({
      crossOriginResourcePolicy: { policy: "cross-origin" },
    }),
  );
  app.use(
    cors({
      origin: true,
      credentials: true,
    }),
  );
  app.use(express.json({ limit: "1mb" }));

  app.get("/", (_req, res) => {
    res.json({
      name: "infinity-games-api",
      version: "0.1.0",
      health: "/api/health",
    });
  });

  app.use("/api/health", healthRouter);
  app.use("/api/games", gamesRouter);
  app.use("/api/categories", categoriesRouter);
  app.use("/api/genres", genresRouter);

  app.use(notFound);
  app.use(errorHandler);

  return app;
}

export { env };
