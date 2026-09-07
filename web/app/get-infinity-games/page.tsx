import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { SectionHeader } from "@/components/ui/SectionHeader";

export default function GetInfinityGamesPage() {
  return (
    <div className="space-y-8">
      <SectionHeader
        eyebrow="Desktop launcher"
        title="Get Infinity Games"
        description="Download the Infinity Games launcher to manage and play your games. The installer itself ships in a later phase."
      />
      <Card className="space-y-4">
        <p className="text-mist/80">
          The launcher will install games you own, keep builds updated, and launch titles outside the
          browser. No installer is offered yet, and no game files are exposed from this site.
        </p>
        <div className="flex flex-wrap gap-3">
          <Button disabled variant="secondary">
            Windows installer (coming later)
          </Button>
          <Button disabled variant="ghost">
            macOS (coming later)
          </Button>
          <Button disabled variant="ghost">
            Linux (coming later)
          </Button>
        </div>
      </Card>
    </div>
  );
}
