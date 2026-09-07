import { StoreBrowser } from "@/components/store/StoreBrowser";

export default function DealsPage() {
  return (
    <StoreBrowser
      eyebrow="Limited light"
      title="Deals"
      description="Fictional Infinity originals currently marked down for the demo catalog."
      initialQuery={{ deal: true, sort: "price_asc" }}
    />
  );
}
