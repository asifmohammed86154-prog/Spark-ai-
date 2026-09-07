"use client";

import Link from "next/link";
import { navLinks } from "./Navbar";

export function Sidebar({ open, onClose }: { open: boolean; onClose: () => void }) {
  if (!open) return null;

  return (
    <div className="fixed inset-0 z-[60] lg:hidden">
      <button type="button" className="absolute inset-0 bg-black/70" aria-label="Close menu" onClick={onClose} />
      <aside className="absolute left-0 top-0 flex h-full w-80 flex-col gap-3 border-r border-white/10 bg-ink p-6">
        <div className="mb-4 flex items-center justify-between">
          <p className="font-display text-xl">Infinity Games</p>
          <button type="button" onClick={onClose} className="text-sm text-mist">
            Close
          </button>
        </div>
        {navLinks.map((link) => (
          <Link
            key={link.href}
            href={link.href}
            onClick={onClose}
            className="rounded-2xl px-3 py-3 text-mist hover:bg-white/5 hover:text-white"
          >
            {link.label}
          </Link>
        ))}
        <Link href="/get-infinity-games" onClick={onClose} className="mt-4 rounded-full bg-aurora px-4 py-3 text-center text-sm font-semibold text-slate-950">
          Get Infinity Games
        </Link>
      </aside>
    </div>
  );
}
