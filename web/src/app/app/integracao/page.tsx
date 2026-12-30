"use client";

import { AnimatePresence, motion } from "motion/react";
import { useState } from "react";
import { Icone } from "@/components/icones";
import { Botao, Cartao, Erro, Esqueleto, Modal, Titulo, useAviso } from "@/components/ui";
import { ApiError, post } from "@/lib/api";
import { dataBr, quando } from "@/lib/format";
import { EVENTO, TIPO_EVENTO } from "@/lib/rotulos";
import { useTempoReal } from "@/lib/tempo-real";
import { useApi } from "@/lib/use-api";
import type { Evento, Integracao } from "@/lib/types";

export default function PaginaIntegracao() {
  const avisar = useAviso();
  const { dados: d, setDados, erro, recarregar } = useApi<Integracao>("/api/integracao");
  const [novo, setNovo] = useState<string | null>(null);
  const [confirmar, setConfirmar] = useState(false);
  const [trocando, setTrocando] = useState(false);

  // Cada aviso que chega do banco entra no topo da lista, ao vivo.
  useTempoReal(
    {
      evento: (e: Evento) =>
        setDados((atual) => {
          if (!atual) return atual;
          const sem = atual.eventos.filter((x) => x.id !== e.id);
          return { ...atual, eventos: [e, ...sem].slice(0, 50) };
        }),
    },
    recarregar,
  );

  async function trocar() {
    setTrocando(true);
    try {
      const r = await post<{ segredo: string }>("/api/integracao/segredo");
      setNovo(r.segredo);
      setConfirmar(false);
      recarregar();
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para trocar o segredo.", "erro");
    } finally {
      setTrocando(false);
    }
  }

  async function copiar(texto: string, oQue: string) {
    await navigator.clipboard.writeText(texto);
    avisar(`${oQue} copiado.`);
  }

  if (erro) return <Erro mensagem={erro.message} tentar={recarregar} />;
  if (!d) return <Esqueleto className="h-[30rem]" />;

  return (
    <div>
      <Titulo sobre="Como o banco avisa o Confere" titulo="Banco e avisos" />

      <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_22rem]">
        <div className="space-y-6">
          <Cartao className="p-5 sm:p-6">
            <p className="text-sm font-semibold">Endereço de avisos (webhook)</p>
            <p className="mt-1 text-sm text-tinta-2">Cadastre no banco da loja. Cada aviso vem assinado com o segredo; aviso sem assinatura certa é recusado.</p>
            <div className="mt-4 flex gap-2">
              <code className="min-w-0 flex-1 truncate rounded-xl bg-papel-2 px-3 py-2.5 font-mono text-xs">{d.urlWebhook}</code>
              <Botao variante="secundario" onClick={() => copiar(d.urlWebhook, "Endereço")} aria-label="Copiar endereço">
                <Icone nome="copiar" className="size-4" />
              </Botao>
            </div>
            <div className="mt-5 flex flex-wrap items-center justify-between gap-3 border-t border-linha pt-5">
              <div>
                <p className="text-sm font-semibold">Segredo de assinatura</p>
                <p className="font-mono text-sm text-tinta-2">••••••••••••{d.segredoFinal}</p>
                <p className="text-xs text-tinta-3">trocado em {dataBr(d.segredoTrocadoEm)} · guardado cifrado</p>
              </div>
              <Botao variante="secundario" onClick={() => setConfirmar(true)}>
                <Icone nome="cadeado" className="size-4" /> Trocar o segredo
              </Botao>
            </div>
          </Cartao>

          <Cartao className="overflow-hidden">
            <div className="flex items-center justify-between border-b border-linha px-5 py-4">
              <p className="font-display text-lg font-semibold">Caixa de entrada</p>
              <span className="flex items-center gap-1.5 text-xs text-tinta-3">
                <span className="size-1.5 animate-pulsar rounded-full bg-ok" /> ao vivo
              </span>
            </div>
            <ul className="max-h-[36rem] divide-y divide-linha overflow-y-auto font-mono text-xs">
              <AnimatePresence initial={false}>
                {d.eventos.map((e) => (
                  <motion.li
                    key={e.id}
                    layout
                    initial={{ opacity: 0, backgroundColor: "rgba(198,255,58,0.3)" }}
                    animate={{ opacity: 1, backgroundColor: "rgba(198,255,58,0)" }}
                    transition={{ duration: 1.4 }}
                    className="grid grid-cols-[4.5rem_minmax(0,1fr)_auto] items-center gap-3 px-5 py-2.5"
                  >
                    <span className="text-tinta-3">{quando(e.recebidoEm).slice(-5)}</span>
                    <span className="min-w-0">
                      <span className="block truncate font-sans text-sm text-tinta">{TIPO_EVENTO[e.tipo] ?? e.tipo}</span>
                      <span className="block truncate text-tinta-3">
                        {e.eventoId}
                        {e.tentativas > 1 && ` · ${e.tentativas} tentativas`}
                        {e.duplicatas > 0 && ` · repetido ${e.duplicatas}×`}
                        {e.erro && ` · ${e.erro}`}
                      </span>
                    </span>
                    <span className="flex items-center gap-1.5 font-sans text-xs text-tinta-2">
                      <span className={`size-1.5 rounded-full ${EVENTO[e.status].cor}`} />
                      {EVENTO[e.status].texto}
                    </span>
                  </motion.li>
                ))}
              </AnimatePresence>
            </ul>
          </Cartao>
        </div>

        <div className="space-y-3">
          {[
            ["Aplicados", d.processados, "bg-ok"],
            ["Esperando um aviso anterior", d.aguardando, "bg-alerta"],
            ["Falharam", d.falharam, "bg-golpe"],
            ["Repetições ignoradas", d.duplicatas, "bg-tinta-3"],
          ].map(([n, v, cor]) => (
            <Cartao key={n as string} className="flex items-center justify-between p-4">
              <span className="flex items-center gap-2 text-sm">
                <span className={`size-2 rounded-full ${cor}`} />
                {n}
              </span>
              <span className="num font-display text-2xl font-bold">{v}</span>
            </Cartao>
          ))}
          <div className="rounded-3xl border border-dashed border-linha-forte p-5 text-sm text-tinta-2">
            <p className="font-semibold text-tinta">O que o Confere garante</p>
            <ul className="mt-2 list-disc space-y-1 pl-4">
              <li>Aviso repetido conta uma vez só.</li>
              <li>Aviso fora de ordem espera o anterior chegar.</li>
              <li>Assinatura HMAC-SHA256 com hora: aviso velho (mais de 5 min) é recusado.</li>
              <li>O CPF do pagador é mascarado antes de guardar.</li>
            </ul>
          </div>
        </div>
      </div>

      <Modal aberto={confirmar} fechar={() => setConfirmar(false)} titulo="Trocar o segredo?">
        <p className="text-sm text-tinta-2">O segredo atual para de valer na hora. Avisos do banco assinados com ele passam a ser recusados até você cadastrar o novo no banco.</p>
        <div className="mt-5 flex gap-2">
          <Botao variante="perigo" carregando={trocando} onClick={trocar}>Trocar agora</Botao>
          <Botao variante="fantasma" onClick={() => setConfirmar(false)}>Cancelar</Botao>
        </div>
      </Modal>

      <Modal aberto={novo !== null} fechar={() => setNovo(null)} titulo="Novo segredo">
        <p className="text-sm text-tinta-2">Copie agora: ele aparece só esta vez. Depois só os 4 últimos caracteres.</p>
        <code className="mt-4 block break-all rounded-xl bg-tinta p-4 font-mono text-sm text-sinal">{novo}</code>
        <Botao className="mt-4 w-full" onClick={() => novo && copiar(novo, "Segredo")}>
          <Icone nome="copiar" className="size-4" /> Copiar
        </Botao>
      </Modal>
    </div>
  );
}
