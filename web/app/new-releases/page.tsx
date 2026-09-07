import { StoreBrowser } from "@/components/store/StoreBrowser";

export default function NewReleasesPage() {
  return (
    <StoreBrowser
      eyebrow="Fresh drops"
      title="New Releases"
      description="The newest Infinity Games originals, sorted by release date."
      initialQuery={{ sort: "release" }}
    />
  );
}
