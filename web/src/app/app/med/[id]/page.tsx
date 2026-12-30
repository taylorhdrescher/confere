"use client";

import Link from "next/link";
import { use, useState } from "react";
import { Icone } from "@/components/icones";
import { Botao, Campo, Cartao, Erro, Esqueleto, estiloCampo, useAviso } from "@/components/ui";
import { ApiError, post } from "@/lib/api";
import { dataBr, dataLonga, e2eEmBlocos, quando, reais } from "@/lib/format";
import { ALERTA, EVIDENCIA, MED, RESULTADO_MED } from "@/lib/rotulos";
import { useSessao } from "@/lib/sessao";
import { useApi } from "@/lib/use-api";
import type { CasoDetalhe, TipoEvidencia } from "@/lib/types";

const TIPOS = Object.keys(EVIDENCIA) as TipoEvidencia[];

export default function PaginaCaso({ params }: PageProps<"/app/med/[id]">) {
  const { id } = use(params);
  const avisar = useAviso();
  const { eu } = useSessao();
  const { dados: d, erro, recarregar } = useApi<CasoDetalhe>(`/api/med/${id}`);
  const [tipo, setTipo] = useState<TipoEvidencia>("Venda");
  const [descricao, setDescricao] = useState("");
  const [salvando, setSalvando] = useState(false);
  const [contestando, setContestando] = useState(false);

  if (erro) return <Erro mensagem={erro.message} tentar={recarregar} />;
  if (!d) return <Esqueleto className="h-[36rem]" />;
  const c = d.caso;
  const podeJuntar = c.status !== "Encerrado";
  const podeContestar = c.status === "Devolvido" && c.faltando.length === 0 && (c.diasParaContestar ?? -1) >= 0;

  async function juntar(e: React.FormEvent) {
    e.preventDefault();
    setSalvando(true);
    try {
      await post(`/api/med/${id}/evidencias`, { tipo, descricao });
      setDescricao("");
      const proximo = c.faltando.find((f) => f !== tipo);
      if (proximo) setTipo(proximo);
      recarregar();
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para salvar a prova.", "erro");
    } finally {
      setSalvando(false);
    }
  }

  async function contestar() {
    setContestando(true);
    try {
      await post(`/api/med/${id}/contestar`);
      avisar("Contestação enviada ao banco com o dossiê.");
      recarregar();
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para contestar.", "erro");
    } finally {
      setContestando(false);
    }
  }

  return (
    <div>
      <div className="nao-imprime mb-6 flex flex-wrap items-center justify-between gap-3">
        <Link href="/app/med" className="text-sm font-semibold text-tinta-2 hover:text-tinta">← Todos os casos</Link>
        <Botao variante="secundario" onClick={() => window.print()}>
          <Icone nome="impressora" className="size-4" /> Imprimir ou salvar em PDF
        </Botao>
      </div>

      <div className="grid gap-8 xl:grid-cols-[minmax(0,1fr)_24rem]">
        {/* ------------- o dossiê (é o que sai na impressão) */}
        <article className="imprime-limpo rounded-[2rem] border border-linha bg-cartao p-6 shadow-sm sm:p-10">
          <header className="flex flex-wrap items-start justify-between gap-4 border-b-2 border-tinta pb-5">
            <div>
              <p className="text-xs font-semibold uppercase tracking-[0.2em] text-tinta-3">Dossiê de contestação · MED</p>
              <h1 className="mt-2 font-display text-3xl font-bold tracking-tight sm:text-4xl">{d.loja}</h1>
              <p className="text-sm text-tinta-2">Chave Pix {d.lojaChave}</p>
            </div>
            <div className="text-right">
              <p className="num font-display text-4xl font-extrabold">{reais(c.valorPixCentavos)}</p>
              <p className="flex items-center justify-end gap-1.5 text-sm text-tinta-2">
                <span className={`size-1.5 rounded-full ${MED[c.status].cor}`} />
                {MED[c.status].texto}
                {c.resultado && ` · ${RESULTADO_MED[c.resultado]}`}
              </p>
            </div>
          </header>

          <Secao titulo="1. O Pix">
            <Linha rotulo="ID da transação (E2E)" valor={<span className="break-all font-mono">{e2eEmBlocos(d.pix.endToEndId)}</span>} />
            <Linha rotulo="Recebido em" valor={quando(d.pix.recebidoEm)} />
            <Linha rotulo="Pagador" valor={`${d.pix.pagadorNome} · ${d.pix.pagadorDocumento}${d.pix.pagadorBanco ? ` · ${d.pix.pagadorBanco}` : ""}`} />
            <Linha rotulo="Como pagou" valor={d.pix.origem === "Cobranca" ? `QR gerado no caixa${d.cobrancaCriadaEm ? ` às ${quando(d.cobrancaCriadaEm)}` : ""}` : "Direto na chave Pix da loja"} />
            <Linha rotulo="Comprovante conferido no caixa" valor={d.conferenciasDoComprovante ? `Sim, ${d.conferenciasDoComprovante} vez(es)` : "Não"} />
          </Secao>

          <Secao titulo="2. O pedido de devolução">
            <Linha rotulo="Notificação" valor={<span className="font-mono">{c.idNotificacao}</span>} />
            <Linha rotulo="Motivo alegado" valor={`“${c.motivo}”`} />
            <Linha rotulo="Aberto em" valor={quando(c.abertoEm)} />
            <Linha rotulo="Bloqueado / devolvido" valor={`${reais(c.bloqueadoCentavos)} / ${reais(c.devolvidoCentavos)}${c.devolvidoEm ? ` em ${dataBr(c.devolvidoEm)}` : ""}`} />
            <Linha rotulo="Prazo para contestar" valor={c.prazoContestacao ? `${dataLonga(c.prazoContestacao)} · ${d.regraPrazo}` : d.regraPrazo} />
          </Secao>

          <Secao titulo="3. A venda">
            <Linha rotulo="O que foi vendido" valor={d.venda ?? "não informado no caixa"} />
            <Linha rotulo="Quem atendeu" valor={d.atendente ?? "não informado"} />
          </Secao>

          <Secao titulo="4. Provas juntadas">
            {d.evidencias.length === 0 ? (
              <p className="text-sm text-tinta-3">Nenhuma prova ainda.</p>
            ) : (
              <ol className="space-y-3">
                {d.evidencias.map((e, i) => (
                  <li key={e.id} className="grid grid-cols-[1.5rem_1fr] gap-2 text-sm">
                    <span className="num font-semibold text-tinta-3">{i + 1}.</span>
                    <div>
                      <p className="font-semibold">{EVIDENCIA[e.tipo].nome}</p>
                      <p className="leading-relaxed">{e.descricao}</p>
                      <p className="text-xs text-tinta-3">
                        {e.criadaPor}, {quando(e.criadaEm)}
                      </p>
                    </div>
                  </li>
                ))}
              </ol>
            )}
          </Secao>

          {d.alertas.length > 0 && (
            <Secao titulo="5. Sinais registrados neste Pix">
              <ul className="space-y-1 text-sm">
                {d.alertas.map((a) => (
                  <li key={a.id}>
                    <strong>{ALERTA[a.codigo]}</strong> ({quando(a.criadoEm)}): {a.mensagem}
                  </li>
                ))}
              </ul>
            </Secao>
          )}

          <footer className="mt-8 border-t border-dashed border-linha-forte pt-4 text-xs text-tinta-3">
            {d.contestadoEm ? `Contestado por ${d.contestadoPor} em ${quando(d.contestadoEm)}.` : "Ainda não contestado."} Gerado pelo Confere a partir dos avisos assinados do banco da loja.
          </footer>
        </article>

        {/* ------------- o que fazer */}
        <aside className="nao-imprime space-y-4">
          {c.status === "Devolvido" && c.diasParaContestar !== null && (
            <Cartao className={`p-5 ${c.diasParaContestar <= 10 ? "border-golpe/40 bg-golpe-suave/60" : ""}`}>
              <p className="text-xs uppercase tracking-wider text-tinta-3">Prazo</p>
              <p className="num mt-1 font-display text-5xl font-extrabold">
                {c.diasParaContestar} <span className="text-xl font-semibold">dias</span>
              </p>
              <p className="text-sm text-tinta-2">para contestar, até {c.prazoContestacao && dataBr(c.prazoContestacao)}.</p>
            </Cartao>
          )}

          <Cartao className="p-5">
            <p className="font-display text-lg font-semibold">Para contestar</p>
            <ul className="mt-3 space-y-2 text-sm">
              {(["Venda", "Entrega"] as TipoEvidencia[]).map((t) => {
                const ok = !c.faltando.includes(t);
                return (
                  <li key={t} className="flex items-center gap-2">
                    <span className={`grid size-5 place-items-center rounded-full ${ok ? "bg-ok text-white" : "border-2 border-linha-forte"}`}>{ok && <Icone nome="check" className="size-3" />}</span>
                    {EVIDENCIA[t].nome}
                  </li>
                );
              })}
              <li className="flex items-center gap-2 text-tinta-3">
                <span className="grid size-5 place-items-center rounded-full border-2 border-dashed border-linha-forte" />
                Quem atendeu, conversa e outras provas (ajudam)
              </li>
            </ul>
            {eu.loja.demo && c.status !== "Encerrado" && (
              <p className="mt-4 rounded-xl bg-papel-2 px-3 py-2 text-xs text-tinta-2">
                Na demonstração, o banco de mentira decide a favor da loja quando o dossiê tem <strong>3 tipos de prova ou mais</strong>. Com só as 2 obrigatórias, ele recusa.
              </p>
            )}
            {c.status === "EmAnalise" && <p className="mt-4 text-xs text-tinta-3">O banco ainda está analisando. Já dá para juntar as provas; contestar só depois que ele devolver.</p>}
            {c.status === "Devolvido" && (
              <Botao variante={podeContestar ? "primario" : "secundario"} disabled={!podeContestar} carregando={contestando} onClick={contestar} className="mt-4 w-full">
                Contestar no banco
              </Botao>
            )}
          </Cartao>

          {podeJuntar && (
            <Cartao className="p-5">
              <form onSubmit={juntar} className="space-y-3">
                <p className="font-display text-lg font-semibold">Juntar uma prova</p>
                <div className="flex flex-wrap gap-1.5">
                  {TIPOS.map((t) => (
                    <button
                      key={t}
                      type="button"
                      onClick={() => setTipo(t)}
                      className={`rounded-full px-3 py-1.5 text-xs font-semibold transition ${tipo === t ? "bg-tinta text-papel" : "bg-papel-2 text-tinta-2 hover:text-tinta"} ${c.faltando.includes(t) && tipo !== t ? "ring-2 ring-golpe/40" : ""}`}
                    >
                      {EVIDENCIA[t].nome}
                    </button>
                  ))}
                </div>
                <Campo rotulo="Descreva" dica={`Exemplo: ${EVIDENCIA[tipo].exemplo}`}>
                  {(p) => <textarea {...p} required minLength={3} maxLength={500} rows={4} value={descricao} onChange={(e) => setDescricao(e.target.value)} className={`${estiloCampo} resize-none`} />}
                </Campo>
                <Botao type="submit" carregando={salvando} className="w-full">Juntar ao dossiê</Botao>
              </form>
            </Cartao>
          )}
        </aside>
      </div>
    </div>
  );
}

function Secao({ titulo, children }: { titulo: string; children: React.ReactNode }) {
  return (
    <section className="mt-7 break-inside-avoid">
      <h2 className="mb-3 text-xs font-bold uppercase tracking-[0.18em] text-tinta-3">{titulo}</h2>
      <div className="space-y-2">{children}</div>
    </section>
  );
}

function Linha({ rotulo, valor }: { rotulo: string; valor: React.ReactNode }) {
  return (
    <div className="grid gap-1 text-sm sm:grid-cols-[13rem_1fr] sm:gap-4">
      <span className="text-tinta-3">{rotulo}</span>
      <span>{valor}</span>
    </div>
  );
}
