import { StoreBrowser } from "@/components/store/StoreBrowser";

export default function FreeGamesPage() {
  return (
    <StoreBrowser
      eyebrow="No cost"
      title="Free Games"
      description="Original Infinity titles you can add to your library at no charge."
      initialQuery={{ free: true, sort: "release" }}
    />
  );
}
