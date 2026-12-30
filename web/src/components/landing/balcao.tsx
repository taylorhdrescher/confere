"use client";

import { AnimatePresence, motion } from "motion/react";
import { useEffect, useState } from "react";
import { Comprovante } from "@/components/comprovante";
import { reais } from "@/lib/format";

type Cena = {
  id: "real" | "falso" | "editado";
  botao: string;
  valorNoComprovante: number;
  valorQueEntrou: number | null;
  e2e: string;
  veredito: "caiu" | "golpe";
  titulo: string;
  explica: string;
};

const CENAS: Cena[] = [
  {
    id: "real",
    botao: "Pagou de verdade",
    valorNoComprovante: 189_90,
    valorQueEntrou: 189_90,
    e2e: "E9999999920270115173283kQ7tVb2Lm",
    veredito: "caiu",
    titulo: "CAIU",
    explica: "O banco da loja avisou: entrou R$ 189,90 de Joana P. Pode entregar.",
  },
  {
    id: "falso",
    botao: "Comprovante falso",
    valorNoComprovante: 640_00,
    valorQueEntrou: null,
    e2e: "E9999999520270115174107Xp2wQr9Kd",
    veredito: "golpe",
    titulo: "NÃO ENTREGUE",
    explica: "Nenhum Pix com esse código entrou na conta. O dono recebe um alerta agora.",
  },
  {
    id: "editado",
    botao: "Valor editado",
    valorNoComprovante: 389_90,
    valorQueEntrou: 38_99,
    e2e: "E9999999920270115175011mN4cHs8Pa",
    veredito: "golpe",
    titulo: "VALOR NÃO CONFERE",
    explica: "Esse Pix existe, mas entrou R$ 38,99. Alguém mexeu no comprovante.",
  },
];

/**
 * A cena do balcão: à esquerda o celular do cliente com o comprovante, à
 * direita a tela do caixa. Roda sozinha até a pessoa escolher uma cena.
 * (Tudo aqui é encenação; na demonstração é a API de verdade.)
 */
export function Balcao() {
  const [i, setI] = useState(0);
  const [fase, setFase] = useState<"mostra" | "confere" | "veredito">("mostra");
  const [auto, setAuto] = useState(true);
  const cena = CENAS[i];

  useEffect(() => {
    const t1 = setTimeout(() => setFase("confere"), 900);
    const t2 = setTimeout(() => setFase("veredito"), 2300);
    const t3 = auto ? setTimeout(() => {
      setFase("mostra");
      setI((x) => (x + 1) % CENAS.length);
    }, 6200) : undefined;
    return () => [t1, t2, t3].forEach((t) => t && clearTimeout(t));
  }, [i, auto]);

  function escolher(n: number) {
    setAuto(false);
    setFase("mostra");
    setI(n);
  }

  const caiu = cena.veredito === "caiu";

  return (
    <div className="relative">
      <div className="mb-4 flex flex-wrap gap-2" role="tablist" aria-label="Escolha o que o cliente faz">
        {CENAS.map((c, n) => (
          <button
            key={c.id}
            role="tab"
            aria-selected={n === i}
            onClick={() => escolher(n)}
            className={`rounded-full border px-3.5 py-1.5 text-xs font-semibold transition ${
              n === i ? "border-tinta bg-tinta text-papel" : "border-linha-forte bg-cartao text-tinta-2 hover:border-tinta"
            }`}
          >
            {c.botao}
          </button>
        ))}
      </div>

      <div className="grid grid-cols-[minmax(0,0.9fr)_minmax(0,1.1fr)] items-start gap-4 sm:gap-6">
        {/* O celular do cliente */}
        <div className="relative">
          <p className="mb-2 text-[11px] font-medium uppercase tracking-[0.18em] text-tinta-3">Celular do cliente</p>
          <div className="relative rounded-[2rem] border-[6px] border-tinta bg-papel-2 p-2 shadow-2xl">
            <AnimatePresence mode="wait">
              <motion.div
                key={cena.id}
                initial={{ y: 30, opacity: 0, rotate: -2 }}
                animate={{ y: 0, opacity: 1, rotate: 0 }}
                exit={{ y: -20, opacity: 0 }}
                transition={{ type: "spring", damping: 22, stiffness: 220 }}
                className="relative overflow-hidden"
              >
                <Comprovante
                  valorCentavos={cena.valorNoComprovante}
                  recebedor="Empório Boa Vista"
                  pagador={cena.id === "real" ? "Joana Silva Prado" : "Rogério A. Pacheco"}
                  banco="Banco Exemplo"
                  e2e={cena.e2e}
                  em="2027-01-15T17:32:00Z"
                  falso={!caiu}
                  className="text-[13px]"
                />
                {fase === "confere" && (
                  <div className="pointer-events-none absolute inset-x-0 top-0 h-[10%] animate-varrer bg-gradient-to-b from-transparent via-azul/25 to-transparent" />
                )}
              </motion.div>
            </AnimatePresence>
          </div>
        </div>

        {/* A tela do caixa */}
        <div>
          <p className="mb-2 text-[11px] font-medium uppercase tracking-[0.18em] text-tinta-3">Tela do caixa</p>
          <div className="relative aspect-[4/5] overflow-hidden rounded-[1.75rem] bg-noite p-5 text-papel shadow-2xl ring-1 ring-noite-linha sm:aspect-[5/6] sm:p-6">
            <div className="flex items-center justify-between text-[11px] text-papel/50">
              <span>Caixa 1 · Bianca</span>
              <span className="flex items-center gap-1.5">
                <span className="size-1.5 animate-pulsar rounded-full bg-sinal" /> ao vivo
              </span>
            </div>

            <AnimatePresence mode="wait">
              {fase !== "veredito" ? (
                <motion.div key="digitando" initial={{ opacity: 0 }} animate={{ opacity: 1 }} exit={{ opacity: 0 }} className="mt-8">
                  <p className="text-xs text-papel/50">Conferir comprovante</p>
                  <p className="mt-2 font-mono text-2xl tracking-[0.2em] text-papel sm:text-3xl">
                    {fase === "confere" ? cena.e2e.slice(-8) : "········"}
                    <span className="animate-pulsar text-sinal">▍</span>
                  </p>
                  <p className="mt-6 text-xs text-papel/50">Valor no comprovante</p>
                  <p className="num mt-1 text-xl font-semibold">{reais(cena.valorNoComprovante)}</p>
                  {fase === "confere" && (
                    <p className="mt-8 flex items-center gap-2 text-sm text-papel/70">
                      <span className="size-2 animate-ping rounded-full bg-azul" />
                      perguntando ao banco da loja…
                    </p>
                  )}
                </motion.div>
              ) : (
                <motion.div
                  key={`v-${cena.id}`}
                  initial={{ scale: 0.92, opacity: 0 }}
                  animate={{ scale: 1, opacity: 1 }}
                  exit={{ opacity: 0 }}
                  transition={{ type: "spring", damping: 16, stiffness: 260 }}
                  className={`absolute inset-3 flex flex-col justify-end rounded-[1.25rem] p-5 sm:p-6 ${caiu ? "bg-sinal text-tinta" : "bg-golpe text-white"}`}
                >
                  <p className="font-display text-[clamp(2rem,6vw,3.6rem)] font-extrabold leading-[0.9] tracking-tight">{cena.titulo}</p>
                  {cena.valorQueEntrou !== null && (
                    <p className="num mt-2 font-display text-2xl font-bold">{reais(cena.valorQueEntrou)}</p>
                  )}
                  <p className="mt-3 text-sm leading-snug opacity-85">{cena.explica}</p>
                </motion.div>
              )}
            </AnimatePresence>
          </div>
        </div>
      </div>
    </div>
  );
}
