import { Button } from "./Button";

export function ErrorState({
  title = "We couldn't load this right now",
  message,
  onRetry,
}: {
  title?: string;
  message: string;
  onRetry?: () => void;
}) {
  return (
    <div className="glass-panel mx-auto max-w-xl rounded-3xl px-8 py-12 text-center">
      <p className="mb-2 text-xs uppercase tracking-[0.28em] text-rose-300">Connection issue</p>
      <h2 className="font-display text-3xl text-white">{title}</h2>
      <p className="mx-auto mt-3 max-w-md text-sm text-mist/80">{message}</p>
      <div className="mt-6 flex justify-center gap-3">
        {onRetry ? (
          <Button onClick={onRetry} variant="secondary">
            Try again
          </Button>
        ) : null}
        <Button href="/store" variant="primary">
          Browse Store
        </Button>
      </div>
    </div>
  );
}
