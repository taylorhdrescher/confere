"use client";

import Link from "next/link";
import { useState } from "react";
import { Botao, Cartao, Erro, Esqueleto, estiloCampo, Titulo, useAviso, Vazio } from "@/components/ui";
import { ApiError, post } from "@/lib/api";
import { ha, quando } from "@/lib/format";
import { ALERTA, GRAVIDADE } from "@/lib/rotulos";
import { useTempoReal } from "@/lib/tempo-real";
import { useApi } from "@/lib/use-api";
import type { Alerta } from "@/lib/types";

export default function PaginaAlertas() {
  const avisar = useAviso();
  const [todos, setTodos] = useState(false);
  const { dados, erro, recarregar } = useApi<Alerta[]>(`/api/alertas${todos ? "" : "?abertos=true"}`);
  const [notas, setNotas] = useState<Record<number, string>>({});
  const [ocupado, setOcupado] = useState<number | null>(null);
  useTempoReal({ alerta: () => recarregar() }, recarregar);

  async function resolver(a: Alerta) {
    setOcupado(a.id);
    try {
      await post(`/api/alertas/${a.id}/resolver`, { nota: notas[a.id] || null });
      recarregar();
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para resolver.", "erro");
    } finally {
      setOcupado(null);
    }
  }

  if (erro) return <Erro mensagem={erro.message} tentar={recarregar} />;

  return (
    <div>
      <Titulo sobre="Padrões de golpe que o Confere viu" titulo="Alertas">
        <div className="flex rounded-full bg-papel-2 p-1 text-sm">
          {[false, true].map((t) => (
            <button key={String(t)} onClick={() => setTodos(t)} className={`rounded-full px-3.5 py-1.5 font-medium ${todos === t ? "bg-cartao shadow-sm" : "text-tinta-2"}`}>
              {t ? "Todos" : "Abertos"}
            </button>
          ))}
        </div>
      </Titulo>

      {!dados ? (
        <Esqueleto className="h-80" />
      ) : dados.length === 0 ? (
        <Vazio titulo={todos ? "Nenhum alerta" : "Nenhum alerta aberto"}>Quando algo parecer golpe, aparece aqui e no seu celular na hora.</Vazio>
      ) : (
        <div className="grid gap-3 lg:grid-cols-2">
          {dados.map((a) => (
            <Cartao key={a.id} className={`relative overflow-hidden p-5 ${a.resolvidoEm ? "opacity-60" : ""}`}>
              <span className={`absolute inset-y-0 left-0 w-1 ${GRAVIDADE[a.gravidade].cor}`} aria-hidden />
              <div className="flex flex-wrap items-center gap-2">
                <span className={`rounded-full px-2.5 py-0.5 text-xs font-semibold ${GRAVIDADE[a.gravidade].fundo}`}>{GRAVIDADE[a.gravidade].texto}</span>
                <span className="font-display text-lg font-semibold">{ALERTA[a.codigo]}</span>
                <span className="ml-auto text-xs text-tinta-3" title={quando(a.criadoEm)}>{ha(a.criadoEm)}</span>
              </div>
              <p className="mt-3 text-sm leading-relaxed">{a.mensagem}</p>
              {a.recebimentoId && (
                <Link href={`/app/recebimentos?pix=${a.recebimentoId}`} className="mt-2 inline-block text-sm font-semibold underline underline-offset-4">
                  Ver o Pix
                </Link>
              )}
              {a.resolvidoEm ? (
                <p className="mt-4 text-xs text-tinta-3">
                  Resolvido {quando(a.resolvidoEm)}
                  {a.nota && `: “${a.nota}”`}
                </p>
              ) : (
                <div className="mt-4 flex gap-2">
                  <input
                    value={notas[a.id] ?? ""}
                    onChange={(e) => setNotas((n) => ({ ...n, [a.id]: e.target.value.slice(0, 200) }))}
                    placeholder="Nota (opcional): o que você fez"
                    className={`${estiloCampo} min-w-0 flex-1`}
                  />
                  <Botao variante="secundario" carregando={ocupado === a.id} onClick={() => resolver(a)}>Resolver</Botao>
                </div>
              )}
            </Cartao>
          ))}
        </div>
      )}
    </div>
  );
}
