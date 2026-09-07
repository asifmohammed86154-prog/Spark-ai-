"use client";

import Link from "next/link";
import type { GameSummary } from "@infinity-games/shared";
import { discountPercent, formatPrice } from "@/lib/format";
import { useVault } from "@/hooks/useVault";
import { useToast } from "@/components/ui/Toast";

export function GameCard({ game }: { game: GameSummary }) {
  const vault = useVault();
  const toast = useToast();
  const sale = discountPercent(game.price, game.originalPrice);

  return (
    <article className="card-hover group overflow-hidden rounded-3xl border border-white/10 bg-panel/80">
      <Link href={`/store/${game.slug}`} className="block">
        <div className="relative aspect-[3/4] overflow-hidden bg-black/40">
          {game.coverImage ? (
            // eslint-disable-next-line @next/next/no-img-element
            <img
              src={game.coverImage}
              alt={`${game.title} cover art`}
              className="h-full w-full object-cover transition duration-500 group-hover:scale-105"
            />
          ) : (
            <div className="flex h-full items-center justify-center bg-aurora/20 font-display text-2xl">
              {game.title}
            </div>
          )}
          <div className="absolute left-3 top-3 flex gap-2">
            {game.isFree ? (
              <span className="rounded-full bg-aurora-teal px-2.5 py-1 text-[11px] font-bold uppercase text-slate-950">
                Free
              </span>
            ) : null}
            {sale ? (
              <span className="rounded-full bg-aurora-gold px-2.5 py-1 text-[11px] font-bold text-slate-950">
                -{sale}%
              </span>
            ) : null}
          </div>
        </div>
      </Link>
      <div className="space-y-3 p-4">
        <div>
          <Link href={`/store/${game.slug}`} className="font-display text-lg text-white hover:text-aurora-teal">
            {game.title}
          </Link>
          <p className="mt-1 line-clamp-2 text-sm text-mist/70">{game.shortDescription}</p>
        </div>
        <div className="flex flex-wrap gap-1.5">
          {game.genres.slice(0, 2).map((genre) => (
            <span key={genre.slug} className="rounded-full bg-white/5 px-2 py-1 text-[11px] text-mist">
              {genre.name}
            </span>
          ))}
        </div>
        <div className="flex items-center justify-between gap-3">
          <div className="flex items-baseline gap-2">
            <span className="text-base font-semibold text-white">
              {formatPrice(game.price, game.currency, game.isFree)}
            </span>
            {game.originalPrice ? (
              <span className="text-xs text-mist/50 line-through">
                {formatPrice(game.originalPrice, game.currency)}
              </span>
            ) : null}
          </div>
          <div className="flex gap-2">
            <button
              type="button"
              onClick={() => {
                const wished = vault.wished(game.slug);
                vault.toggleWishlist(game.slug);
                toast.push(wished ? "Removed from wishlist" : "Saved to wishlist", "success");
              }}
              className="rounded-full border border-white/10 px-2.5 py-1 text-xs text-mist hover:text-white"
            >
              {vault.wished(game.slug) ? "Saved" : "Save"}
            </button>
            <button
              type="button"
              onClick={() => {
                if (vault.inCart(game.slug)) {
                  toast.push("Already in your cart", "info");
                  return;
                }
                vault.addToCart(game.slug);
                toast.push(`${game.title} added to cart`, "success");
              }}
              className="rounded-full bg-white/10 px-2.5 py-1 text-xs font-semibold text-white hover:bg-white/20"
            >
              {vault.inCart(game.slug) ? "In cart" : "Add"}
            </button>
          </div>
        </div>
      </div>
    </article>
  );
}
