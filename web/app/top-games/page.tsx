import { StoreBrowser } from "@/components/store/StoreBrowser";

export default function TopGamesPage() {
  return (
    <StoreBrowser
      eyebrow="Community signal"
      title="Top Games"
      description="Highlighted Infinity catalog titles with the strongest presence."
      initialQuery={{ top: true, sort: "popular" }}
    />
  );
}
