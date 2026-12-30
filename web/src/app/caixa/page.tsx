"use client";

import { AnimatePresence } from "motion/react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useRef, useState } from "react";
import { FaixaDemo } from "@/components/area-logada";
import { Caiu } from "@/components/caixa/caiu";
import { Cobrar } from "@/components/caixa/cobrar";
import { Conferir } from "@/components/caixa/conferir";
import { Hoje } from "@/components/caixa/hoje";
import { Icone } from "@/components/icones";
import { Logo } from "@/components/logo";
import { api, post } from "@/lib/api";
import { useSessao } from "@/lib/sessao";
import { useTempoReal } from "@/lib/tempo-real";
import { useApi } from "@/lib/use-api";
import type { Cobranca, PixResumo } from "@/lib/types";

type Aba = "cobrar" | "conferir" | "hoje";

export default function Caixa() {
  const { eu } = useSessao();
  const router = useRouter();
  const [aba, setAba] = useState<Aba>("cobrar");
  const [cobranca, setCobranca] = useState<Cobranca | null>(null);
  const [caiu, setCaiu] = useState<Cobranca | null>(null);
  const [som, setSom] = useState(true);
  const hoje = useApi<PixResumo[]>("/api/caixa/hoje");

  const aberta = useRef(cobranca);
  useEffect(() => {
    aberta.current = cobranca;
  });

  const receberCobranca = useCallback((c: Cobranca) => {
    const atual = aberta.current;
    if (!atual || atual.id !== c.id) return;
    if (c.status === "Paga" || c.status === "Divergente") {
      aberta.current = null;
      setCobranca(null);
      setCaiu(c);
    } else setCobranca(c);
  }, []);

  // Rede de segurança: se o tempo real cair, a cobrança aberta é consultada a cada 4 s.
  const idAberta = cobranca && cobranca.status === "Aguardando" ? cobranca.id : null;
  useEffect(() => {
    if (idAberta === null) return;
    const id = setInterval(() => {
      if (document.visibilityState === "visible") api<Cobranca>(`/api/cobrancas/${idAberta}`).then(receberCobranca, () => {});
    }, 4000);
    return () => clearInterval(id);
  }, [idAberta, receberCobranca]);

  const atualizarPix = useCallback(
    (p: PixResumo) =>
      hoje.setDados((lista) => {
        const sem = (lista ?? []).filter((x) => x.id !== p.id);
        return [p, ...sem].sort((a, b) => b.recebidoEm.localeCompare(a.recebidoEm));
      }),
    [hoje],
  );

  const conexao = useTempoReal(
    {
      cobranca: (c: Cobranca) => receberCobranca(c),
      recebimento: (p: PixResumo) => atualizarPix(p),
    },
    hoje.recarregar,
  );

  async function sair() {
    await post("/api/auth/sair");
    router.push("/entrar");
  }

  const soltos = (hoje.dados ?? []).filter((p) => p.solto).length;
  const ABAS: { id: Aba; nome: string; icone: "qr" | "lupa" | "recibo" }[] = [
    { id: "cobrar", nome: "Cobrar", icone: "qr" },
    { id: "conferir", nome: "Conferir comprovante", icone: "lupa" },
    { id: "hoje", nome: "Hoje", icone: "recibo" },
  ];

  return (
    <div className="flex min-h-dvh flex-col">
      <FaixaDemo eu={eu} escuro />
      <header className="flex flex-wrap items-center justify-between gap-3 border-b border-noite-linha px-4 py-3 sm:px-6">
        <div className="flex items-center gap-4">
          <Logo href="/caixa" claro />
          <span className="hidden text-sm text-papel/50 sm:inline">
            {eu.loja.nome} · {eu.usuario.nome}
          </span>
        </div>
        <div className="flex items-center gap-1 text-sm">
          <span className="mr-2 flex items-center gap-1.5 text-xs text-papel/50" title="Conexão com o banco em tempo real">
            <span className={`size-2 rounded-full ${conexao === "ao-vivo" ? "bg-sinal" : conexao === "conectando" ? "animate-pulsar bg-[#ffb020]" : "bg-golpe"}`} />
            {conexao === "ao-vivo" ? "ao vivo" : conexao === "conectando" ? "conectando" : "sem conexão"}
          </span>
          <button onClick={() => setSom((s) => !s)} className="rounded-full px-3 py-2 text-papel/60 hover:text-papel" aria-pressed={som}>
            {som ? "som ligado" : "sem som"}
          </button>
          {eu.usuario.papel === "Dono" && (
            <Link href="/app" className="rounded-full px-3 py-2 text-papel/60 hover:text-papel">Painel</Link>
          )}
          <button onClick={sair} className="rounded-full p-2 text-papel/60 hover:text-papel" aria-label="Sair">
            <Icone nome="sair" />
          </button>
        </div>
      </header>

      <nav className="flex gap-1 overflow-x-auto px-4 pt-4 sm:px-6" aria-label="Telas do caixa">
        {ABAS.map((a) => (
          <button
            key={a.id}
            onClick={() => setAba(a.id)}
            aria-current={aba === a.id ? "page" : undefined}
            className={`flex shrink-0 items-center gap-2 rounded-full px-4 py-2.5 text-sm font-semibold transition ${
              aba === a.id ? "bg-papel text-tinta" : "text-papel/60 hover:bg-noite-2 hover:text-papel"
            }`}
          >
            <Icone nome={a.icone} className="size-4" />
            {a.nome}
            {a.id === "hoje" && soltos > 0 && <span className="num rounded-full bg-[#ffb020] px-1.5 text-[11px] text-tinta">{soltos}</span>}
          </button>
        ))}
      </nav>

      <main className="flex flex-1 items-center px-4 py-10 sm:px-6 lg:py-14">
        {aba === "cobrar" && <Cobrar cobranca={cobranca} setCobranca={setCobranca} demo={eu.loja.demo} />}
        {aba === "conferir" && <Conferir />}
        {aba === "hoje" && <Hoje pix={hoje.dados ?? []} atualizar={atualizarPix} limiteCaixa={eu.loja.limiteDevolucaoCaixaCentavos} />}
      </main>

      <AnimatePresence>{caiu && <Caiu cobranca={caiu} som={som} fechar={() => setCaiu(null)} />}</AnimatePresence>
    </div>
  );
}
