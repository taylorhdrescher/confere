"use client";

import { motion } from "motion/react";
import { useState } from "react";

const PRAZO = 80;
const ANTES = 30;

/**
 * Régua do prazo do MED: arraste os dias desde a devolução e veja o que
 * ainda dá para fazer. Até 31/08/2026 eram 30 dias; desde 01/09/2026 são 80.
 */
export function PrazoMed() {
  const [dia, setDia] = useState(12);
  const restam = PRAZO - dia;
  const fase = restam > 30 ? "folga" : restam > 7 ? "aperta" : "urgente";
  const raio = 54;
  const volta = 2 * Math.PI * raio;

  return (
    <div className="grid items-center gap-8 md:grid-cols-[auto_minmax(0,1fr)] md:gap-12">
      <div className="relative mx-auto size-56">
        <svg viewBox="0 0 120 120" className="size-full -rotate-90">
          <circle cx="60" cy="60" r={raio} fill="none" stroke="rgb(255 255 255 / 0.08)" strokeWidth="9" />
          <motion.circle
            cx="60"
            cy="60"
            r={raio}
            fill="none"
            strokeWidth="9"
            strokeLinecap="round"
            className={fase === "folga" ? "stroke-sinal" : fase === "aperta" ? "stroke-[#ffb020]" : "stroke-golpe"}
            strokeDasharray={volta}
            animate={{ strokeDashoffset: volta * (dia / PRAZO) }}
            transition={{ type: "spring", damping: 26, stiffness: 160 }}
          />
          {/* Onde terminava o prazo antigo (30 dias) */}
          <line
            x1="60"
            y1="2"
            x2="60"
            y2="14"
            stroke="rgb(255 255 255 / 0.5)"
            strokeWidth="1.5"
            transform={`rotate(${(ANTES / PRAZO) * 360} 60 60)`}
          />
        </svg>
        <div className="absolute inset-0 grid place-items-center text-center">
          <div>
            <p className="num font-display text-6xl font-extrabold leading-none text-papel">{restam}</p>
            <p className="mt-1 text-xs text-papel/60">{restam === 1 ? "dia para contestar" : "dias para contestar"}</p>
          </div>
        </div>
      </div>

      <div className="text-papel">
        <label htmlFor="dias-med" className="text-sm text-papel/70">
          Dias desde que o banco devolveu o dinheiro ao pagador: <strong className="num text-papel">{dia}</strong>
        </label>
        <input
          id="dias-med"
          type="range"
          min={0}
          max={PRAZO}
          value={dia}
          onChange={(e) => setDia(Number(e.target.value))}
          className="mt-3 w-full accent-[var(--color-sinal)]"
        />
        <div className="mt-1 flex justify-between text-[11px] text-papel/45">
          <span>devolução</span>
          <span className={dia > ANTES ? "text-papel/70" : ""}>30 dias (regra antiga)</span>
          <span>80 dias</span>
        </div>
        <motion.p key={fase} initial={{ opacity: 0 }} animate={{ opacity: 1 }} className="mt-6 text-lg leading-snug">
          {dia > ANTES && <span className="mb-2 block text-sm text-sinal">Pela regra antiga, este caso já estaria perdido.</span>}
          {fase === "folga" && "Dá tempo. Junte a nota da venda e a prova da entrega enquanto a memória está fresca."}
          {fase === "aperta" && "O prazo está apertando: o Confere já está avisando o dono todos os dias."}
          {fase === "urgente" && (restam === 0 ? "Último dia. Sem contestação hoje, o dinheiro não volta." : "Urgente: conteste esta semana com o dossiê pronto.")}
        </motion.p>
      </div>
    </div>
  );
}
