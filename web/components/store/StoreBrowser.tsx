"use client";

import { useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { GameGrid } from "@/components/games/GameGrid";
import { ErrorState } from "@/components/ui/ErrorState";
import { GameGridSkeleton } from "@/components/ui/LoadingState";
import { SearchBar } from "@/components/ui/SearchBar";
import { SectionHeader } from "@/components/ui/SectionHeader";
import { useAsyncData } from "@/hooks/useAsyncData";
import { cn } from "@/lib/cn";
import { getCategories, getGames, getGenres } from "@/services/api";
import type { GameListQuery } from "@infinity-games/shared";

const sorts: Array<{ id: NonNullable<GameListQuery["sort"]>; label: string }> = [
  { id: "featured", label: "Featured" },
  { id: "release", label: "Newest" },
  { id: "popular", label: "Top" },
  { id: "price_asc", label: "Price: Low" },
  { id: "price_desc", label: "Price: High" },
  { id: "title", label: "Title" },
];

export function StoreBrowser({
  title = "Store",
  eyebrow = "Catalog",
  description = "Search, filter, and sort the Infinity Games catalog.",
  initialQuery = {},
}: {
  title?: string;
  eyebrow?: string;
  description?: string;
  initialQuery?: GameListQuery;
}) {
  const router = useRouter();
  const [genre, setGenre] = useState(initialQuery.genre ?? "");
  const [category, setCategory] = useState(initialQuery.category ?? "");
  const [sort, setSort] = useState<NonNullable<GameListQuery["sort"]>>(initialQuery.sort ?? "featured");
  const [freeOnly, setFreeOnly] = useState(Boolean(initialQuery.free));
  const [dealsOnly, setDealsOnly] = useState(Boolean(initialQuery.deal));

  const query = useMemo<GameListQuery>(
    () => ({
      ...initialQuery,
      q: initialQuery.q,
      genre: genre || undefined,
      category: category || undefined,
      sort,
      free: freeOnly || initialQuery.free || undefined,
      deal: dealsOnly || initialQuery.deal || undefined,
      pageSize: 24,
    }),
    [initialQuery, genre, category, sort, freeOnly, dealsOnly],
  );

  const games = useAsyncData(() => getGames(query), [JSON.stringify(query)]);
  const categories = useAsyncData(() => getCategories(), []);
  const genres = useAsyncData(() => getGenres(), []);

  return (
    <div className="space-y-8">
      <SectionHeader eyebrow={eyebrow} title={title} description={description} />
      <div className="grid gap-4 lg:grid-cols-[220px_1fr]">
        <aside className="glass-panel h-fit space-y-5 rounded-3xl p-5">
          <SearchBar defaultValue={initialQuery.q ?? ""} />
          <div>
            <p className="mb-2 text-xs uppercase tracking-[0.22em] text-aurora-teal">Categories</p>
            <div className="flex flex-wrap gap-2">
              <FilterChip active={!category} onClick={() => setCategory("")} label="All" />
              {(categories.data?.data ?? []).map((item) => (
                <FilterChip
                  key={item.slug}
                  active={category === item.slug}
                  onClick={() => setCategory(item.slug)}
                  label={item.name}
                />
              ))}
            </div>
          </div>
          <div>
            <p className="mb-2 text-xs uppercase tracking-[0.22em] text-aurora-teal">Genres</p>
            <div className="flex flex-wrap gap-2">
              <FilterChip active={!genre} onClick={() => setGenre("")} label="All" />
              {(genres.data?.data ?? []).map((item) => (
                <FilterChip
                  key={item.slug}
                  active={genre === item.slug}
                  onClick={() => setGenre(item.slug)}
                  label={item.name}
                />
              ))}
            </div>
          </div>
          <label className="flex items-center gap-2 text-sm text-mist">
            <input type="checkbox" checked={freeOnly} onChange={(event) => setFreeOnly(event.target.checked)} />
            Free only
          </label>
          <label className="flex items-center gap-2 text-sm text-mist">
            <input type="checkbox" checked={dealsOnly} onChange={(event) => setDealsOnly(event.target.checked)} />
            On sale
          </label>
        </aside>

        <div className="space-y-5">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <p className="text-sm text-mist/70">
              {games.status === "success" ? `${games.data.meta.total} titles` : "Scanning catalog..."}
            </p>
            <div className="flex flex-wrap gap-2">
              {sorts.map((item) => (
                <FilterChip
                  key={item.id}
                  active={sort === item.id}
                  onClick={() => {
                    setSort(item.id);
                    router.replace(`?sort=${item.id}`, { scroll: false });
                  }}
                  label={item.label}
                />
              ))}
            </div>
          </div>
          {games.status === "loading" ? <GameGridSkeleton count={8} /> : null}
          {games.status === "error" ? <ErrorState message={games.error} /> : null}
          {games.status === "success" ? <GameGrid games={games.data.data} /> : null}
        </div>
      </div>
    </div>
  );
}

function FilterChip({
  label,
  active,
  onClick,
}: {
  label: string;
  active: boolean;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      onClick={onClick}
      className={cn(
        "rounded-full border px-3 py-1.5 text-xs",
        active
          ? "border-aurora-teal/50 bg-aurora-teal/15 text-white"
          : "border-white/10 text-mist hover:border-white/30",
      )}
    >
      {label}
    </button>
  );
}
