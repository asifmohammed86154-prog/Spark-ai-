"use client";

import { useEffect } from "react";
import { cn } from "@/lib/cn";

export function Modal({
  open,
  title,
  children,
  onClose,
  className,
}: {
  open: boolean;
  title: string;
  children: React.ReactNode;
  onClose: () => void;
  className?: string;
}) {
  useEffect(() => {
    if (!open) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [open, onClose]);

  if (!open) return null;

  return (
    <div className="fixed inset-0 z-[80] flex items-center justify-center p-4">
      <button
        type="button"
        aria-label="Close dialog"
        className="absolute inset-0 bg-black/70"
        onClick={onClose}
      />
      <div className={cn("relative w-full max-w-lg rounded-3xl border border-white/10 bg-ink p-6 shadow-card", className)}>
        <div className="mb-4 flex items-start justify-between gap-4">
          <h3 className="font-display text-2xl text-white">{title}</h3>
          <button type="button" onClick={onClose} className="text-mist hover:text-white">
            Close
          </button>
        </div>
        {children}
      </div>
    </div>
  );
}
