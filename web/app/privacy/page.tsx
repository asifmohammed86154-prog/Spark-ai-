import { SectionHeader } from "@/components/ui/SectionHeader";

export default function PrivacyPage() {
  return (
    <div className="max-w-3xl space-y-4 text-mist/80">
      <SectionHeader title="Privacy" />
      <p>
        Phase 1 does not collect accounts, payment details, or OAuth tokens. Do not place production
        secrets in the repository. Environment variables stay on the host, never in Git.
      </p>
    </div>
  );
}
