import type { NextFunction, Request, Response } from "express";
import { ZodError } from "zod";
import { HttpError, sanitizeErrorMessage } from "../utils/httpError.js";

export function errorHandler(err: unknown, _req: Request, res: Response, _next: NextFunction) {
  if (err instanceof ZodError) {
    res.status(400).json({
      error: {
        message: "Invalid request parameters.",
        code: "VALIDATION_ERROR",
        details: err.flatten(),
      },
    });
    return;
  }

  if (err instanceof HttpError) {
    res.status(err.status).json({
      error: {
        message: sanitizeErrorMessage(err.message),
        code: err.code,
      },
    });
    return;
  }

  const raw = err instanceof Error ? err.message : "Unknown error";
  console.error("Unhandled API error:", sanitizeErrorMessage(raw));

  res.status(500).json({
    error: {
      message: "Something went wrong. Please try again.",
      code: "INTERNAL_ERROR",
    },
  });
}
