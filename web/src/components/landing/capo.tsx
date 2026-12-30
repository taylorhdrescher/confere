"use client";

import { AnimatePresence, motion } from "motion/react";
import { useEffect, useState } from "react";

type Linha = { id: number; tipo: string; status: "aplicado" | "esperando" | "duplicado"; nota: string };

/**
 * A caixa de entrada dos avisos do banco, encenada: um aviso chega fora de
 * ordem e espera; outro chega duas vezes e é contado uma só.
 */
const ROTEIRO: Omit<Linha, "id">[] = [
  { tipo: "pix.recebido", status: "aplicado", nota: "R$ 189,90 · Joana P. · assinatura ok" },
  { tipo: "med.bloqueio", status: "esperando", nota: "chegou antes da notificação: espera" },
  { tipo: "pix.recebido", status: "duplicado", nota: "o banco mandou de novo: contado 1 vez" },
  { tipo: "med.notificacao", status: "aplicado", nota: "caso aberto · o bloqueio que esperava foi aplicado" },
  { tipo: "devolucao.concluida", status: "aplicado", nota: "R$ 30,00 devolvidos pela própria transação" },
];

const COR = { aplicado: "text-sinal", esperando: "text-[#ffb020]", duplicado: "text-papel/45" };

export function CaixaDeEntrada() {
  const [linhas, setLinhas] = useState<Linha[]>([]);

  useEffect(() => {
    let n = 0;
    const id = setInterval(() => {
      // Guarda o número antes: o React pode rodar a função de atualização depois (e duas vezes em dev).
      const atual = n++;
      const passo = ROTEIRO[atual % ROTEIRO.length];
      setLinhas((l) => [{ ...passo, id: atual }, ...l.filter((x) => x.id !== atual)].slice(0, 5));
    }, 1700);
    return () => clearInterval(id);
  }, []);

  return (
    <div className="rounded-3xl bg-noite p-5 font-mono text-[12px] text-papel ring-1 ring-noite-linha">
      <div className="mb-3 flex items-center justify-between text-papel/40">
        <span>POST /api/webhooks/banco/…</span>
        <span>HMAC-SHA256</span>
      </div>
      <ul className="space-y-2">
        <AnimatePresence initial={false}>
          {linhas.map((l) => (
            <motion.li
              key={l.id}
              layout
              initial={{ opacity: 0, y: -12 }}
              animate={{ opacity: 1, y: 0 }}
              exit={{ opacity: 0 }}
              className="flex flex-wrap items-baseline gap-x-3 gap-y-0.5 rounded-xl bg-noite-2 px-3 py-2"
            >
              <span className={`w-20 shrink-0 ${COR[l.status]}`}>{l.status}</span>
              <span className="text-papel">{l.tipo}</span>
              <span className="basis-full text-papel/50 sm:basis-auto">{l.nota}</span>
            </motion.li>
          ))}
        </AnimatePresence>
      </ul>
    </div>
  );
}
