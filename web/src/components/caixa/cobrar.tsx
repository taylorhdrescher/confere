"use client";

import { AnimatePresence, motion } from "motion/react";
import { useEffect, useState } from "react";
import { Icone } from "@/components/icones";
import { QrPix } from "@/components/qr";
import { Girando, useAviso } from "@/components/ui";
import { ApiError, post } from "@/lib/api";
import { centavosDeTexto, reais, reaisSemSimbolo } from "@/lib/format";
import type { Cobranca } from "@/lib/types";

const TECLAS = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "00", "0", "⌫"];

/**
 * Tela de cobrar: o caixa digita o valor no teclado (como na maquininha),
 * gera o QR e espera. Quem avisa que pagou é o banco, pelo tempo real.
 */
export function Cobrar({ cobranca, setCobranca, demo }: { cobranca: Cobranca | null; setCobranca: (c: Cobranca | null) => void; demo: boolean }) {
  const avisar = useAviso();
  const [digitos, setDigitos] = useState("");
  const [descricao, setDescricao] = useState("");
  const [gerando, setGerando] = useState(false);
  const centavos = centavosDeTexto(digitos);

  // Teclado físico também funciona (caixa com teclado USB).
  useEffect(() => {
    if (cobranca) return;
    const tecla = (e: KeyboardEvent) => {
      if ((e.target as HTMLElement)?.tagName === "INPUT") return;
      if (/^\d$/.test(e.key)) setDigitos((d) => (d + e.key).slice(0, 8));
      else if (e.key === "Backspace") setDigitos((d) => d.slice(0, -1));
      else if (e.key === "Enter") document.getElementById("gerar-qr")?.click();
    };
    window.addEventListener("keydown", tecla);
    return () => window.removeEventListener("keydown", tecla);
  }, [cobranca]);

  function apertar(t: string) {
    if (t === "⌫") setDigitos((d) => d.slice(0, -1));
    else setDigitos((d) => (d + t).replace(/^0+/, "").slice(0, 8));
  }

  async function gerar() {
    if (centavos <= 0) return;
    setGerando(true);
    try {
      const c = await post<Cobranca>("/api/cobrancas", { valorCentavos: centavos, descricao: descricao || null });
      setCobranca(c);
      setDigitos("");
      setDescricao("");
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para gerar o QR.", "erro");
    } finally {
      setGerando(false);
    }
  }

  if (cobranca) return <Esperando cobranca={cobranca} setCobranca={setCobranca} demo={demo} />;

  return (
    <div className="mx-auto grid w-full max-w-5xl gap-8 lg:grid-cols-[minmax(0,1fr)_22rem] lg:items-center lg:gap-14">
      <div>
        <p className="text-sm text-papel/50">Quanto cobrar</p>
        <p className="num mt-2 flex items-baseline gap-3 font-display font-extrabold tracking-tight" aria-live="polite">
          <span className="text-3xl text-papel/40 sm:text-4xl">R$</span>
          <span className={`text-[clamp(4rem,11vw,7.5rem)] leading-none ${centavos ? "text-papel" : "text-papel/25"}`}>{reaisSemSimbolo(centavos)}</span>
        </p>
        <label className="mt-8 block max-w-md">
          <span className="text-sm text-papel/50">O que é (opcional, ajuda no MED)</span>
          <input
            value={descricao}
            onChange={(e) => setDescricao(e.target.value.slice(0, 80))}
            placeholder="ex.: 2 queijos e 1 café"
            className="mt-2 w-full rounded-2xl border border-noite-linha bg-noite-2 px-4 py-3 text-papel outline-none placeholder:text-papel/25 focus:border-sinal/60"
          />
        </label>
      </div>

      <div>
        <div className="grid grid-cols-3 gap-2.5">
          {TECLAS.map((t) => (
            <button
              key={t}
              type="button"
              onClick={() => apertar(t)}
              aria-label={t === "⌫" ? "Apagar" : t}
              className="num h-16 rounded-2xl bg-noite-2 font-display text-2xl font-semibold text-papel ring-1 ring-noite-linha transition hover:bg-noite-3 active:scale-95 sm:h-[4.5rem]"
            >
              {t}
            </button>
          ))}
        </div>
        <button
          id="gerar-qr"
          type="button"
          onClick={gerar}
          disabled={centavos <= 0 || gerando}
          className="mt-3 flex h-16 w-full items-center justify-center gap-2 rounded-2xl bg-sinal font-display text-xl font-bold text-tinta transition hover:bg-sinal-2 active:scale-[0.98] disabled:opacity-30"
        >
          {gerando ? <Girando /> : <Icone nome="qr" />}
          Gerar QR {centavos > 0 && reais(centavos)}
        </button>
      </div>
    </div>
  );
}

function Esperando({ cobranca, setCobranca, demo }: { cobranca: Cobranca; setCobranca: (c: Cobranca | null) => void; demo: boolean }) {
  const avisar = useAviso();
  const [agora, setAgora] = useState(() => Date.now());
  useEffect(() => {
    const id = setInterval(() => setAgora(Date.now()), 1000);
    return () => clearInterval(id);
  }, []);
  const restam = Math.max(0, Math.round((new Date(cobranca.expiraEm).getTime() - agora) / 1000));
  const vencida = restam === 0 || cobranca.status === "Expirada";
  const cancelada = cobranca.status === "Cancelada";

  async function cancelar() {
    try {
      setCobranca(await post<Cobranca>(`/api/cobrancas/${cobranca.id}/cancelar`));
      setCobranca(null);
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para cancelar.", "erro");
    }
  }

  async function copiar() {
    await navigator.clipboard.writeText(cobranca.copiaECola);
    avisar("Código Pix copiado.");
  }

  return (
    <div className="mx-auto grid w-full max-w-5xl items-center gap-10 lg:grid-cols-[auto_minmax(0,1fr)] lg:gap-16">
      <motion.div
        initial={{ scale: 0.9, opacity: 0, rotate: -2 }}
        animate={{ scale: 1, opacity: 1, rotate: 0 }}
        transition={{ type: "spring", damping: 18, stiffness: 200 }}
        className="relative mx-auto rounded-[2rem] bg-cartao p-6 text-tinta shadow-[0_30px_80px_-30px_rgb(198_255_58/0.35)]"
      >
        <QrPix codigo={cobranca.copiaECola} className={`size-64 sm:size-72 ${vencida || cancelada ? "opacity-15 blur-[2px]" : ""}`} />
        {(vencida || cancelada) && (
          <p className="absolute inset-0 grid place-items-center font-display text-2xl font-bold">{cancelada ? "Cancelada" : "Venceu"}</p>
        )}
        <p className="num mt-4 text-center font-display text-3xl font-extrabold">{reais(cobranca.valorCentavos)}</p>
        {cobranca.descricao && <p className="mt-1 text-center text-sm text-tinta-3">{cobranca.descricao}</p>}
      </motion.div>

      <div>
        <AnimatePresence mode="wait">
          {vencida ? (
            <motion.div key="vencida" initial={{ opacity: 0 }} animate={{ opacity: 1 }}>
              <p className="font-display text-4xl font-bold">O QR venceu.</p>
              <p className="mt-2 text-papel/60">Se o cliente pagar agora, o Pix entra na conta e aparece em “Hoje”, mas confira antes de entregar.</p>
            </motion.div>
          ) : (
            <motion.div key="esperando" initial={{ opacity: 0 }} animate={{ opacity: 1 }}>
              <p className="flex items-center gap-3 text-sm text-papel/60">
                <span className="relative flex size-3">
                  <span className="absolute inline-flex size-full animate-ping rounded-full bg-sinal opacity-60" />
                  <span className="relative inline-flex size-3 rounded-full bg-sinal" />
                </span>
                Esperando o banco avisar
              </p>
              <p className="mt-4 font-display text-[clamp(2.4rem,5vw,3.6rem)] font-extrabold leading-[0.95] tracking-tight">
                Peça para o cliente ler o QR.
              </p>
              <p className="mt-4 max-w-md text-papel/60">Não precisa olhar o comprovante: quando o dinheiro entrar na conta da loja, esta tela fica verde sozinha.</p>
              <p className="num mt-6 font-mono text-sm text-papel/45">
                vence em {Math.floor(restam / 60)}:{String(restam % 60).padStart(2, "0")}
              </p>
            </motion.div>
          )}
        </AnimatePresence>

        <div className="mt-8 flex flex-wrap gap-2">
          {demo && !vencida && !cancelada && (
            <a
              href={`/pagar?codigo=${encodeURIComponent(cobranca.copiaECola)}`}
              target="_blank"
              rel="noreferrer"
              className="inline-flex min-h-11 items-center gap-2 rounded-full bg-papel px-5 text-sm font-semibold text-tinta hover:bg-papel-2"
            >
              <Icone nome="celular" className="size-4" /> Pagar no celular do cliente ↗
            </a>
          )}
          <button onClick={copiar} className="inline-flex min-h-11 items-center gap-2 rounded-full px-5 text-sm font-semibold text-papel ring-1 ring-noite-linha hover:bg-noite-2">
            <Icone nome="copiar" className="size-4" /> Copiar código
          </button>
          {!vencida && !cancelada ? (
            <button onClick={cancelar} className="inline-flex min-h-11 items-center rounded-full px-5 text-sm font-semibold text-papel/60 hover:text-papel">
              Cancelar
            </button>
          ) : (
            <button onClick={() => setCobranca(null)} className="inline-flex min-h-11 items-center rounded-full bg-sinal px-5 text-sm font-bold text-tinta">
              Nova cobrança
            </button>
          )}
        </div>
        {demo && <p className="mt-4 max-w-md text-xs text-papel/35">É um QR de demonstração: a chave é inventada. Pague pelo celular do cliente, que usa um banco de mentira.</p>}
      </div>
    </div>
  );
}
