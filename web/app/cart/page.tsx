"use client";

import { Button } from "@/components/ui/Button";
import { EmptyState } from "@/components/ui/EmptyState";
import { ErrorState } from "@/components/ui/ErrorState";
import { LoadingState } from "@/components/ui/LoadingState";
import { SectionHeader } from "@/components/ui/SectionHeader";
import { useAsyncData } from "@/hooks/useAsyncData";
import { useVault } from "@/hooks/useVault";
import { formatPrice } from "@/lib/format";
import { getGames } from "@/services/api";

export default function CartPage() {
  const { cart, removeFromCart } = useVault();
  const games = useAsyncData(() => getGames({ pageSize: 48 }), []);

  if (games.status === "loading") return <LoadingState label="Opening cart..." />;
  if (games.status === "error") return <ErrorState message={games.error} />;

  const items = games.data.data.filter((game) => cart.includes(game.slug));
  const total = items.reduce((sum, game) => sum + game.price, 0);

  return (
    <div>
      <SectionHeader
        eyebrow="Ready when you are"
        title="Cart"
        description="A local placeholder cart. Payments are intentionally not implemented in Phase 1."
      />
      {items.length === 0 ? (
        <EmptyState
          title="Cart is empty"
          description="Add a fictional Infinity original from the store to see it here."
          actionHref="/store"
          actionLabel="Browse store"
        />
      ) : (
        <div className="space-y-4">
          {items.map((game) => (
            <div key={game.id} className="glass-panel flex items-center justify-between gap-4 rounded-3xl p-4">
              <div>
                <p className="font-display text-xl text-white">{game.title}</p>
                <p className="text-sm text-mist/70">{formatPrice(game.price, game.currency, game.isFree)}</p>
              </div>
              <Button variant="ghost" onClick={() => removeFromCart(game.slug)}>
                Remove
              </Button>
            </div>
          ))}
          <div className="flex items-center justify-between rounded-3xl border border-white/10 px-5 py-4">
            <p className="text-mist">Estimated total</p>
            <p className="font-display text-2xl">{formatPrice(total)}</p>
          </div>
          <Button disabled variant="secondary">
            Checkout coming in a later phase
          </Button>
        </div>
      )}
    </div>
  );
}
