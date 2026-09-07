"use client";

import { useParams } from "next/navigation";
import { Button } from "@/components/ui/Button";
import { EmptyState } from "@/components/ui/EmptyState";
import { ErrorState } from "@/components/ui/ErrorState";
import { LoadingState } from "@/components/ui/LoadingState";
import { useAsyncData } from "@/hooks/useAsyncData";
import { useToast } from "@/components/ui/Toast";
import { useVault } from "@/hooks/useVault";
import { formatDate, formatPrice } from "@/lib/format";
import { getGame } from "@/services/api";

export default function GameDetailPage() {
  const params = useParams<{ slug: string }>();
  const slug = params.slug;
  const toast = useToast();
  const vault = useVault();
  const state = useAsyncData(() => getGame(slug), [slug]);

  if (state.status === "loading") {
    return <LoadingState label="Opening game details..." />;
  }

  if (state.status === "error") {
    if (state.error.toLowerCase().includes("not found") || state.error.includes("could not be found")) {
      return (
        <EmptyState
          title="Game not found"
          description="That title is not in the Infinity catalog — it may be mistyped or not yet published."
          actionHref="/store"
          actionLabel="Return to store"
        />
      );
    }
    return <ErrorState message={state.error} />;
  }

  const game = state.data.data;

  return (
    <div className="grid gap-8 lg:grid-cols-[minmax(0,0.9fr)_1.1fr]">
      <div className="overflow-hidden rounded-[2rem] border border-white/10 bg-black/40">
        {game.coverImage ? (
          // eslint-disable-next-line @next/next/no-img-element
          <img src={game.coverImage} alt={`${game.title} cover art`} className="w-full object-cover" />
        ) : null}
      </div>
      <div className="space-y-5">
        <p className="text-xs uppercase tracking-[0.28em] text-aurora-teal">{game.developer.name}</p>
        <h1 className="font-display text-4xl text-white md:text-5xl">{game.title}</h1>
        <p className="text-mist/80">{game.description}</p>
        <div className="flex flex-wrap gap-2">
          {game.genres.map((genre) => (
            <span key={genre.slug} className="rounded-full bg-white/5 px-3 py-1 text-xs text-mist">
              {genre.name}
            </span>
          ))}
          {game.platforms.map((platform) => (
            <span key={platform} className="rounded-full border border-white/10 px-3 py-1 text-xs text-mist">
              {platform}
            </span>
          ))}
        </div>
        <p className="text-sm text-mist/60">
          Published by {game.publisher.name} · Released {formatDate(game.releaseDate)}
        </p>
        <div className="flex items-end gap-3">
          <p className="font-display text-4xl text-white">
            {formatPrice(game.price, game.currency, game.isFree)}
          </p>
          {game.originalPrice ? (
            <p className="text-mist/50 line-through">{formatPrice(game.originalPrice, game.currency)}</p>
          ) : null}
        </div>
        <div className="flex flex-wrap gap-3">
          <Button
            onClick={() => {
              vault.addToCart(game.slug);
              toast.push(`${game.title} added to cart`, "success");
            }}
          >
            Add to cart
          </Button>
          <Button
            variant="secondary"
            onClick={() => {
              vault.toggleWishlist(game.slug);
              toast.push("Wishlist updated", "success");
            }}
          >
            {vault.wished(game.slug) ? "In wishlist" : "Add to wishlist"}
          </Button>
        </div>
      </div>
    </div>
  );
}
