"use client";

import Link from "next/link";
import { useState } from "react";
import { Icone, type NomeIcone } from "@/components/icones";
import { Cartao, Erro, Esqueleto, Titulo } from "@/components/ui";
import { diaCurto, ha, reais } from "@/lib/format";
import { ALERTA, GRAVIDADE } from "@/lib/rotulos";
import { useSessao } from "@/lib/sessao";
import { useApi } from "@/lib/use-api";
import type { Painel } from "@/lib/types";

export default function PaginaPainel() {
  const { eu } = useSessao();
  const { dados: p, erro, recarregar } = useApi<Painel>("/api/painel", 30_000);

  if (erro) return <Erro mensagem={erro.message} tentar={recarregar} />;
  if (!p) return <Carregando />;

  const variacao = p.hoje.recebidoOntemMesmaHoraCentavos > 0 ? Math.round(((p.hoje.recebidoCentavos - p.hoje.recebidoOntemMesmaHoraCentavos) / p.hoje.recebidoOntemMesmaHoraCentavos) * 100) : null;
  const pend = p.pendencias;
  type Pendencia = { href: string; icone: NomeIcone; titulo: string; texto: string; perigo?: boolean; n: number };
  const todas: Pendencia[] = [
    {
      href: "/app/med",
      icone: "escudo",
      titulo: pend.medAbertos === 1 ? "1 MED aberto" : `${pend.medAbertos} MEDs abertos`,
      texto: pend.medMenorPrazoDias !== null ? `O mais urgente vence em ${pend.medMenorPrazoDias} dias.` : "Em análise no banco.",
      perigo: true,
      n: pend.medAbertos,
    },
    { href: "/app/devolucoes", icone: "devolver", titulo: `${pend.devolucoesAguardando} devolução esperando você`, texto: "Pedidos do caixa acima do limite.", n: pend.devolucoesAguardando },
    {
      href: "/app/alertas",
      icone: "sino",
      titulo: `${pend.alertasAbertos} alertas abertos`,
      texto: pend.alertasPerigo > 0 ? `${pend.alertasPerigo} de perigo.` : "Nenhum de perigo.",
      perigo: pend.alertasPerigo > 0,
      n: pend.alertasAbertos,
    },
    { href: "/app/recebimentos?filtro=soltos", icone: "pix", titulo: `${p.hoje.soltos} Pix sem venda hoje`, texto: "Pagos direto na chave; diga de qual venda são.", n: p.hoje.soltos },
    { href: "/app/integracao", icone: "plug", titulo: `${pend.eventosFalharam} avisos do banco falharam`, texto: "Veja o motivo na caixa de entrada.", perigo: true, n: pend.eventosFalharam },
  ];
  const pendencias = todas.filter((x) => x.n > 0);

  return (
    <div>
      <Titulo sobre={new Date(eu.agora).toLocaleDateString("pt-BR", { timeZone: "America/Sao_Paulo", weekday: "long", day: "numeric", month: "long" })} titulo={`Olá, ${eu.usuario.nome.split(" ")[0]}`}>
        <Link href="/caixa" className="inline-flex min-h-10 items-center gap-2 rounded-full bg-sinal px-4 text-sm font-bold text-tinta">
          <Icone nome="caixa" className="size-4" /> Abrir o caixa
        </Link>
      </Titulo>

      {/* ------------- números de hoje */}
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <Cartao className="relative overflow-hidden bg-tinta p-5 text-papel sm:col-span-2 xl:col-span-1">
          <p className="text-xs uppercase tracking-wider text-papel/50">Entrou hoje</p>
          <p className="num mt-2 font-display text-4xl font-extrabold tracking-tight">{reais(p.hoje.recebidoCentavos)}</p>
          <p className="mt-2 text-xs text-papel/60">
            {variacao === null ? "confirmado pelo banco" : `${variacao >= 0 ? "+" : ""}${variacao}% contra ontem até esta hora`}
          </p>
          <span className="absolute -right-4 -top-4 size-24 rounded-full bg-sinal/15 blur-xl" aria-hidden />
        </Cartao>
        <Numero rotulo="Pix hoje" valor={String(p.hoje.quantidade)} texto={`tíquete médio ${reais(p.hoje.ticketMedioCentavos)}`} />
        <Numero rotulo="Devolvido hoje" valor={reais(p.hoje.devolvidoCentavos)} texto="só pela própria transação" />
        <Numero rotulo="Bloqueado por MED" valor={reais(p.bloqueadoCentavos)} texto={p.bloqueadoCentavos ? "o banco segurou até decidir" : "nada bloqueado"} perigo={p.bloqueadoCentavos > 0} />
      </div>

      <div className="mt-6 grid gap-6 xl:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
        <Cartao className="p-5 sm:p-6">
          <div className="flex flex-wrap items-baseline justify-between gap-2">
            <h2 className="font-display text-xl font-semibold">Últimos 14 dias</h2>
            <p className="num text-sm text-tinta-3">{reais(p.serie.slice(-14).reduce((s, d) => s + d.recebidoCentavos, 0))} no período</p>
          </div>
          <Serie serie={p.serie.slice(-14)} />
        </Cartao>

        <div className="space-y-6">
          <Cartao className="p-5 sm:p-6">
            <h2 className="font-display text-xl font-semibold">O que pede você</h2>
            {pendencias.length === 0 ? (
              <p className="mt-4 flex items-center gap-2 text-sm text-tinta-2">
                <span className="grid size-6 place-items-center rounded-full bg-ok text-white">
                  <Icone nome="check" className="size-3.5" />
                </span>
                Nada pendente. Bom movimento!
              </p>
            ) : (
              <ul className="mt-4 space-y-2">
                {pendencias.map((x) => (
                  <li key={x.href}>
                    <Link href={x.href} className="group flex items-center gap-3 rounded-2xl border border-linha p-3 transition hover:border-tinta">
                      <span className={`grid size-9 shrink-0 place-items-center rounded-xl ${x.perigo ? "bg-golpe text-white" : "bg-papel-2 text-tinta"}`}>
                        <Icone nome={x.icone} className="size-[18px]" />
                      </span>
                      <span className="min-w-0 flex-1">
                        <span className="block text-sm font-semibold">{x.titulo}</span>
                        <span className="block truncate text-xs text-tinta-3">{x.texto}</span>
                      </span>
                      <Icone nome="seta" className="size-4 text-tinta-3 transition group-hover:translate-x-0.5 group-hover:text-tinta" />
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </Cartao>

          <Cartao className="hachura relative overflow-hidden border-sinal/0 bg-sinal p-5 sm:p-6">
            <p className="text-xs font-semibold uppercase tracking-wider text-tinta/60">Golpes barrados no caixa · 30 dias</p>
            <p className="num mt-2 font-display text-5xl font-extrabold tracking-tight">{p.barrados30Dias.comprovantesFalsos}</p>
            <p className="mt-1 text-sm text-tinta/75">
              comprovantes falsos, somando <strong className="num">{reais(p.barrados30Dias.valorCentavos)}</strong> que não saíram da loja. {p.barrados30Dias.conferencias} conferências no total.
            </p>
          </Cartao>
        </div>
      </div>

      {p.alertas.length > 0 && (
        <Cartao className="mt-6 p-5 sm:p-6">
          <div className="flex items-baseline justify-between">
            <h2 className="font-display text-xl font-semibold">Alertas recentes</h2>
            <Link href="/app/alertas" className="text-sm font-semibold text-tinta-2 hover:text-tinta">Ver todos</Link>
          </div>
          <ul className="mt-4 divide-y divide-linha">
            {p.alertas.slice(0, 5).map((a) => (
              <li key={a.id} className="flex flex-wrap items-center gap-x-3 gap-y-1 py-3">
                <span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${GRAVIDADE[a.gravidade].fundo}`}>{ALERTA[a.codigo]}</span>
                <span className="min-w-0 flex-1 text-sm">{a.mensagem}</span>
                <span className="text-xs text-tinta-3">{ha(a.criadoEm)}</span>
              </li>
            ))}
          </ul>
        </Cartao>
      )}
    </div>
  );
}

function Numero({ rotulo, valor, texto, perigo = false }: { rotulo: string; valor: string; texto: string; perigo?: boolean }) {
  return (
    <Cartao className={`p-5 ${perigo ? "border-golpe/30 bg-golpe-suave/50" : ""}`}>
      <p className={`text-xs uppercase tracking-wider ${perigo ? "text-golpe" : "text-tinta-3"}`}>{rotulo}</p>
      <p className="num mt-2 font-display text-3xl font-bold tracking-tight">{valor}</p>
      <p className="mt-2 text-xs text-tinta-3">{texto}</p>
    </Cartao>
  );
}

/** Barras dos últimos dias. Passar o mouse (ou o dedo) mostra o dia. */
function Serie({ serie }: { serie: Painel["serie"] }) {
  const [foco, setFoco] = useState<number | null>(null);
  const maximo = Math.max(1, ...serie.map((d) => d.recebidoCentavos));
  const atual = foco !== null ? serie[foco] : serie[serie.length - 1];

  return (
    <div className="mt-6">
      <div className="mb-4 h-12" aria-live="polite">
        {atual && (
          <>
            <p className="num font-display text-2xl font-bold">{reais(atual.recebidoCentavos)}</p>
            <p className="text-xs text-tinta-3">
              {diaCurto(atual.dia)} · {atual.quantidade} Pix
            </p>
          </>
        )}
      </div>
      <div className="flex h-48 items-end gap-1.5 sm:gap-2" onMouseLeave={() => setFoco(null)}>
        {serie.map((d, i) => {
          const altura = Math.max(2, (d.recebidoCentavos / maximo) * 100);
          const ultimo = i === serie.length - 1;
          const ativo = foco === i || (foco === null && ultimo);
          return (
            <button
              key={d.dia}
              type="button"
              onMouseEnter={() => setFoco(i)}
              onFocus={() => setFoco(i)}
              onClick={() => setFoco(i)}
              aria-label={`${diaCurto(d.dia)}: ${reais(d.recebidoCentavos)}`}
              className="group relative flex h-full flex-1 items-end"
            >
              <span
                style={{ height: `${altura}%`, animationDelay: `${i * 30}ms` }}
                className={`block w-full origin-bottom animate-crescer rounded-t-md transition-colors motion-reduce:animate-none ${ativo ? (ultimo ? "bg-sinal" : "bg-tinta") : "bg-papel-3 group-hover:bg-tinta-3"}`}
              />
            </button>
          );
        })}
      </div>
      <div className="mt-2 flex justify-between text-[11px] text-tinta-3">
        <span>{serie[0] && diaCurto(serie[0].dia)}</span>
        <span>hoje</span>
      </div>
    </div>
  );
}

function Carregando() {
  return (
    <div className="space-y-6">
      <Esqueleto className="h-14 w-72" />
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        {[0, 1, 2, 3].map((i) => (
          <Esqueleto key={i} className="h-32" />
        ))}
      </div>
      <Esqueleto className="h-80" />
    </div>
  );
}
