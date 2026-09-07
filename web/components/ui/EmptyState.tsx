import { Button } from "./Button";

export function EmptyState({
  title,
  description,
  actionHref,
  actionLabel,
}: {
  title: string;
  description: string;
  actionHref?: string;
  actionLabel?: string;
}) {
  return (
    <div className="glass-panel mx-auto max-w-xl rounded-3xl px-8 py-14 text-center">
      <p className="mb-2 text-xs uppercase tracking-[0.28em] text-aurora-teal">Infinity Games</p>
      <h2 className="font-display text-3xl text-white">{title}</h2>
      <p className="mx-auto mt-3 max-w-md text-sm text-mist/80">{description}</p>
      {actionHref && actionLabel ? (
        <div className="mt-6">
          <Button href={actionHref}>{actionLabel}</Button>
        </div>
      ) : null}
    </div>
  );
}
