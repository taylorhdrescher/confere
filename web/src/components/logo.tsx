import Link from "next/link";

/** A marca: um comprovante serrilhado com o visto de "conferido". */
export function Marca({ className = "size-8" }: { className?: string }) {
  return (
    <svg viewBox="0 0 32 32" className={className} aria-hidden>
      <path d="M7 3h18v24l-3-2-3 2-3-2-3 2-3-2-3 2z" className="fill-tinta" />
      <path d="m11 15 3.5 3.5L21.5 11" fill="none" stroke="var(--color-sinal)" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

export function Logo({ href = "/", claro = false }: { href?: string; claro?: boolean }) {
  return (
    <Link href={href} className={`inline-flex items-center gap-2 font-display text-xl font-bold tracking-tight ${claro ? "text-papel" : "text-tinta"}`}>
      <Marca className={`size-7 ${claro ? "[&>path:first-child]:fill-papel" : ""}`} />
      Confere
    </Link>
  );
}
