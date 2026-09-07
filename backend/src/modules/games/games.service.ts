import { Prisma } from "../../generated/prisma/client.js";
import { prisma } from "../../config/prisma.js";
import { HttpError } from "../../utils/httpError.js";
import { gameDetailInclude, gameInclude, toGameDetail, toGameSummary } from "./games.mapper.js";
import type { gameListQuerySchema } from "./games.schema.js";
import type { z } from "zod";

type ListQuery = z.infer<typeof gameListQuerySchema>;

function isDatabaseUnavailable(error: unknown): boolean {
  if (error instanceof Prisma.PrismaClientInitializationError) return true;
  if (error instanceof Prisma.PrismaClientKnownRequestError) {
    return error.code === "P1001" || error.code === "P1017";
  }
  const message = error instanceof Error ? error.message : "";
  return /can't reach database|connection refused|econnrefused/i.test(message);
}

export async function listGames(query: ListQuery) {
  const where: Prisma.GameWhereInput = {
    status: "PUBLISHED",
  };

  if (query.q) {
    where.OR = [
      { title: { contains: query.q, mode: "insensitive" } },
      { shortDescription: { contains: query.q, mode: "insensitive" } },
      { description: { contains: query.q, mode: "insensitive" } },
    ];
  }
  if (query.featured) where.isFeatured = true;
  if (query.trending) where.isTrending = true;
  if (query.top) where.isTop = true;
  if (query.free) where.isFree = true;
  if (query.deal) {
    where.originalPrice = { not: null };
    where.isFree = false;
  }
  if (query.genre) {
    where.genres = { some: { genre: { slug: query.genre } } };
  }
  if (query.category) {
    where.categories = { some: { category: { slug: query.category } } };
  }

  const orderBy: Prisma.GameOrderByWithRelationInput[] = (() => {
    switch (query.sort) {
      case "title":
        return [{ title: "asc" }];
      case "price_asc":
        return [{ price: "asc" }, { title: "asc" }];
      case "price_desc":
        return [{ price: "desc" }, { title: "asc" }];
      case "release":
        return [{ releaseDate: "desc" }];
      case "popular":
        return [{ isTop: "desc" }, { isTrending: "desc" }, { title: "asc" }];
      default:
        return [{ isFeatured: "desc" }, { isTrending: "desc" }, { releaseDate: "desc" }];
    }
  })();

  try {
    const [total, games] = await Promise.all([
      prisma.game.count({ where }),
      prisma.game.findMany({
        where,
        include: gameInclude,
        orderBy,
        skip: (query.page - 1) * query.pageSize,
        take: query.pageSize,
      }),
    ]);

    return {
      data: games.map(toGameSummary),
      meta: {
        total,
        page: query.page,
        pageSize: query.pageSize,
      },
    };
  } catch (error) {
    if (isDatabaseUnavailable(error)) {
      throw new HttpError(503, "The game catalog is temporarily unavailable.", "DATABASE_UNAVAILABLE");
    }
    throw error;
  }
}

export async function getGameBySlug(slug: string) {
  try {
    const game = await prisma.game.findFirst({
      where: { slug, status: "PUBLISHED" },
      include: gameDetailInclude,
    });

    if (!game) {
      throw new HttpError(404, "That game could not be found.", "GAME_NOT_FOUND");
    }

    return { data: toGameDetail(game) };
  } catch (error) {
    if (error instanceof HttpError) throw error;
    if (isDatabaseUnavailable(error)) {
      throw new HttpError(503, "The game catalog is temporarily unavailable.", "DATABASE_UNAVAILABLE");
    }
    throw error;
  }
}
