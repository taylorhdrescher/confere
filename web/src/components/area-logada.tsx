"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { SessaoContexto } from "@/lib/sessao";
import { useApi } from "@/lib/use-api";
import type { Eu } from "@/lib/types";
import { Erro, Girando } from "./ui";

/** Busca quem está logado e entrega para as telas de dentro. */
export function AreaLogada({ children, escuro = false }: { children: React.ReactNode; escuro?: boolean }) {
  const { dados: eu, erro, recarregar } = useApi<Eu>("/api/eu");

  if (erro && erro.status !== 401) {
    return (
      <div className="mx-auto max-w-md p-8">
        <Erro mensagem={erro.message} tentar={recarregar} />
      </div>
    );
  }
  if (!eu) {
    return (
      <div className={`grid min-h-dvh place-items-center ${escuro ? "bg-noite text-papel" : ""}`}>
        <Girando className="size-6 opacity-50" />
      </div>
    );
  }
  return <SessaoContexto.Provider value={{ eu, recarregar }}>{children}</SessaoContexto.Provider>;
}

/** A faixa da demonstração: quanto falta para a loja de mentira sumir e o atalho para o "celular do cliente". */
export function FaixaDemo({ eu, escuro = false }: { eu: Eu; escuro?: boolean }) {
  const [agora, setAgora] = useState<number | null>(null);
  useEffect(() => {
    const tick = () => setAgora(Date.now());
    tick();
    const id = setInterval(tick, 60_000);
    return () => clearInterval(id);
  }, []);
  if (!eu.loja.demo || !eu.loja.expiraEm) return null;
  const horas = agora === null ? null : Math.max(0, Math.round((new Date(eu.loja.expiraEm).getTime() - agora) / 3_600_000));
  return (
    <div className={`flex flex-wrap items-center justify-center gap-x-4 gap-y-1 px-4 py-2 text-center text-xs ${escuro ? "bg-sinal text-tinta" : "bg-tinta text-papel"}`}>
      <span>
        <strong>Loja de demonstração.</strong> Tudo inventado{horas !== null && <> · some em {horas} h</>}.
      </span>
      <Link href="/pagar" target="_blank" className="font-semibold underline underline-offset-4">
        Abrir o celular do cliente ↗
      </Link>
    </div>
  );
}
