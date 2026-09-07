export function LoadingState({ label = "Loading Infinity catalog..." }: { label?: string }) {
  return (
    <div className="flex min-h-[240px] flex-col items-center justify-center gap-4 py-16 text-mist">
      <div className="h-12 w-12 rounded-full border-2 border-white/10 border-t-aurora-teal animate-spin" />
      <p className="text-sm">{label}</p>
    </div>
  );
}

export function GameGridSkeleton({ count = 8 }: { count?: number }) {
  return (
    <div className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
      {Array.from({ length: count }).map((_, index) => (
        <div key={index} className="overflow-hidden rounded-3xl border border-white/10 bg-white/5">
          <div className="aspect-[3/4] animate-pulse bg-white/10" />
          <div className="space-y-2 p-4">
            <div className="h-4 w-2/3 animate-pulse rounded bg-white/10" />
            <div className="h-3 w-1/2 animate-pulse rounded bg-white/10" />
          </div>
        </div>
      ))}
    </div>
  );
}
