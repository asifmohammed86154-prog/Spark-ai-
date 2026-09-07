import { z } from "zod";

const booleanish = z
  .enum(["true", "false", "1", "0"])
  .optional()
  .transform((value) => value === "true" || value === "1");

export const gameListQuerySchema = z.object({
  q: z.string().trim().max(120).optional(),
  category: z.string().trim().max(80).optional(),
  genre: z.string().trim().max(80).optional(),
  sort: z
    .enum(["featured", "title", "price_asc", "price_desc", "release", "popular"])
    .optional()
    .default("featured"),
  featured: booleanish,
  trending: booleanish,
  free: booleanish,
  deal: booleanish,
  top: booleanish,
  page: z.coerce.number().int().min(1).optional().default(1),
  pageSize: z.coerce.number().int().min(1).max(48).optional().default(24),
});

export const gameSlugSchema = z.object({
  slug: z
    .string()
    .trim()
    .min(1)
    .max(80)
    .regex(/^[a-z0-9-]+$/i, "Invalid game slug"),
});
