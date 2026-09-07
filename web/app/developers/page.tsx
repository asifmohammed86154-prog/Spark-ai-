import { SectionHeader } from "@/components/ui/SectionHeader";

export default function DevelopersPage() {
  return (
    <div className="max-w-3xl space-y-4 text-mist/80">
      <SectionHeader title="Developers" description="A developer portal is planned after the store foundation." />
      <p>
        Publisher and developer records already exist in the database so later uploads, builds, and
        store listings have a home.
      </p>
    </div>
  );
}
