import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { SectionHeader } from "@/components/ui/SectionHeader";

export default function RegisterPage() {
  return (
    <div className="mx-auto max-w-lg">
      <SectionHeader
        eyebrow="Account"
        title="Register"
        description="Account creation is intentionally disabled in Phase 1. No passwords are stored or accepted."
      />
      <Card>
        <label className="mb-4 block text-sm text-mist">
          Display name
          <input disabled placeholder="Explorer" className="mt-2 w-full rounded-2xl border border-white/10 bg-white/5 px-4 py-3" />
        </label>
        <label className="mb-4 block text-sm text-mist">
          Email
          <input disabled placeholder="you@example.com" className="mt-2 w-full rounded-2xl border border-white/10 bg-white/5 px-4 py-3" />
        </label>
        <Button disabled variant="secondary" className="w-full">
          Registration arrives later
        </Button>
      </Card>
    </div>
  );
}
