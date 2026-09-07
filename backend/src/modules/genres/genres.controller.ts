import type { Request, Response } from "express";
import { listGenres } from "./genres.service.js";

export async function getGenres(_req: Request, res: Response) {
  const result = await listGenres();
  res.json(result);
}
