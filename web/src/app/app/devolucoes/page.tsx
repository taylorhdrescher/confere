"use client";

import { useState } from "react";
import { Botao, Campo, Cartao, Erro, Esqueleto, estiloCampo, Modal, Titulo, useAviso, Vazio } from "@/components/ui";
import { ApiError, post } from "@/lib/api";
import { e2eCurto, quando, reais } from "@/lib/format";
import { DEVOLUCAO } from "@/lib/rotulos";
import { useSessao } from "@/lib/sessao";
import { useTempoReal } from "@/lib/tempo-real";
import { useApi } from "@/lib/use-api";
import type { Devolucao } from "@/lib/types";

export default function PaginaDevolucoes() {
  const { eu } = useSessao();
  const avisar = useAviso();
  const { dados, erro, recarregar } = useApi<Devolucao[]>("/api/devolucoes");
  const [recusando, setRecusando] = useState<Devolucao | null>(null);
  const [motivo, setMotivo] = useState("");
  const [ocupado, setOcupado] = useState<number | null>(null);
  useTempoReal({ devolucao: () => recarregar() }, recarregar);

  async function aprovar(d: Devolucao) {
    setOcupado(d.id);
    try {
      await post(`/api/devolucoes/${d.id}/aprovar`);
      avisar(`Aprovada: ${reais(d.valorCentavos)} voltam para ${d.pix.pagador}.`);
      recarregar();
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para aprovar.", "erro");
    } finally {
      setOcupado(null);
    }
  }

  async function recusar(e: React.FormEvent) {
    e.preventDefault();
    if (!recusando) return;
    setOcupado(recusando.id);
    try {
      await post(`/api/devolucoes/${recusando.id}/recusar`, { motivo });
      avisar("Devolução recusada. O valor volta a ficar livre.");
      setRecusando(null);
      setMotivo("");
      recarregar();
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para recusar.", "erro");
    } finally {
      setOcupado(null);
    }
  }

  if (erro) return <Erro mensagem={erro.message} tentar={recarregar} />;
  const esperando = dados?.filter((d) => d.status === "AguardandoAprovacao") ?? [];
  const resto = dados?.filter((d) => d.status !== "AguardandoAprovacao") ?? [];

  return (
    <div>
      <Titulo sobre={`O caixa devolve sozinho até ${reais(eu.loja.limiteDevolucaoCaixaCentavos)}`} titulo="Devoluções" />

      <div className="mb-8 rounded-3xl border border-linha bg-cartao p-5 text-sm text-tinta-2">
        <strong className="text-tinta">Por que só pela própria transação?</strong> No golpe do falso estorno, a pessoa paga e pede a devolução “para outra chave”.
        Aqui não existe esse campo: o dinheiro só volta para a conta de onde saiu, pelo ID do Pix original.
      </div>

      {!dados ? (
        <Esqueleto className="h-64" />
      ) : (
        <>
          <h2 className="font-display text-2xl font-semibold">Esperando você</h2>
          {esperando.length === 0 ? (
            <p className="mt-3 text-sm text-tinta-3">Nada para aprovar.</p>
          ) : (
            <div className="mt-4 grid gap-3 lg:grid-cols-2">
              {esperando.map((d) => (
                <Cartao key={d.id} className="border-alerta/40 p-5">
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <p className="num font-display text-3xl font-bold">{reais(d.valorCentavos)}</p>
                      <p className="text-sm text-tinta-2">
                        de um Pix de {reais(d.pix.valorCentavos)} · {d.pix.pagador}
                      </p>
                    </div>
                    <span className="rounded-full bg-alerta-suave px-2.5 py-1 text-xs font-semibold text-alerta">{quando(d.solicitadaEm)}</span>
                  </div>
                  <p className="mt-4 rounded-2xl bg-papel-2 px-4 py-3 text-sm">
                    “{d.motivo}” <span className="text-tinta-3">· {d.solicitadaPor}</span>
                  </p>
                  <p className="mt-2 font-mono text-xs text-tinta-3">Pix {e2eCurto(d.pix.endToEndFinal)}</p>
                  <div className="mt-4 flex gap-2">
                    <Botao variante="ok" carregando={ocupado === d.id} onClick={() => aprovar(d)}>Aprovar e devolver</Botao>
                    <Botao variante="secundario" disabled={ocupado === d.id} onClick={() => setRecusando(d)}>Recusar</Botao>
                  </div>
                </Cartao>
              ))}
            </div>
          )}

          <h2 className="mt-12 font-display text-2xl font-semibold">Histórico</h2>
          {resto.length === 0 ? (
            <div className="mt-4">
              <Vazio titulo="Nenhuma devolução ainda" />
            </div>
          ) : (
            <Cartao className="mt-4 overflow-hidden">
              <ul className="divide-y divide-linha">
                {resto.map((d) => (
                  <li key={d.id} className="flex flex-wrap items-center gap-x-4 gap-y-1 px-5 py-3.5">
                    <span className="num w-24 font-display text-lg font-semibold">{reais(d.valorCentavos)}</span>
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-sm">{d.pix.pagador} · {d.motivo}</span>
                      <span className="block truncate text-xs text-tinta-3">
                        {quando(d.solicitadaEm)} · pedida por {d.solicitadaPor}
                        {d.decididaPor && ` · decidida por ${d.decididaPor}`}
                        {d.motivoRecusa && ` · “${d.motivoRecusa}”`}
                        {d.falha && ` · ${d.falha}`}
                      </span>
                    </span>
                    <span className="flex items-center gap-1.5 text-sm text-tinta-2">
                      <span className={`size-1.5 rounded-full ${DEVOLUCAO[d.status].cor}`} />
                      {DEVOLUCAO[d.status].texto}
                    </span>
                  </li>
                ))}
              </ul>
            </Cartao>
          )}
        </>
      )}

      <Modal aberto={recusando !== null} fechar={() => setRecusando(null)} titulo="Recusar a devolução">
        <form onSubmit={recusar} className="space-y-4">
          <p className="text-sm text-tinta-2">O caixa vê o motivo. O valor reservado volta a ficar livre no Pix.</p>
          <Campo rotulo="Motivo">{(p) => <input {...p} required minLength={3} maxLength={140} value={motivo} onChange={(e) => setMotivo(e.target.value)} placeholder="ex.: a troca já foi feita no balcão" className={estiloCampo} />}</Campo>
          <Botao type="submit" variante="perigo" carregando={recusando !== null && ocupado === recusando.id} className="w-full">Recusar</Botao>
        </form>
      </Modal>
    </div>
  );
}
