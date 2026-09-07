import type { Request, Response } from "express";
import { listCategories } from "./categories.service.js";

export async function getCategories(_req: Request, res: Response) {
  const result = await listCategories();
  res.json(result);
}
