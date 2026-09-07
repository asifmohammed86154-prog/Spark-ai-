import type { GameSummary } from "@infinity-games/shared";
import { GameCard } from "./GameCard";
import { EmptyState } from "@/components/ui/EmptyState";

export function GameGrid({ games }: { games: GameSummary[] }) {
  if (games.length === 0) {
    return (
      <EmptyState
        title="No games matched"
        description="Try another search, genre, or category. The Infinity catalog is still growing."
        actionHref="/store"
        actionLabel="Reset store"
      />
    );
  }

  return (
    <div className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
      {games.map((game) => (
        <GameCard key={game.id} game={game} />
      ))}
    </div>
  );
}
