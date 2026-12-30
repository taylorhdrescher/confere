"use client";

import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { Suspense, useEffect, useState } from "react";
import { Icone } from "@/components/icones";
import { Botao, Campo, Cartao, Erro, Esqueleto, estiloCampo, Modal, Titulo, useAviso, Vazio } from "@/components/ui";
import { ApiError, post } from "@/lib/api";
import { centavosDeTexto, e2eEmBlocos, quando, reais } from "@/lib/format";
import { ALERTA, DEVOLUCAO, GRAVIDADE, SITUACAO } from "@/lib/rotulos";
import { useApi } from "@/lib/use-api";
import type { DetalhePix, Pagina, Pix } from "@/lib/types";

const FILTROS = [
  { id: "", nome: "Todos" },
  { id: "soltos", nome: "Sem venda" },
  { id: "alertas", nome: "Com alerta" },
  { id: "med", nome: "Com MED" },
  { id: "bloqueados", nome: "Bloqueados" },
  { id: "devolvidos", nome: "Devolvidos" },
];

function Lista() {
  const router = useRouter();
  const caminho = usePathname();
  const params = useSearchParams();
  const filtro = params.get("filtro") ?? "";
  const pagina = Number(params.get("pagina") ?? "1");
  const buscaUrl = params.get("busca") ?? "";
  const aberto = params.get("pix");
  const [busca, setBusca] = useState(buscaUrl);

  function ir(mudar: Record<string, string | null>) {
    const p = new URLSearchParams(params);
    for (const [k, v] of Object.entries(mudar)) {
      if (v) p.set(k, v);
      else p.delete(k);
    }
    router.replace(`${caminho}?${p}`, { scroll: false });
  }

  // Busca enquanto digita, com uma pausa para não chamar a API a cada tecla.
  useEffect(() => {
    if (busca === buscaUrl) return;
    const id = setTimeout(() => ir({ busca: busca.trim() || null, pagina: null }), 350);
    return () => clearTimeout(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [busca]);

  const q = new URLSearchParams({ pagina: String(pagina), tamanho: "25" });
  if (filtro) q.set("filtro", filtro);
  if (buscaUrl) q.set("busca", buscaUrl);
  const { dados, erro, carregando, recarregar } = useApi<Pagina<Pix>>(`/api/recebimentos?${q}`);
  const paginas = dados ? Math.max(1, Math.ceil(dados.total / dados.tamanho)) : 1;

  return (
    <div>
      <Titulo sobre="Confirmados pelo banco da loja" titulo="Pix recebidos" />

      <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
        <div className="flex gap-1 overflow-x-auto pb-1" role="tablist" aria-label="Filtro">
          {FILTROS.map((f) => (
            <button
              key={f.id}
              role="tab"
              aria-selected={filtro === f.id}
              onClick={() => ir({ filtro: f.id || null, pagina: null })}
              className={`shrink-0 rounded-full px-3.5 py-2 text-sm font-medium transition ${filtro === f.id ? "bg-tinta text-papel" : "text-tinta-2 hover:bg-papel-2"}`}
            >
              {f.nome}
            </button>
          ))}
        </div>
        <label className="relative block lg:w-80">
          <span className="sr-only">Buscar</span>
          <Icone nome="busca" className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-tinta-3" />
          <input value={busca} onChange={(e) => setBusca(e.target.value)} placeholder="Nome, venda ou final do ID" className={`${estiloCampo} pl-9`} />
        </label>
      </div>

      {erro ? (
        <div className="mt-6">
          <Erro mensagem={erro.message} tentar={recarregar} />
        </div>
      ) : !dados ? (
        <Esqueleto className="mt-6 h-96" />
      ) : dados.itens.length === 0 ? (
        <div className="mt-6">
          <Vazio titulo="Nenhum Pix aqui">{buscaUrl ? "Tente outra busca." : "Mude o filtro para ver outros."}</Vazio>
        </div>
      ) : (
        <Cartao className={`mt-6 overflow-hidden transition-opacity ${carregando ? "opacity-60" : ""}`}>
          <div className="hidden grid-cols-[7.5rem_minmax(0,1fr)_8rem_10rem_6rem] gap-4 border-b border-linha px-5 py-3 text-xs uppercase tracking-wider text-tinta-3 md:grid">
            <span>Quando</span>
            <span>Quem pagou · venda</span>
            <span className="text-right">Valor</span>
            <span>Situação</span>
            <span />
          </div>
          <ul className="divide-y divide-linha">
            {dados.itens.map((p) => (
              <li key={p.id}>
                <button
                  onClick={() => ir({ pix: String(p.id) })}
                  className="grid w-full grid-cols-[minmax(0,1fr)_auto] gap-x-4 gap-y-1 px-5 py-3.5 text-left transition hover:bg-papel-2/60 md:grid-cols-[7.5rem_minmax(0,1fr)_8rem_10rem_6rem] md:items-center"
                >
                  <span className="num order-3 text-xs text-tinta-3 md:order-none md:text-sm md:text-tinta-2">{quando(p.recebidoEm)}</span>
                  <span className="order-1 min-w-0 md:order-none">
                    <span className="block truncate font-medium">{p.pagadorNome}</span>
                    <span className="block truncate text-xs text-tinta-3">
                      {p.venda ?? p.cobrancaDescricao ?? (p.solto ? <span className="text-alerta">sem venda: pago direto na chave</span> : "pelo QR do caixa")}
                    </span>
                  </span>
                  <span className="num order-2 text-right font-display text-lg font-semibold md:order-none">{reais(p.valorCentavos)}</span>
                  <span className="order-4 flex items-center gap-1.5 text-xs text-tinta-2 md:order-none md:text-sm">
                    <span className={`size-1.5 rounded-full ${SITUACAO[p.situacao].cor}`} />
                    {SITUACAO[p.situacao].texto}
                  </span>
                  <span className="order-5 col-span-2 flex gap-1 md:order-none md:col-span-1 md:justify-end">
                    {p.temMed && <span className="rounded-full bg-golpe px-2 py-0.5 text-[10px] font-bold text-white">MED</span>}
                    {p.alertas > 0 && <span className="rounded-full bg-alerta-suave px-2 py-0.5 text-[10px] font-bold text-alerta">{p.alertas} alerta{p.alertas > 1 && "s"}</span>}
                  </span>
                </button>
              </li>
            ))}
          </ul>
          <div className="flex items-center justify-between border-t border-linha px-5 py-3 text-sm">
            <span className="num text-tinta-3">
              {dados.total} Pix · página {dados.numero} de {paginas}
            </span>
            <div className="flex gap-1">
              <Botao variante="secundario" disabled={pagina <= 1} onClick={() => ir({ pagina: String(pagina - 1) })}>Anterior</Botao>
              <Botao variante="secundario" disabled={pagina >= paginas} onClick={() => ir({ pagina: String(pagina + 1) })}>Próxima</Botao>
            </div>
          </div>
        </Cartao>
      )}

      <Detalhe id={aberto} fechar={() => ir({ pix: null })} mudou={recarregar} />
    </div>
  );
}

function Detalhe({ id, fechar, mudou }: { id: string | null; fechar: () => void; mudou: () => void }) {
  const avisar = useAviso();
  const { dados: d, erro, recarregar } = useApi<DetalhePix>(id ? `/api/recebimentos/${id}` : null);
  const [devolver, setDevolver] = useState(false);
  const [valor, setValor] = useState("");
  const [motivo, setMotivo] = useState("");
  const [enviando, setEnviando] = useState(false);
  const atual = d && String(d.pix.id) === id ? d : null;

  async function pedir(e: React.FormEvent) {
    e.preventDefault();
    if (!atual) return;
    setEnviando(true);
    try {
      await post(`/api/recebimentos/${atual.pix.id}/devolucoes`, { valorCentavos: centavosDeTexto(valor) || atual.pix.livreCentavos, motivo });
      avisar("Devolução enviada ao banco.");
      setDevolver(false);
      setValor("");
      setMotivo("");
      recarregar();
      mudou();
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para devolver.", "erro");
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal aberto={id !== null} fechar={fechar} titulo={atual ? reais(atual.pix.valorCentavos) : "Pix"} largura="max-w-2xl">
      {erro ? (
        <Erro mensagem={erro.message} />
      ) : !atual ? (
        <Esqueleto className="h-64" />
      ) : (
        <div className="space-y-5">
          <div className="grid gap-x-6 gap-y-3 text-sm sm:grid-cols-2">
            <Info rotulo="Quem pagou" valor={atual.pix.pagadorNome} extra={`${atual.pix.pagadorDocumento}${atual.pix.pagadorBanco ? ` · ${atual.pix.pagadorBanco}` : ""}`} />
            <Info rotulo="Quando" valor={quando(atual.pix.recebidoEm)} extra={atual.pix.origem === "Cobranca" ? "pelo QR do caixa" : "direto na chave"} />
            <Info rotulo="Venda" valor={atual.pix.venda ?? atual.pix.cobrancaDescricao ?? "não informada"} extra={atual.associadoPor ? `anotada por ${atual.associadoPor}` : undefined} />
            <Info rotulo="Comprovante conferido no caixa" valor={atual.conferenciasDoComprovante ? `${atual.conferenciasDoComprovante} vez(es)` : "nenhuma vez"} />
          </div>
          <div className="rounded-2xl bg-papel-2 p-4">
            <p className="text-xs uppercase tracking-wider text-tinta-3">ID da transação (E2E)</p>
            <p className="mt-1 break-all font-mono text-sm">{e2eEmBlocos(atual.pix.endToEndId)}</p>
          </div>

          <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
            {[
              ["Na conta", atual.pix.livreCentavos],
              ["Reservado", atual.pix.reservadoCentavos],
              ["Bloqueado", atual.pix.bloqueadoCentavos],
              ["Devolvido", atual.pix.devolvidoCentavos],
            ].map(([n, v]) => (
              <div key={n} className="rounded-2xl border border-linha p-3">
                <p className="text-[11px] uppercase tracking-wider text-tinta-3">{n}</p>
                <p className="num mt-1 font-display text-lg font-semibold">{reais(v as number)}</p>
              </div>
            ))}
          </div>

          {atual.alertas.length > 0 && (
            <ul className="space-y-1.5">
              {atual.alertas.map((a) => (
                <li key={a.id} className={`rounded-xl px-3 py-2 text-sm ${GRAVIDADE[a.gravidade].fundo}`}>
                  <strong>{ALERTA[a.codigo]}:</strong> {a.mensagem}
                </li>
              ))}
            </ul>
          )}

          {atual.devolucoes.length > 0 && (
            <div>
              <p className="text-sm font-semibold">Devoluções</p>
              <ul className="mt-2 divide-y divide-linha rounded-2xl border border-linha">
                {atual.devolucoes.map((x) => (
                  <li key={x.id} className="flex flex-wrap items-center gap-x-3 gap-y-1 px-4 py-2.5 text-sm">
                    <span className="num font-semibold">{reais(x.valorCentavos)}</span>
                    <span className="min-w-0 flex-1 truncate text-tinta-2">{x.motivo} · {x.solicitadaPor}</span>
                    <span className="flex items-center gap-1.5 text-xs">
                      <span className={`size-1.5 rounded-full ${DEVOLUCAO[x.status].cor}`} />
                      {DEVOLUCAO[x.status].texto}
                    </span>
                  </li>
                ))}
              </ul>
            </div>
          )}

          {atual.outrosDoPagador.length > 0 && (
            <p className="text-sm text-tinta-2">
              <strong>{atual.outrosDoPagador.length}</strong> outro(s) Pix do mesmo documento nesta loja.
            </p>
          )}

          <div className="flex flex-wrap gap-2 border-t border-linha pt-4">
            {atual.casoMedId && (
              <Link href={`/app/med/${atual.casoMedId}`} className="inline-flex min-h-10 items-center gap-2 rounded-full bg-golpe px-4 text-sm font-semibold text-white">
                <Icone nome="escudo" className="size-4" /> Abrir o caso MED
              </Link>
            )}
            {atual.pix.livreCentavos > 0 && !devolver && (
              <Botao variante="secundario" onClick={() => setDevolver(true)}>
                <Icone nome="devolver" className="size-4" /> Devolver
              </Botao>
            )}
          </div>

          {devolver && (
            <form onSubmit={pedir} className="space-y-3 rounded-2xl border border-linha p-4">
              <p className="text-sm text-tinta-2">Volta para {atual.pix.pagadorNome}, na conta de onde o Pix saiu. Até {reais(atual.pix.livreCentavos)}.</p>
              <div className="grid gap-3 sm:grid-cols-[10rem_1fr]">
                <Campo rotulo="Valor">
                  {(p) => (
                    <input
                      {...p}
                      inputMode="numeric"
                      value={reais(centavosDeTexto(valor) || atual.pix.livreCentavos)}
                      onChange={(e) => setValor(e.target.value)}
                      className={`${estiloCampo} num`}
                    />
                  )}
                </Campo>
                <Campo rotulo="Motivo">{(p) => <input {...p} required minLength={3} value={motivo} onChange={(e) => setMotivo(e.target.value)} className={estiloCampo} />}</Campo>
              </div>
              <div className="flex gap-2">
                <Botao type="submit" carregando={enviando}>Devolver agora</Botao>
                <Botao type="button" variante="fantasma" onClick={() => setDevolver(false)}>Cancelar</Botao>
              </div>
            </form>
          )}
        </div>
      )}
    </Modal>
  );
}

function Info({ rotulo, valor, extra }: { rotulo: string; valor: string; extra?: string }) {
  return (
    <div>
      <p className="text-xs text-tinta-3">{rotulo}</p>
      <p className="font-medium">{valor}</p>
      {extra && <p className="text-xs text-tinta-3">{extra}</p>}
    </div>
  );
}

export default function PaginaRecebimentos() {
  return (
    <Suspense>
      <Lista />
    </Suspense>
  );
}
