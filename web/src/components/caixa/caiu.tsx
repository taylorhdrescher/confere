"use client";

import { motion } from "motion/react";
import { useEffect } from "react";
import { hora, reais } from "@/lib/format";
import type { Cobranca } from "@/lib/types";

/** Um "plim" de duas notas, feito na hora (sem arquivo de áudio). */
export function tocarPlim() {
  try {
    const ctx = new AudioContext();
    [880, 1318.5].forEach((freq, i) => {
      const osc = ctx.createOscillator();
      const vol = ctx.createGain();
      osc.type = "sine";
      osc.frequency.value = freq;
      const t = ctx.currentTime + i * 0.13;
      vol.gain.setValueAtTime(0.0001, t);
      vol.gain.exponentialRampToValueAtTime(0.25, t + 0.02);
      vol.gain.exponentialRampToValueAtTime(0.0001, t + 0.5);
      osc.connect(vol).connect(ctx.destination);
      osc.start(t);
      osc.stop(t + 0.55);
    });
    setTimeout(() => ctx.close(), 1200);
  } catch {
    // navegador sem áudio: tudo bem
  }
}

/**
 * A tela inteira fica verde: o banco avisou que o dinheiro entrou.
 * Se entrou valor diferente do cobrado, fica âmbar e manda conferir.
 */
export function Caiu({ cobranca, fechar, som }: { cobranca: Cobranca; fechar: () => void; som: boolean }) {
  const diferente = cobranca.status === "Divergente";

  useEffect(() => {
    if (som) tocarPlim();
    const tecla = (e: KeyboardEvent) => (e.key === "Enter" || e.key === "Escape") && fechar();
    window.addEventListener("keydown", tecla);
    return () => window.removeEventListener("keydown", tecla);
  }, [fechar, som]);

  return (
    <motion.div
      role="alertdialog"
      aria-label={diferente ? "Entrou valor diferente" : "Pix caiu"}
      initial={{ clipPath: "circle(0% at 50% 60%)" }}
      animate={{ clipPath: "circle(150% at 50% 60%)" }}
      exit={{ opacity: 0 }}
      transition={{ duration: 0.55, ease: [0.2, 0.8, 0.2, 1] }}
      className={`fixed inset-0 z-50 flex flex-col justify-between p-6 sm:p-12 ${diferente ? "bg-[#ffb020] text-tinta" : "bg-sinal text-tinta"}`}
    >
      <p className="text-sm font-semibold uppercase tracking-[0.2em] opacity-60">
        {diferente ? "Atenção" : "Confirmado pelo banco da loja"} · {cobranca.pagaEm && hora(cobranca.pagaEm)}
      </p>
      <div>
        <motion.p
          initial={{ y: 40, opacity: 0 }}
          animate={{ y: 0, opacity: 1 }}
          transition={{ delay: 0.2, type: "spring", damping: 14 }}
          className="font-display text-[clamp(5rem,22vw,16rem)] font-extrabold leading-[0.8] tracking-[-0.05em]"
        >
          {diferente ? "CONFIRA" : "CAIU"}
        </motion.p>
        <motion.p initial={{ opacity: 0 }} animate={{ opacity: 1 }} transition={{ delay: 0.35 }} className="num mt-6 font-display text-[clamp(2rem,6vw,4rem)] font-bold leading-none">
          {reais(cobranca.valorRecebidoCentavos ?? cobranca.valorCentavos)}
        </motion.p>
        <motion.p initial={{ opacity: 0 }} animate={{ opacity: 1 }} transition={{ delay: 0.45 }} className="mt-3 text-xl">
          {diferente
            ? `Foram cobrados ${reais(cobranca.valorCentavos)}, mas entrou ${reais(cobranca.valorRecebidoCentavos ?? 0)}. Combine a diferença antes de entregar.`
            : <>de <strong>{cobranca.pagador}</strong> · pode entregar.</>}
        </motion.p>
      </div>
      <button
        autoFocus
        onClick={fechar}
        className="self-start rounded-full bg-tinta px-8 py-4 font-display text-lg font-bold text-papel transition hover:scale-[1.02] active:scale-95"
      >
        Próxima venda ↵
      </button>
    </motion.div>
  );
}
