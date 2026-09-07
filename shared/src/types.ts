export type PlatformName = "WINDOWS" | "MACOS" | "LINUX";

export type NamedSlug = {
  name: string;
  slug: string;
};

export type GameSummary = {
  id: string;
  slug: string;
  title: string;
  shortDescription: string;
  description?: string;
  price: number;
  originalPrice: number | null;
  currency: string;
  isFree: boolean;
  isFeatured: boolean;
  isTrending: boolean;
  isTop: boolean;
  onSale: boolean;
  releaseDate: string;
  coverImage: string | null;
  developer: NamedSlug;
  publisher: NamedSlug;
  genres: NamedSlug[];
  categories: NamedSlug[];
  platforms: PlatformName[];
};

export type GameDetail = GameSummary & {
  description: string;
  images: Array<{ url: string; alt: string | null }>;
  videos: Array<{ url: string; title: string | null }>;
  versions: Array<{ version: string; releasedAt: string }>;
};

export type Paginated<T> = {
  data: T[];
  meta: {
    total: number;
    page: number;
    pageSize: number;
  };
};

export type ApiErrorBody = {
  error: {
    message: string;
    code: string;
  };
};

export type HealthResponse = {
  status: "ok" | "degraded";
  service: "infinity-games-api";
  database: "connected" | "unavailable";
  timestamp: string;
};

export type GameListQuery = {
  q?: string;
  category?: string;
  genre?: string;
  sort?: "featured" | "title" | "price_asc" | "price_desc" | "release" | "popular";
  featured?: boolean;
  trending?: boolean;
  free?: boolean;
  deal?: boolean;
  top?: boolean;
  page?: number;
  pageSize?: number;
};
