import { SectionHeader } from "@/components/ui/SectionHeader";

export default function AboutPage() {
  return (
    <div className="prose-invert max-w-3xl space-y-4 text-mist/80">
      <SectionHeader title="About" description="Infinity Games is a premium digital store, library, and launcher." />
      <p>
        This Phase 1 foundation establishes catalog, design system, API, and database entities for
        everything that follows: authentication, payments, entitlements, and the desktop client.
      </p>
      <p>Every demo title in the catalog is a fictional original. No third-party game IP is used.</p>
    </div>
  );
}
