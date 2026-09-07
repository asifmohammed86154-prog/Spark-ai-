import { EmptyState } from "@/components/ui/EmptyState";
import { SectionHeader } from "@/components/ui/SectionHeader";

export default function LibraryPage() {
  return (
    <div>
      <SectionHeader
        eyebrow="Owned worlds"
        title="Library"
        description="Your playable collection will live here after authentication ships."
      />
      <EmptyState
        title="Sign in to see your library"
        description="Phase 1 keeps accounts as a placeholder. When authentication arrives, entitlements and installs will appear here."
        actionHref="/login"
        actionLabel="Go to login"
      />
    </div>
  );
}
