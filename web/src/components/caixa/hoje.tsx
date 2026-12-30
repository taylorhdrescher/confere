"use client";

import { AnimatePresence, motion } from "motion/react";
import { useState } from "react";
import { Botao, Campo, estiloCampo, Modal, useAviso } from "@/components/ui";
import { ApiError, post } from "@/lib/api";
import { centavosDeTexto, hora, reais } from "@/lib/format";
import { DEVOLUCAO, SITUACAO } from "@/lib/rotulos";
import type { Devolucao, PixResumo } from "@/lib/types";

/** Os Pix de hoje, chegando ao vivo. Os "soltos" (pagos direto na chave) pedem para dizer de qual venda são. */
export function Hoje({ pix, atualizar, limiteCaixa }: { pix: PixResumo[]; atualizar: (p: PixResumo) => void; limiteCaixa: number }) {
  const [associando, setAssociando] = useState<PixResumo | null>(null);
  const [devolvendo, setDevolvendo] = useState<PixResumo | null>(null);
  const soltos = pix.filter((p) => p.solto);
  const total = pix.reduce((s, p) => s + p.valorCentavos, 0);

  return (
    <div className="mx-auto w-full max-w-5xl">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <p className="text-sm text-papel/50">Entrou hoje, confirmado pelo banco</p>
          <p className="num mt-1 font-display text-5xl font-extrabold tracking-tight">{reais(total)}</p>
        </div>
        <p className="text-sm text-papel/50">
          {pix.length} Pix · {soltos.length > 0 ? <span className="text-[#ffb020]">{soltos.length} sem venda</span> : "todos com venda"}
        </p>
      </div>

      {pix.length === 0 ? (
        <p className="mt-10 rounded-3xl border border-dashed border-noite-linha p-10 text-center text-papel/40">Nenhum Pix hoje ainda.</p>
      ) : (
        <ul className="mt-8 divide-y divide-noite-linha overflow-hidden rounded-3xl bg-noite-2 ring-1 ring-noite-linha">
          <AnimatePresence initial={false}>
            {pix.map((p) => (
              <motion.li
                key={p.id}
                layout
                initial={{ opacity: 0, backgroundColor: "rgba(198,255,58,0.25)" }}
                animate={{ opacity: 1, backgroundColor: "rgba(198,255,58,0)" }}
                transition={{ duration: 1.2 }}
                className="flex flex-wrap items-center gap-x-4 gap-y-2 px-5 py-4"
              >
                <span className="num w-12 font-mono text-sm text-papel/45">{hora(p.recebidoEm)}</span>
                <span className="num w-28 font-display text-lg font-bold">{reais(p.valorCentavos)}</span>
                <span className="min-w-0 flex-1">
                  <span className="block truncate">{p.pagador}</span>
                  <span className="block truncate text-xs text-papel/40">
                    {p.venda ?? (p.origem === "Cobranca" ? "pelo QR do caixa" : "direto na chave")} · final <span className="font-mono">{p.endToEndFinal}</span>
                  </span>
                </span>
                <span className="flex items-center gap-1.5 text-xs text-papel/60">
                  <span className={`size-1.5 rounded-full ${SITUACAO[p.situacao].cor}`} />
                  {SITUACAO[p.situacao].texto}
                </span>
                <span className="flex gap-1.5">
                  {p.solto && (
                    <button onClick={() => setAssociando(p)} className="rounded-full bg-[#ffb020] px-3 py-1.5 text-xs font-bold text-tinta">
                      Dizer a venda
                    </button>
                  )}
                  {p.situacao !== "Devolvido" && p.situacao !== "Bloqueado" && (
                    <button onClick={() => setDevolvendo(p)} className="rounded-full px-3 py-1.5 text-xs font-semibold text-papel/70 ring-1 ring-noite-linha hover:text-papel">
                      Devolver
                    </button>
                  )}
                </span>
              </motion.li>
            ))}
          </AnimatePresence>
        </ul>
      )}

      <Associar pix={associando} fechar={() => setAssociando(null)} atualizar={atualizar} />
      <Devolver pix={devolvendo} fechar={() => setDevolvendo(null)} limiteCaixa={limiteCaixa} />
    </div>
  );
}

function Associar({ pix, fechar, atualizar }: { pix: PixResumo | null; fechar: () => void; atualizar: (p: PixResumo) => void }) {
  const avisar = useAviso();
  const [venda, setVenda] = useState("");
  const [carregando, setCarregando] = useState(false);

  async function salvar(e: React.FormEvent) {
    e.preventDefault();
    if (!pix) return;
    setCarregando(true);
    try {
      atualizar(await post<PixResumo>(`/api/recebimentos/${pix.id}/associar`, { venda }));
      avisar("Venda anotada.");
      setVenda("");
      fechar();
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para salvar.", "erro");
    } finally {
      setCarregando(false);
    }
  }

  return (
    <Modal aberto={pix !== null} fechar={fechar} titulo="De qual venda é este Pix?">
      {pix && (
        <form onSubmit={salvar} className="space-y-4">
          <p className="text-sm text-tinta-2">
            {reais(pix.valorCentavos)} de {pix.pagador}, às {hora(pix.recebidoEm)}. Pagou direto na chave, sem o QR do caixa. Anotar a venda ajuda se um dia vier um MED.
          </p>
          <Campo rotulo="O que foi vendido">{(p) => <input {...p} required minLength={2} maxLength={140} value={venda} onChange={(e) => setVenda(e.target.value)} placeholder="ex.: encomenda de 2 cestas, retirada no balcão" className={estiloCampo} />}</Campo>
          <Botao type="submit" carregando={carregando} className="w-full">Salvar</Botao>
        </form>
      )}
    </Modal>
  );
}

function Devolver({ pix, fechar, limiteCaixa }: { pix: PixResumo | null; fechar: () => void; limiteCaixa: number }) {
  const avisar = useAviso();
  const [valor, setValor] = useState("");
  const [motivo, setMotivo] = useState("");
  const [carregando, setCarregando] = useState(false);
  const [feita, setFeita] = useState<Devolucao | null>(null);
  const centavos = centavosDeTexto(valor) || (pix?.valorCentavos ?? 0);

  function sair() {
    setValor("");
    setMotivo("");
    setFeita(null);
    fechar();
  }

  async function pedir(e: React.FormEvent) {
    e.preventDefault();
    if (!pix) return;
    setCarregando(true);
    try {
      setFeita(await post<Devolucao>(`/api/recebimentos/${pix.id}/devolucoes`, { valorCentavos: centavos, motivo }));
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para pedir a devolução.", "erro");
    } finally {
      setCarregando(false);
    }
  }

  return (
    <Modal aberto={pix !== null} fechar={sair} titulo={feita ? DEVOLUCAO[feita.status].texto : "Devolver pela própria transação"}>
      {pix && feita ? (
        <div className="space-y-4">
          <p className="text-tinta-2">
            {feita.status === "AguardandoAprovacao"
              ? `Passa do seu limite de ${reais(limiteCaixa)}: o dono precisa aprovar. Ele já recebeu o pedido.`
              : `O banco vai devolver ${reais(feita.valorCentavos)} para ${pix.pagador}, na conta de onde o Pix saiu.`}
          </p>
          <Botao onClick={sair} className="w-full">Pronto</Botao>
        </div>
      ) : (
        pix && (
          <form onSubmit={pedir} className="space-y-4">
            <div className="rounded-2xl bg-papel-2 p-4 text-sm">
              <p className="font-semibold">Para: {pix.pagador}, na mesma conta que pagou.</p>
              <p className="mt-1 text-tinta-2">Não existe campo para outra chave. “Devolve nessa outra conta” é o golpe do falso estorno.</p>
            </div>
            <Campo rotulo="Valor" dica={`O Pix foi de ${reais(pix.valorCentavos)}. Seu limite sem o dono: ${reais(limiteCaixa)}.`}>
              {(p) => (
                <input
                  {...p}
                  inputMode="numeric"
                  value={(centavos / 100).toLocaleString("pt-BR", { style: "currency", currency: "BRL" })}
                  onChange={(e) => setValor(e.target.value)}
                  className={`${estiloCampo} num`}
                />
              )}
            </Campo>
            <Campo rotulo="Motivo">{(p) => <input {...p} required minLength={3} maxLength={140} value={motivo} onChange={(e) => setMotivo(e.target.value)} placeholder="ex.: cliente pagou duas vezes" className={estiloCampo} />}</Campo>
            <Botao type="submit" carregando={carregando} className="w-full">Pedir devolução de {reais(centavos)}</Botao>
          </form>
        )
      )}
    </Modal>
  );
}
