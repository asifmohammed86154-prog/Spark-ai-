import type { GameDetail, GameSummary, PlatformName } from "@infinity-games/shared";
import type {
  Category,
  Developer,
  Game,
  GameCategory,
  GameGenre,
  GameImage,
  GamePlatform,
  GameVersion,
  GameVideo,
  Genre,
  Publisher,
} from "../../generated/prisma/client.js";

type GameWithRelations = Game & {
  developer: Developer;
  publisher: Publisher;
  genres: Array<GameGenre & { genre: Genre }>;
  categories: Array<GameCategory & { category: Category }>;
  platforms: GamePlatform[];
  images?: GameImage[];
  videos?: GameVideo[];
  versions?: GameVersion[];
};

function money(value: { toString(): string } | null | undefined): number | null {
  if (value == null) return null;
  return Number(value.toString());
}

function named(entity: { name: string; slug: string }) {
  return { name: entity.name, slug: entity.slug };
}

export function toGameSummary(game: GameWithRelations): GameSummary {
  const price = money(game.price) ?? 0;
  const originalPrice = money(game.originalPrice);
  return {
    id: game.id,
    slug: game.slug,
    title: game.title,
    shortDescription: game.shortDescription,
    price,
    originalPrice,
    currency: game.currency,
    isFree: game.isFree,
    isFeatured: game.isFeatured,
    isTrending: game.isTrending,
    isTop: game.isTop,
    onSale: originalPrice != null && originalPrice > price,
    releaseDate: game.releaseDate.toISOString(),
    coverImage: game.coverImage,
    developer: named(game.developer),
    publisher: named(game.publisher),
    genres: game.genres.map((item) => named(item.genre)),
    categories: game.categories.map((item) => named(item.category)),
    platforms: game.platforms.map((item) => item.platform as PlatformName),
  };
}

export function toGameDetail(game: GameWithRelations): GameDetail {
  return {
    ...toGameSummary(game),
    description: game.description,
    images: (game.images ?? []).map((image) => ({ url: image.url, alt: image.alt })),
    videos: (game.videos ?? []).map((video) => ({ url: video.url, title: video.title })),
    versions: (game.versions ?? []).map((version) => ({
      version: version.version,
      releasedAt: version.releasedAt.toISOString(),
    })),
  };
}

export const gameInclude = {
  developer: true,
  publisher: true,
  genres: { include: { genre: true } },
  categories: { include: { category: true } },
  platforms: true,
} as const;

export const gameDetailInclude = {
  ...gameInclude,
  images: { orderBy: { sortOrder: "asc" as const } },
  videos: { orderBy: { sortOrder: "asc" as const } },
  versions: { orderBy: { releasedAt: "desc" as const } },
};
