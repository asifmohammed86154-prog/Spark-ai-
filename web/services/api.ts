import type {
  GameDetail,
  GameListQuery,
  GameSummary,
  HealthResponse,
  NamedSlug,
  Paginated,
} from "@infinity-games/shared";

export class ApiError extends Error {
  readonly status: number;
  readonly code: string;

  constructor(message: string, status: number, code = "API_ERROR") {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.code = code;
  }
}

const API_BASE = "/api";

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`${API_BASE}${path}`, {
      ...init,
      headers: {
        Accept: "application/json",
        ...(init?.headers ?? {}),
      },
      cache: "no-store",
    });
  } catch {
    throw new ApiError(
      "Unable to reach Infinity Games right now. Check your connection and try again.",
      503,
      "NETWORK_ERROR",
    );
  }

  const json = (await response.json().catch(() => null)) as
    | T
    | { error?: { message?: string; code?: string } }
    | null;

  if (!response.ok) {
    const errorBody = json as { error?: { message?: string; code?: string } } | null;
    throw new ApiError(
      errorBody?.error?.message ?? "The request could not be completed.",
      response.status,
      errorBody?.error?.code ?? "API_ERROR",
    );
  }

  return json as T;
}

function toQuery(params: GameListQuery): string {
  const search = new URLSearchParams();
  if (params.q) search.set("q", params.q);
  if (params.category) search.set("category", params.category);
  if (params.genre) search.set("genre", params.genre);
  if (params.sort) search.set("sort", params.sort);
  if (params.featured) search.set("featured", "true");
  if (params.trending) search.set("trending", "true");
  if (params.free) search.set("free", "true");
  if (params.deal) search.set("deal", "true");
  if (params.top) search.set("top", "true");
  if (params.page) search.set("page", String(params.page));
  if (params.pageSize) search.set("pageSize", String(params.pageSize));
  const value = search.toString();
  return value ? `?${value}` : "";
}

export type NamedCount = NamedSlug & { gameCount: number };

export const api = {
  getHealth: () => request<HealthResponse>("/health"),
  getGames: (params: GameListQuery = {}) =>
    request<Paginated<GameSummary>>(`/games${toQuery(params)}`),
  getGame: (slug: string) => request<{ data: GameDetail }>(`/games/${encodeURIComponent(slug)}`),
  getCategories: () => request<{ data: NamedCount[] }>("/categories"),
  getGenres: () => request<{ data: NamedCount[] }>("/genres"),
};

export const getGames = api.getGames;
export const getGame = api.getGame;
export const getCategories = api.getCategories;
export const getGenres = api.getGenres;
