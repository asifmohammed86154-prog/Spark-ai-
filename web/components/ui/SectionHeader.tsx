import Link from "next/link";

export function SectionHeader({
  eyebrow,
  title,
  description,
  href,
  actionLabel = "View all",
}: {
  eyebrow?: string;
  title: string;
  description?: string;
  href?: string;
  actionLabel?: string;
}) {
  return (
    <div className="mb-6 flex flex-wrap items-end justify-between gap-4">
      <div>
        {eyebrow ? (
          <p className="mb-2 text-xs font-semibold uppercase tracking-[0.28em] text-aurora-teal">
            {eyebrow}
          </p>
        ) : null}
        <h2 className="font-display text-3xl tracking-wide text-white md:text-4xl">{title}</h2>
        {description ? <p className="mt-2 max-w-2xl text-sm text-mist/80">{description}</p> : null}
      </div>
      {href ? (
        <Link href={href} className="text-sm font-semibold text-aurora-indigo hover:text-white">
          {actionLabel} →
        </Link>
      ) : null}
    </div>
  );
}
