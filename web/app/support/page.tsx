import { SectionHeader } from "@/components/ui/SectionHeader";

export default function SupportPage() {
  return (
    <div className="max-w-3xl space-y-4 text-mist/80">
      <SectionHeader title="Support" description="Help will connect to real tickets after accounts exist." />
      <p>For now, browse the store, confirm API health at /api/health, and review the project README.</p>
    </div>
  );
}
