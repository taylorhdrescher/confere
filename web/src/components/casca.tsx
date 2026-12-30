"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect } from "react";
import { post } from "@/lib/api";
import { reais } from "@/lib/format";
import { ALERTA } from "@/lib/rotulos";
import { useSessao } from "@/lib/sessao";
import { useTempoReal } from "@/lib/tempo-real";
import { useApi } from "@/lib/use-api";
import type { Alerta, CasoMed, DevolucaoResumo, Painel } from "@/lib/types";
import { FaixaDemo } from "./area-logada";
import { Icone, type NomeIcone } from "./icones";
import { Logo } from "./logo";
import { useAviso } from "./ui";

type Item = { href: string; nome: string; icone: NomeIcone; conta?: (p: Painel) => number; perigo?: boolean; celular?: boolean };

const MENU: Item[] = [
  { href: "/app", nome: "Painel", icone: "painel", celular: true },
  { href: "/app/recebimentos", nome: "Pix recebidos", icone: "pix", celular: true },
  { href: "/app/devolucoes", nome: "Devoluções", icone: "devolver", conta: (p) => p.pendencias.devolucoesAguardando, celular: true },
  { href: "/app/med", nome: "MED", icone: "escudo", conta: (p) => p.pendencias.medAbertos, perigo: true, celular: true },
  { href: "/app/alertas", nome: "Alertas", icone: "sino", conta: (p) => p.pendencias.alertasAbertos, celular: true },
  { href: "/app/integracao", nome: "Banco e avisos", icone: "plug", conta: (p) => p.pendencias.eventosFalharam, perigo: true },
  { href: "/app/equipe", nome: "Equipe", icone: "equipe" },
  { href: "/app/ajustes", nome: "Ajustes", icone: "ajustes" },
];

const ativo = (caminho: string, href: string) => (href === "/app" ? caminho === "/app" : caminho.startsWith(href));

/** A moldura do painel do dono: menu, contadores ao vivo e avisos na hora. */
export function Casca({ children }: { children: React.ReactNode }) {
  const { eu } = useSessao();
  const caminho = usePathname();
  const router = useRouter();
  const avisar = useAviso();
  const dono = eu.usuario.papel === "Dono";
  const painel = useApi<Painel>(dono ? "/api/painel" : null, 30_000);

  // Caixa não tem painel: vai para a tela do caixa.
  useEffect(() => {
    if (!dono) router.replace("/caixa");
  }, [dono, router]);

  useTempoReal(
    {
      alerta: (a: Alerta) => {
        avisar(`${ALERTA[a.codigo]}: ${a.mensagem}`, a.gravidade === "Perigo" ? "erro" : "info");
        painel.recarregar();
      },
      devolucao: (d: DevolucaoResumo) => {
        if (d.status === "AguardandoAprovacao") avisar(`${d.solicitadaPor} pediu para devolver ${reais(d.valorCentavos)}. Precisa da sua aprovação.`, "info");
        painel.recarregar();
      },
      med: (c: CasoMed) => {
        avisar(`MED de ${c.pagador}: ${reais(c.valorPixCentavos)}. Veja o prazo para contestar.`, "erro");
        painel.recarregar();
      },
      recebimento: () => painel.recarregar(),
    },
    painel.recarregar,
  );

  async function sair() {
    try {
      await post("/api/auth/sair");
    } finally {
      router.replace("/");
    }
  }

  if (!dono) return null;
  const p = painel.dados;

  return (
    <>
      <div className="nao-imprime sticky top-0 z-40">
        <FaixaDemo eu={eu} />
      </div>
      <div className="lg:grid lg:min-h-dvh lg:grid-cols-[15.5rem_1fr]">
        <aside className="nao-imprime hidden border-r border-linha bg-papel lg:block">
          <div className={`sticky ${eu.loja.demo ? "top-8 h-[calc(100dvh-2rem)]" : "top-0 h-dvh"} flex flex-col p-5`}>
            <Logo href="/app" />
            <p className="mt-6 truncate text-xs text-tinta-3">{eu.loja.nome}</p>
            <nav className="mt-3 space-y-0.5">
              {MENU.map((i) => {
                const a = ativo(caminho, i.href);
                const n = p && i.conta ? i.conta(p) : 0;
                return (
                  <Link
                    key={i.href}
                    href={i.href}
                    className={`flex items-center gap-3 rounded-xl px-3 py-2.5 text-sm font-medium transition ${a ? "bg-tinta text-papel" : "text-tinta-2 hover:bg-papel-2 hover:text-tinta"}`}
                  >
                    <Icone nome={i.icone} className="size-[18px]" />
                    <span className="flex-1">{i.nome}</span>
                    {n > 0 && (
                      <span className={`num min-w-5 rounded-full px-1.5 text-center text-[11px] font-bold ${i.perigo ? "bg-golpe text-white" : a ? "bg-sinal text-tinta" : "bg-tinta text-papel"}`}>{n}</span>
                    )}
                  </Link>
                );
              })}
            </nav>
            <Link href="/caixa" className="mt-5 flex items-center justify-center gap-2 rounded-xl bg-sinal px-3 py-2.5 text-sm font-bold text-tinta transition hover:bg-sinal-2">
              <Icone nome="caixa" className="size-[18px]" /> Abrir o caixa
            </Link>
            {p && p.bloqueadoCentavos > 0 && (
              <div className="mt-auto rounded-2xl border border-golpe/25 bg-golpe-suave/60 p-4">
                <p className="text-[11px] uppercase tracking-wider text-golpe">bloqueado por MED</p>
                <p className="num mt-1 font-display text-2xl font-bold">{reais(p.bloqueadoCentavos)}</p>
              </div>
            )}
            <div className={`${p && p.bloqueadoCentavos > 0 ? "mt-4" : "mt-auto"} flex items-center justify-between gap-2`}>
              <div className="min-w-0">
                <p className="truncate text-sm font-medium">{eu.usuario.nome}</p>
                <p className="text-xs text-tinta-3">Dono(a)</p>
              </div>
              <button onClick={sair} className="grid size-9 place-items-center rounded-full text-tinta-3 hover:bg-papel-2 hover:text-tinta" aria-label="Sair">
                <Icone nome="sair" className="size-[18px]" />
              </button>
            </div>
          </div>
        </aside>

        <div className="min-w-0">
          <header className="nao-imprime flex items-center justify-between border-b border-linha px-4 py-3 lg:hidden">
            <Logo href="/app" />
            <div className="flex items-center gap-1">
              <Link href="/caixa" className="rounded-full bg-sinal px-3 py-1.5 text-xs font-bold text-tinta">Caixa</Link>
              <Link href="/app/ajustes" className="grid size-9 place-items-center rounded-full text-tinta-3" aria-label="Ajustes">
                <Icone nome="ajustes" className="size-5" />
              </Link>
              <button onClick={sair} className="grid size-9 place-items-center rounded-full text-tinta-3" aria-label="Sair">
                <Icone nome="sair" className="size-5" />
              </button>
            </div>
          </header>
          <main className="mx-auto max-w-[1400px] px-4 pb-28 pt-6 sm:px-6 lg:px-10 lg:pb-12 lg:pt-10">{children}</main>
        </div>
      </div>

      <nav className="nao-imprime fixed inset-x-0 bottom-0 z-40 border-t border-linha bg-cartao/95 pb-[env(safe-area-inset-bottom)] backdrop-blur lg:hidden" aria-label="Menu">
        <div className="grid grid-cols-5">
          {MENU.filter((i) => i.celular).map((i) => {
            const a = ativo(caminho, i.href);
            const n = p && i.conta ? i.conta(p) : 0;
            return (
              <Link key={i.href} href={i.href} className={`relative flex flex-col items-center gap-1 py-2.5 text-[10px] font-medium ${a ? "text-tinta" : "text-tinta-3"}`}>
                <Icone nome={i.icone} className="size-5" />
                {i.nome.split(" ")[0]}
                {n > 0 && <span className={`num absolute right-[calc(50%-1.2rem)] top-1.5 rounded-full px-1 text-[9px] font-bold ${i.perigo ? "bg-golpe text-white" : "bg-tinta text-papel"}`}>{n}</span>}
              </Link>
            );
          })}
        </div>
      </nav>
    </>
  );
}
