import { Prisma } from "../../generated/prisma/client.js";
import { prisma } from "../../config/prisma.js";
import { HttpError } from "../../utils/httpError.js";

export async function listCategories() {
  try {
    const categories = await prisma.category.findMany({
      orderBy: { name: "asc" },
      include: { _count: { select: { games: true } } },
    });
    return {
      data: categories.map((category) => ({
        name: category.name,
        slug: category.slug,
        gameCount: category._count.games,
      })),
    };
  } catch (error) {
    if (error instanceof Prisma.PrismaClientInitializationError) {
      throw new HttpError(503, "Categories are temporarily unavailable.", "DATABASE_UNAVAILABLE");
    }
    throw error;
  }
}
