import Link from "next/link";
import { Logo } from "@/components/logo";

export default function NaoEncontrado() {
  return (
    <main className="mx-auto flex min-h-dvh max-w-xl flex-col justify-center px-6 py-16">
      <Logo />
      <p className="mt-12 font-mono text-sm text-tinta-3">ERRO 404 · NÃO ENCONTRADO</p>
      <h1 className="mt-3 font-display text-6xl font-extrabold leading-[0.9] tracking-tight">Essa página não caiu.</h1>
      <p className="mt-4 text-tinta-2">Igual a um comprovante falso: procuramos e não achamos nada com esse endereço.</p>
      <Link href="/" className="mt-8 inline-flex w-fit items-center rounded-full bg-tinta px-5 py-3 text-sm font-semibold text-papel">Voltar para o início</Link>
    </main>
  );
}
