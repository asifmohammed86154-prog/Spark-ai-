import { Prisma } from "../../generated/prisma/client.js";
import { prisma } from "../../config/prisma.js";
import { HttpError } from "../../utils/httpError.js";

export async function listGenres() {
  try {
    const genres = await prisma.genre.findMany({
      orderBy: { name: "asc" },
      include: { _count: { select: { games: true } } },
    });
    return {
      data: genres.map((genre) => ({
        name: genre.name,
        slug: genre.slug,
        gameCount: genre._count.games,
      })),
    };
  } catch (error) {
    if (error instanceof Prisma.PrismaClientInitializationError) {
      throw new HttpError(503, "Genres are temporarily unavailable.", "DATABASE_UNAVAILABLE");
    }
    throw error;
  }
}
