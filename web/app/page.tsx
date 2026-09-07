"use client";

import Link from "next/link";
import { GameGrid } from "@/components/games/GameGrid";
import { Button } from "@/components/ui/Button";
import { ErrorState } from "@/components/ui/ErrorState";
import { GameGridSkeleton } from "@/components/ui/LoadingState";
import { SectionHeader } from "@/components/ui/SectionHeader";
import { useAsyncData } from "@/hooks/useAsyncData";
import { getGames } from "@/services/api";

export default function HomePage() {
  const featured = useAsyncData(() => getGames({ featured: true, pageSize: 4 }), []);
  const trending = useAsyncData(() => getGames({ trending: true, pageSize: 8 }), []);
  const releases = useAsyncData(() => getGames({ sort: "release", pageSize: 8 }), []);
  const deals = useAsyncData(() => getGames({ deal: true, pageSize: 4 }), []);
  const free = useAsyncData(() => getGames({ free: true, pageSize: 4 }), []);
  const top = useAsyncData(() => getGames({ top: true, pageSize: 8 }), []);

  const firstError =
    featured.error || trending.error || releases.error || deals.error || free.error || top.error;

  return (
    <div className="space-y-16">
      <section className="relative overflow-hidden rounded-[2rem] border border-white/10 bg-ink px-6 py-14 md:px-12 md:py-20">
        <div className="infinity-orbit pointer-events-none absolute -right-16 -top-16 h-72 w-72 rounded-full border border-aurora-teal/20" />
        <div className="pointer-events-none absolute right-12 top-16 h-40 w-40 rounded-full bg-aurora-indigo/20 blur-3xl" />
        <p className="text-xs font-semibold uppercase tracking-[0.32em] text-aurora-teal">Infinity Games</p>
        <h1 className="mt-4 max-w-3xl font-display text-4xl leading-tight text-white md:text-6xl">
          Your Games. Your Library. <span className="aurora-text">Your Infinity.</span>
        </h1>
        <p className="mt-5 max-w-xl text-base text-mist/80 md:text-lg">
          A premium catalog for discovering, collecting, and launching original worlds — built as a
          foundation for store, library, and desktop play.
        </p>
        <div className="mt-8 flex flex-wrap gap-3">
          <Button href="/store">Browse Store</Button>
          <Button href="/get-infinity-games" variant="secondary">
            Get Infinity Games
          </Button>
        </div>
      </section>

      {firstError ? (
        <ErrorState message={firstError} />
      ) : (
        <>
          <section>
            <SectionHeader
              eyebrow="Spotlight"
              title="Featured Games"
              description="Hand-picked Infinity originals currently glowing on the storefront."
              href="/store"
            />
            {featured.status === "loading" || !featured.data ? (
              <GameGridSkeleton count={4} />
            ) : (
              <GameGrid games={featured.data.data} />
            )}
          </section>

          <section>
            <SectionHeader eyebrow="Now playing" title="Trending Games" href="/store?sort=popular" />
            {trending.status === "loading" || !trending.data ? (
              <GameGridSkeleton />
            ) : (
              <GameGrid games={trending.data.data} />
            )}
          </section>

          <section>
            <SectionHeader eyebrow="Fresh drops" title="New Releases" href="/new-releases" />
            {releases.status === "loading" || !releases.data ? (
              <GameGridSkeleton />
            ) : (
              <GameGrid games={releases.data.data} />
            )}
          </section>

          <section>
            <SectionHeader eyebrow="Limited light" title="Deals" href="/deals" />
            {deals.status === "loading" || !deals.data ? (
              <GameGridSkeleton count={4} />
            ) : (
              <GameGrid games={deals.data.data} />
            )}
          </section>

          <section>
            <SectionHeader eyebrow="No cost, all atmosphere" title="Free Games" href="/free-games" />
            {free.status === "loading" || !free.data ? (
              <GameGridSkeleton count={4} />
            ) : (
              <GameGrid games={free.data.data} />
            )}
          </section>

          <section>
            <SectionHeader eyebrow="Community signal" title="Top Games" href="/top-games" />
            {top.status === "loading" || !top.data ? (
              <GameGridSkeleton />
            ) : (
              <GameGrid games={top.data.data} />
            )}
          </section>
        </>
      )}

      <section className="glass-panel overflow-hidden rounded-[2rem] p-8 md:flex md:items-center md:justify-between md:p-12">
        <div className="max-w-xl">
          <p className="text-xs font-semibold uppercase tracking-[0.28em] text-aurora-pink">Desktop launcher</p>
          <h2 className="mt-3 font-display text-4xl text-white">Play from your library, not a browser tab.</h2>
          <p className="mt-4 text-mist/80">
            Download the Infinity Games launcher to manage installs, updates, and play sessions for
            every title you own. The installer ships in a later phase — the home for it is already
            here.
          </p>
        </div>
        <div className="mt-6 md:mt-0">
          <Button href="/get-infinity-games">Get the launcher</Button>
        </div>
      </section>

      <p className="text-center text-xs text-mist/40">
        All showcased titles are fictional Infinity Games originals.{" "}
        <Link href="/about" className="underline">
          Learn more
        </Link>
      </p>
    </div>
  );
}
