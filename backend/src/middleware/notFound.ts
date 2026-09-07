import type { Request, Response } from "express";

export function notFound(_req: Request, res: Response) {
  res.status(404).json({
    error: {
      message: "The requested resource was not found.",
      code: "NOT_FOUND",
    },
  });
}
