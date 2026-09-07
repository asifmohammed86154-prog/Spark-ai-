import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { SectionHeader } from "@/components/ui/SectionHeader";

export default function LoginPage() {
  return (
    <div className="mx-auto max-w-lg">
      <SectionHeader
        eyebrow="Account"
        title="Login"
        description="Real authentication is scheduled for a later phase. This screen exists so navigation and deployment paths are ready."
      />
      <Card>
        <label className="mb-4 block text-sm text-mist">
          Email
          <input
            type="email"
            disabled
            placeholder="you@example.com"
            className="mt-2 w-full rounded-2xl border border-white/10 bg-white/5 px-4 py-3 text-white"
          />
        </label>
        <label className="mb-6 block text-sm text-mist">
          Password
          <input
            type="password"
            disabled
            placeholder="Coming later"
            className="mt-2 w-full rounded-2xl border border-white/10 bg-white/5 px-4 py-3"
          />
        </label>
        <Button disabled variant="secondary" className="w-full">
          Authentication not enabled yet
        </Button>
        <p className="mt-4 text-center text-sm text-mist/70">
          Need an account placeholder? <a href="/register" className="text-aurora-teal">Register</a>
        </p>
      </Card>
    </div>
  );
}
