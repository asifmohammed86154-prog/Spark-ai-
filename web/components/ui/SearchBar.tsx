"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { cn } from "@/lib/cn";

export function SearchBar({
  className,
  defaultValue = "",
  placeholder = "Search the Infinity catalog",
}: {
  className?: string;
  defaultValue?: string;
  placeholder?: string;
}) {
  const router = useRouter();
  const [value, setValue] = useState(defaultValue);

  return (
    <form
      className={cn("relative", className)}
      onSubmit={(event) => {
        event.preventDefault();
        const query = value.trim();
        router.push(query ? `/store?q=${encodeURIComponent(query)}` : "/store");
      }}
    >
      <input
        value={value}
        onChange={(event) => setValue(event.target.value)}
        placeholder={placeholder}
        aria-label="Search games"
        className="h-11 w-full rounded-full border border-white/10 bg-white/5 px-4 pr-12 text-sm text-white outline-none placeholder:text-slate-400 focus:border-aurora-teal/50"
      />
      <button
        type="submit"
        className="absolute right-2 top-1/2 -translate-y-1/2 rounded-full px-3 py-1 text-xs font-semibold text-aurora-teal"
      >
        Search
      </button>
    </form>
  );
}
