import { StoreBrowser } from "@/components/store/StoreBrowser";

export const dynamic = "force-dynamic";

export default async function SearchPage({
  searchParams,
}: {
  searchParams: Promise<{ q?: string }>;
}) {
  const { q } = await searchParams;
  return (
    <StoreBrowser
      eyebrow="Search"
      title={q ? `Results for “${q}”` : "Search"}
      description="Find original Infinity Games titles by name or description."
      initialQuery={{ q, sort: "featured" }}
    />
  );
}
