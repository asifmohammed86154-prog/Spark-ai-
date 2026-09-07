"use client";

import { GameGrid } from "@/components/games/GameGrid";
import { EmptyState } from "@/components/ui/EmptyState";
import { ErrorState } from "@/components/ui/ErrorState";
import { GameGridSkeleton } from "@/components/ui/LoadingState";
import { SectionHeader } from "@/components/ui/SectionHeader";
import { useAsyncData } from "@/hooks/useAsyncData";
import { useVault } from "@/hooks/useVault";
import { getGames } from "@/services/api";

export default function WishlistPage() {
  const { wishlist } = useVault();
  const games = useAsyncData(() => getGames({ pageSize: 48 }), []);

  return (
    <div>
      <SectionHeader
        eyebrow="Saved signal"
        title="Wishlist"
        description="Local placeholder list — real accounts arrive in a later phase."
      />
      {games.status === "loading" ? <GameGridSkeleton /> : null}
      {games.status === "error" ? <ErrorState message={games.error} /> : null}
      {games.status === "success" ? (
        wishlist.length === 0 ? (
          <EmptyState
            title="Your wishlist is quiet"
            description="Save games from the store to keep them close. Sign-in sync is coming later."
            actionHref="/store"
            actionLabel="Browse store"
          />
        ) : (
          <GameGrid games={games.data.data.filter((game) => wishlist.includes(game.slug))} />
        )
      ) : null}
    </div>
  );
}
