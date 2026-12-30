"use client";

import { useState } from "react";
import { Botao, Campo, Cartao, estiloCampo, Titulo, useAviso } from "@/components/ui";
import { ApiError, put } from "@/lib/api";
import { centavosDeTexto, hhmm, reais } from "@/lib/format";
import { useSessao } from "@/lib/sessao";
import type { Loja } from "@/lib/types";

export default function PaginaAjustes() {
  const { eu, recarregar } = useSessao();
  const avisar = useAviso();
  const l = eu.loja;
  const [f, setF] = useState({ nome: l.nome, cidade: l.cidade, chavePix: l.chavePix, abre: hhmm(l.abre), fecha: hhmm(l.fecha) });
  const [limite, setLimite] = useState(String(l.limiteDevolucaoCaixaCentavos));
  const [erros, setErros] = useState<Record<string, string>>({});
  const [salvando, setSalvando] = useState(false);
  const limiteCentavos = centavosDeTexto(limite);

  async function salvar(e: React.FormEvent) {
    e.preventDefault();
    setSalvando(true);
    setErros({});
    try {
      await put<Loja>("/api/loja", { ...f, abre: `${f.abre}:00`, fecha: `${f.fecha}:00`, limiteDevolucaoCaixaCentavos: limiteCentavos });
      await recarregar();
      avisar("Ajustes salvos.");
    } catch (e) {
      if (e instanceof ApiError) {
        setErros(e.erros);
        avisar(e.message, "erro");
      }
    } finally {
      setSalvando(false);
    }
  }

  return (
    <div className="max-w-3xl">
      <Titulo sobre={l.demo ? "Loja de demonstração" : "Sua loja"} titulo="Ajustes" />
      <form onSubmit={salvar} className="space-y-6">
        <Cartao className="space-y-4 p-5 sm:p-6">
          <p className="font-display text-lg font-semibold">A loja</p>
          <div className="grid gap-4 sm:grid-cols-2">
            <Campo rotulo="Nome" erro={erros.nome}>{(p) => <input {...p} required value={f.nome} onChange={(e) => setF({ ...f, nome: e.target.value })} className={estiloCampo} />}</Campo>
            <Campo rotulo="Cidade" erro={erros.cidade}>{(p) => <input {...p} required value={f.cidade} onChange={(e) => setF({ ...f, cidade: e.target.value })} className={estiloCampo} />}</Campo>
          </div>
          <Campo rotulo="Chave Pix" erro={erros.chavePix} dica={l.demo ? "Na demonstração a chave é fictícia e não muda." : "Vai no QR que o caixa mostra."}>
            {(p) => <input {...p} required disabled={l.demo} value={f.chavePix} onChange={(e) => setF({ ...f, chavePix: e.target.value })} className={`${estiloCampo} disabled:opacity-60`} />}
          </Campo>
        </Cartao>

        <Cartao className="space-y-4 p-5 sm:p-6">
          <p className="font-display text-lg font-semibold">Horário</p>
          <p className="-mt-2 text-sm text-tinta-2">Pix fora do horário gera alerta: é um sinal comum de golpe combinado.</p>
          <div className="grid grid-cols-2 gap-4 sm:max-w-sm">
            <Campo rotulo="Abre">{(p) => <input {...p} type="time" required value={f.abre} onChange={(e) => setF({ ...f, abre: e.target.value })} className={estiloCampo} />}</Campo>
            <Campo rotulo="Fecha">{(p) => <input {...p} type="time" required value={f.fecha} onChange={(e) => setF({ ...f, fecha: e.target.value })} className={estiloCampo} />}</Campo>
          </div>
        </Cartao>

        <Cartao className="space-y-4 p-5 sm:p-6">
          <p className="font-display text-lg font-semibold">Limite de devolução do caixa</p>
          <p className="-mt-2 text-sm text-tinta-2">Até esse valor, o caixa devolve sozinho (sempre pela própria transação). Acima, chega para você aprovar.</p>
          <div className="flex flex-wrap items-center gap-4">
            <input
              type="range"
              min={0}
              max={50000}
              step={500}
              value={Math.min(50000, limiteCentavos)}
              onChange={(e) => setLimite(e.target.value)}
              className="w-full max-w-sm accent-[var(--color-tinta)]"
              aria-label="Limite"
            />
            <span className="num font-display text-3xl font-bold">{reais(limiteCentavos)}</span>
          </div>
          <p className="text-xs text-tinta-3">{limiteCentavos === 0 ? "Zero: toda devolução passa por você." : "Arraste até R$ 0,00 para aprovar todas."}</p>
        </Cartao>

        <Botao type="submit" carregando={salvando} className="min-h-11 px-6">Salvar ajustes</Botao>
      </form>
    </div>
  );
}
