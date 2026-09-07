"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useState } from "react";
import { SearchBar } from "@/components/ui/SearchBar";
import { useVault } from "@/hooks/useVault";
import { cn } from "@/lib/cn";

const links = [
  { href: "/", label: "Home" },
  { href: "/store", label: "Store" },
  { href: "/deals", label: "Deals" },
  { href: "/free-games", label: "Free Games" },
  { href: "/new-releases", label: "New Releases" },
  { href: "/top-games", label: "Top Games" },
  { href: "/wishlist", label: "Wishlist" },
  { href: "/library", label: "Library" },
];

export function Navbar({ onMenu }: { onMenu: () => void }) {
  const pathname = usePathname();
  const { cartCount } = useVault();
  const [searchOpen, setSearchOpen] = useState(false);

  return (
    <header className="sticky top-0 z-50 border-b border-white/10 bg-[#070814]/80 backdrop-blur-xl">
      <div className="mx-auto flex max-w-7xl items-center gap-4 px-4 py-3 lg:px-8">
        <button
          type="button"
          className="rounded-full border border-white/10 px-3 py-2 text-sm lg:hidden"
          onClick={onMenu}
          aria-label="Open menu"
        >
          Menu
        </button>

        <Link href="/" className="flex items-center gap-2 shrink-0">
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img src="/brand/logo.svg" alt="" className="h-9 w-9" />
          <span className="font-display text-lg tracking-wide text-white">
            Infinity <span className="aurora-text">Games</span>
          </span>
        </Link>

        <nav className="hidden items-center gap-1 xl:flex">
          {links.map((link) => (
            <Link
              key={link.href}
              href={link.href}
              className={cn(
                "rounded-full px-3 py-2 text-sm text-mist/80 hover:bg-white/5 hover:text-white",
                pathname === link.href && "bg-white/10 text-white",
              )}
            >
              {link.label}
            </Link>
          ))}
        </nav>

        <div className="ml-auto flex items-center gap-2">
          <div className="hidden w-72 md:block">
            <SearchBar />
          </div>
          <button
            type="button"
            className="rounded-full border border-white/10 px-3 py-2 text-sm md:hidden"
            onClick={() => setSearchOpen((open) => !open)}
          >
            Search
          </button>
          <Link
            href="/login"
            className="rounded-full border border-white/10 px-4 py-2 text-sm text-white hover:border-aurora-teal/40"
          >
            Login
          </Link>
          <Link
            href="/cart"
            className="relative rounded-full bg-white/10 px-4 py-2 text-sm font-semibold text-white"
          >
            Cart
            {cartCount > 0 ? (
              <span className="absolute -right-1 -top-1 grid h-5 min-w-5 place-items-center rounded-full bg-aurora-teal px-1 text-[11px] text-slate-950">
                {cartCount}
              </span>
            ) : null}
          </Link>
        </div>
      </div>
      {searchOpen ? (
        <div className="border-t border-white/10 px-4 py-3 md:hidden">
          <SearchBar />
        </div>
      ) : null}
    </header>
  );
}

export const navLinks = links;
