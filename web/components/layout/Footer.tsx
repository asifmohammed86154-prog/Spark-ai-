import Link from "next/link";

const groups = [
  {
    title: "Infinity",
    links: [
      { href: "/about", label: "About" },
      { href: "/careers", label: "Careers" },
      { href: "/developers", label: "Developers" },
    ],
  },
  {
    title: "Help",
    links: [
      { href: "/support", label: "Support" },
      { href: "/privacy", label: "Privacy" },
      { href: "/terms", label: "Terms" },
    ],
  },
  {
    title: "Play",
    links: [
      { href: "/store", label: "Store" },
      { href: "/library", label: "Library" },
      { href: "/get-infinity-games", label: "Launcher" },
    ],
  },
];

export function Footer() {
  return (
    <footer className="mt-20 border-t border-white/10 bg-black/30">
      <div className="mx-auto grid max-w-7xl gap-10 px-4 py-12 md:grid-cols-4 lg:px-8">
        <div>
          <p className="font-display text-2xl text-white">Infinity Games</p>
          <p className="mt-3 max-w-xs text-sm text-mist/70">
            Your games. Your library. Your Infinity. A premium catalog built for the next era of play.
          </p>
          <div className="mt-5 flex gap-3 text-sm text-mist/60">
            <span>Nexus</span>
            <span>Orbit</span>
            <span>Pulse</span>
          </div>
        </div>
        {groups.map((group) => (
          <div key={group.title}>
            <p className="text-xs font-semibold uppercase tracking-[0.24em] text-aurora-teal">{group.title}</p>
            <div className="mt-4 flex flex-col gap-2">
              {group.links.map((link) => (
                <Link key={link.href} href={link.href} className="text-sm text-mist/80 hover:text-white">
                  {link.label}
                </Link>
              ))}
            </div>
          </div>
        ))}
      </div>
      <div className="border-t border-white/10 py-6 text-center text-xs text-mist/50">
        © {new Date().getFullYear()} Infinity Games. Demo catalog titles are fictional originals.
      </div>
    </footer>
  );
}
