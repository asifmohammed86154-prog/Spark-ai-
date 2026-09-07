import { EmptyState } from "@/components/ui/EmptyState";

export default function NotFound() {
  return (
    <EmptyState
      title="Lost in the void"
      description="That page is not part of Infinity Games. Head back to the storefront."
      actionHref="/"
      actionLabel="Go home"
    />
  );
}
