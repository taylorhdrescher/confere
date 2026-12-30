"use client";

import Link from "next/link";
import { useState } from "react";
import { Icone } from "@/components/icones";
import { Cartao, Erro, Esqueleto, Titulo, Vazio } from "@/components/ui";
import { dataBr, reais } from "@/lib/format";
import { EVIDENCIA, MED, RESULTADO_MED } from "@/lib/rotulos";
import { useTempoReal } from "@/lib/tempo-real";
import { useApi } from "@/lib/use-api";
import type { CasoMed } from "@/lib/types";

/** Anel do prazo: quanto dos 80 dias já passou. */
function Anel({ dias, total = 80 }: { dias: number; total?: number }) {
  const r = 26;
  const c = 2 * Math.PI * r;
  const fracao = Math.max(0, Math.min(1, dias / total));
  const cor = dias <= 10 ? "var(--color-golpe)" : dias <= 30 ? "var(--color-alerta)" : "var(--color-ok)";
  return (
    <div className="relative grid size-16 shrink-0 place-items-center">
      <svg viewBox="0 0 64 64" className="absolute inset-0 -rotate-90">
        <circle cx="32" cy="32" r={r} fill="none" stroke="var(--color-papel-3)" strokeWidth="6" />
        <circle cx="32" cy="32" r={r} fill="none" stroke={cor} strokeWidth="6" strokeLinecap="round" strokeDasharray={`${c * fracao} ${c}`} />
      </svg>
      <span className="num font-display text-lg font-bold leading-none">{dias}</span>
    </div>
  );
}

export default function PaginaMed() {
  const [todos, setTodos] = useState(false);
  const { dados, erro, recarregar } = useApi<CasoMed[]>(`/api/med${todos ? "" : "?abertos=true"}`);
  useTempoReal({ med: () => recarregar() }, recarregar);

  if (erro) return <Erro mensagem={erro.message} tentar={recarregar} />;

  return (
    <div>
      <Titulo sobre="Mecanismo Especial de Devolução" titulo="MED">
        <div className="flex rounded-full bg-papel-2 p-1 text-sm">
          {[false, true].map((t) => (
            <button key={String(t)} onClick={() => setTodos(t)} className={`rounded-full px-3.5 py-1.5 font-medium ${todos === t ? "bg-cartao shadow-sm" : "text-tinta-2"}`}>
              {t ? "Todos" : "Abertos"}
            </button>
          ))}
        </div>
      </Titulo>

      <div className="mb-8 grid gap-4 rounded-3xl bg-noite p-6 text-papel sm:grid-cols-[auto_1fr] sm:items-center sm:p-8">
        <p className="num font-display text-6xl font-extrabold text-sinal">80</p>
        <p className="text-sm text-papel/70">
          dias para a loja contestar, contados da devolução, desde 01/09/2026 (IN BCB 766; antes eram 30). Para contestar, o Confere exige pelo menos
          <strong className="text-papel"> o que foi vendido</strong> e <strong className="text-papel">como foi entregue</strong>. Sem prova, o banco não tem como decidir a favor da loja.
        </p>
      </div>

      {!dados ? (
        <Esqueleto className="h-72" />
      ) : dados.length === 0 ? (
        <Vazio titulo={todos ? "Nenhum MED" : "Nenhum MED aberto"}>Quando um pagador pedir o dinheiro de volta ao banco, o caso abre aqui sozinho.</Vazio>
      ) : (
        <div className="grid gap-3 lg:grid-cols-2">
          {dados.map((c) => (
            <Link key={c.id} href={`/app/med/${c.id}`} className="group">
              <Cartao className="flex h-full gap-4 p-5 transition group-hover:-translate-y-0.5 group-hover:border-tinta">
                {c.diasParaContestar !== null ? (
                  <Anel dias={c.diasParaContestar} />
                ) : (
                  <span className="grid size-16 shrink-0 place-items-center rounded-full bg-papel-2 text-tinta-3">
                    <Icone nome={c.status === "Encerrado" ? "check" : "relogio"} className="size-6" />
                  </span>
                )}
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="num font-display text-2xl font-bold">{reais(c.valorPixCentavos)}</span>
                    <span className="flex items-center gap-1.5 text-xs text-tinta-2">
                      <span className={`size-1.5 rounded-full ${MED[c.status].cor}`} />
                      {MED[c.status].texto}
                      {c.resultado && ` · ${RESULTADO_MED[c.resultado]}`}
                    </span>
                  </div>
                  <p className="truncate text-sm">{c.pagador} · “{c.motivo}”</p>
                  <p className="mt-1 text-xs text-tinta-3">
                    aberto em {dataBr(c.abertoEm)}
                    {c.prazoContestacao && c.status === "Devolvido" && ` · contestar até ${dataBr(c.prazoContestacao)}`}
                  </p>
                  {c.status === "Devolvido" && (
                    <p className={`mt-3 text-xs font-semibold ${c.faltando.length ? "text-golpe" : "text-ok"}`}>
                      {c.faltando.length ? `Falta: ${c.faltando.map((f) => EVIDENCIA[f].nome.toLowerCase()).join(", ")}` : `${c.evidencias} provas · pronto para contestar`}
                    </p>
                  )}
                </div>
                <Icone nome="seta" className="size-4 shrink-0 self-center text-tinta-3 transition group-hover:translate-x-0.5 group-hover:text-tinta" />
              </Cartao>
            </Link>
          ))}
        </div>
      )}
    </div>
  );
}
