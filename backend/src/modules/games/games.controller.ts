import type { Request, Response } from "express";
import { gameListQuerySchema, gameSlugSchema } from "./games.schema.js";
import { getGameBySlug, listGames } from "./games.service.js";

export async function getGames(req: Request, res: Response) {
  const query = gameListQuerySchema.parse(req.query);
  const result = await listGames(query);
  res.json(result);
}

export async function getGame(req: Request, res: Response) {
  const { slug } = gameSlugSchema.parse(req.params);
  const result = await getGameBySlug(slug);
  res.json(result);
}
