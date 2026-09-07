import { StoreBrowser } from "@/components/store/StoreBrowser";

export const dynamic = "force-dynamic";

export default async function StorePage({
  searchParams,
}: {
  searchParams: Promise<{ q?: string; sort?: string; genre?: string; category?: string }>;
}) {
  const params = await searchParams;
  const sort = ["featured", "title", "price_asc", "price_desc", "release", "popular"].includes(
    params.sort ?? "",
  )
    ? (params.sort as "featured")
    : "featured";

  return (
    <StoreBrowser
      initialQuery={{
        q: params.q,
        genre: params.genre,
        category: params.category,
        sort,
      }}
    />
  );
}
