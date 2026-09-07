import Link from "next/link";
import { cn } from "@/lib/cn";

const variants = {
  primary:
    "bg-aurora text-slate-950 shadow-glow hover:brightness-110 border-transparent",
  secondary:
    "bg-white/5 text-white border-white/10 hover:border-aurora-teal/40 hover:bg-white/10",
  ghost: "bg-transparent text-mist border-transparent hover:bg-white/5",
  danger: "bg-rose-500/90 text-white border-transparent hover:bg-rose-400",
} as const;

type ButtonProps = {
  href?: string;
  children: React.ReactNode;
  variant?: keyof typeof variants;
  className?: string;
  type?: "button" | "submit";
  onClick?: () => void;
  disabled?: boolean;
};

export function Button({
  href,
  children,
  variant = "primary",
  className,
  type = "button",
  onClick,
  disabled,
}: ButtonProps) {
  const classes = cn(
    "inline-flex items-center justify-center gap-2 rounded-full border px-5 py-2.5 text-sm font-semibold tracking-wide transition disabled:cursor-not-allowed disabled:opacity-50",
    variants[variant],
    className,
  );

  if (href) {
    return (
      <Link href={href} className={classes}>
        {children}
      </Link>
    );
  }

  return (
    <button type={type} onClick={onClick} disabled={disabled} className={classes}>
      {children}
    </button>
  );
}
