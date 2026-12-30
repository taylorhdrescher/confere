"use client";

import { AnimatePresence, motion } from "motion/react";
import { useState } from "react";
import { Girando } from "@/components/ui";
import { ApiError, post } from "@/lib/api";
import { centavosDeTexto, hora, reais } from "@/lib/format";
import type { Conferencia } from "@/lib/types";

const VISUAL: Record<Conferencia["resultado"], { titulo: string; fundo: string }> = {
  Confirmado: { titulo: "PODE ENTREGAR", fundo: "bg-sinal text-tinta" },
  ValorNaoConfere: { titulo: "VALOR NÃO CONFERE", fundo: "bg-golpe text-white" },
  NaoEncontrado: { titulo: "NÃO ENTREGUE", fundo: "bg-golpe text-white" },
  Indisponivel: { titulo: "FALE COM O DONO", fundo: "bg-[#ffb020] text-tinta" },
  CodigoInvalido: { titulo: "CÓDIGO INCOMPLETO", fundo: "bg-noite-3 text-papel" },
};

/**
 * O cliente diz "já paguei" e mostra a tela do celular. O caixa digita o
 * final do ID da transação: o Confere procura nos Pix que o BANCO avisou.
 */
export function Conferir() {
  const [codigo, setCodigo] = useState("");
  const [valor, setValor] = useState("");
  const [resultado, setResultado] = useState<Conferencia | null>(null);
  const [carregando, setCarregando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const limpo = codigo.replace(/[^a-zA-Z0-9]/g, "");

  async function conferir(e: React.FormEvent) {
    e.preventDefault();
    setCarregando(true);
    setErro(null);
    setResultado(null);
    try {
      const centavos = centavosDeTexto(valor);
      setResultado(await post<Conferencia>("/api/conferir", { codigo: limpo, valorCentavos: centavos || null }));
    } catch (e) {
      setErro(e instanceof ApiError ? e.message : "Não deu para conferir.");
    } finally {
      setCarregando(false);
    }
  }

  function outro() {
    setResultado(null);
    setCodigo("");
    setValor("");
  }

  const v = resultado ? VISUAL[resultado.resultado] : null;

  return (
    <div className="mx-auto grid w-full max-w-5xl gap-10 lg:grid-cols-2 lg:gap-16">
      <form onSubmit={conferir} className="space-y-6">
        <div>
          <p className="font-display text-4xl font-extrabold leading-[0.95] tracking-tight sm:text-5xl">O cliente diz que já pagou?</p>
          <p className="mt-3 text-papel/60">Peça o comprovante e digite os <strong className="text-papel">8 últimos caracteres</strong> do “ID da transação” (ou ele inteiro).</p>
        </div>
        <label className="block">
          <span className="text-sm text-papel/50">ID da transação</span>
          <input
            value={codigo}
            onChange={(e) => setCodigo(e.target.value.slice(0, 40))}
            autoFocus
            autoComplete="off"
            spellCheck={false}
            placeholder="ex.: 07FGZFPR"
            className="mt-2 w-full rounded-2xl border border-noite-linha bg-noite-2 px-5 py-4 font-mono text-2xl uppercase tracking-[0.2em] text-papel outline-none placeholder:text-papel/20 focus:border-sinal/60"
          />
          <span className="num mt-1 block text-xs text-papel/35">{limpo.length} de 8 no mínimo</span>
        </label>
        <label className="block">
          <span className="text-sm text-papel/50">Valor que aparece no comprovante</span>
          <div className="mt-2 flex items-center rounded-2xl border border-noite-linha bg-noite-2 px-5 focus-within:border-sinal/60">
            <span className="text-papel/40">R$</span>
            <input
              inputMode="numeric"
              value={valor ? (centavosDeTexto(valor) / 100).toLocaleString("pt-BR", { minimumFractionDigits: 2 }) : ""}
              onChange={(e) => setValor(e.target.value)}
              placeholder="0,00"
              className="num w-full bg-transparent px-3 py-4 text-2xl text-papel outline-none placeholder:text-papel/20"
            />
          </div>
          <span className="mt-1 block text-xs text-papel/35">Com o valor, o Confere pega também o comprovante editado.</span>
        </label>
        <button
          type="submit"
          disabled={limpo.length < 8 || carregando}
          className="flex h-16 w-full items-center justify-center gap-2 rounded-2xl bg-papel font-display text-xl font-bold text-tinta transition hover:bg-papel-2 active:scale-[0.98] disabled:opacity-30"
        >
          {carregando && <Girando />} Conferir no banco
        </button>
        {erro && <p role="alert" className="text-sm text-golpe-2">{erro}</p>}
      </form>

      <div className="relative min-h-80">
        <AnimatePresence mode="wait">
          {resultado && v ? (
            <motion.div
              key={resultado.resultado + resultado.mensagem}
              initial={{ scale: 0.94, opacity: 0, y: 10 }}
              animate={{ scale: 1, opacity: 1, y: 0 }}
              exit={{ opacity: 0 }}
              transition={{ type: "spring", damping: 18, stiffness: 240 }}
              className={`flex h-full min-h-80 flex-col justify-between rounded-[2rem] p-7 ${v.fundo}`}
              role="status"
            >
              <p className="font-display text-[clamp(2.6rem,5vw,4rem)] font-extrabold leading-[0.9] tracking-tight">{v.titulo}</p>
              <div>
                {resultado.pix && (
                  <p className="num font-display text-3xl font-bold">
                    {reais(resultado.pix.valorCentavos)} <span className="text-base font-medium opacity-70">às {hora(resultado.pix.recebidoEm)}</span>
                  </p>
                )}
                <p className="mt-2 text-lg leading-snug">{resultado.mensagem}</p>
                <button type="button" onClick={outro} className="mt-6 rounded-full bg-tinta/90 px-5 py-2.5 text-sm font-semibold text-papel">
                  Conferir outro
                </button>
              </div>
            </motion.div>
          ) : (
            <motion.div key="vazio" initial={{ opacity: 0 }} animate={{ opacity: 1 }} className="grid h-full min-h-80 place-items-center rounded-[2rem] border border-dashed border-noite-linha p-8 text-center text-papel/40">
              <p className="max-w-xs text-sm">
                O print do cliente não prova nada: qualquer um edita. Quem prova é o banco da loja, e é com ele que o Confere confere.
              </p>
            </motion.div>
          )}
        </AnimatePresence>
      </div>
    </div>
  );
}
