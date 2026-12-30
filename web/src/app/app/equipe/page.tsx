"use client";

import { useState } from "react";
import { Botao, Campo, Cartao, Chave, Erro, Esqueleto, estiloCampo, Modal, Titulo, useAviso } from "@/components/ui";
import { ApiError, patch, post } from "@/lib/api";
import { ha } from "@/lib/format";
import { useSessao } from "@/lib/sessao";
import { useApi } from "@/lib/use-api";
import type { Usuario } from "@/lib/types";

export default function PaginaEquipe() {
  const { eu } = useSessao();
  const avisar = useAviso();
  const { dados, erro, recarregar } = useApi<Usuario[]>("/api/equipe");
  const [criando, setCriando] = useState(false);
  const [f, setF] = useState({ nome: "", email: "", senha: "" });
  const [erros, setErros] = useState<Record<string, string>>({});
  const [salvando, setSalvando] = useState(false);

  async function criar(e: React.FormEvent) {
    e.preventDefault();
    setSalvando(true);
    setErros({});
    try {
      await post("/api/equipe", f);
      avisar(`${f.nome} já pode entrar no caixa.`);
      setF({ nome: "", email: "", senha: "" });
      setCriando(false);
      recarregar();
    } catch (e) {
      if (e instanceof ApiError) {
        setErros(e.erros);
        avisar(e.message, "erro");
      }
    } finally {
      setSalvando(false);
    }
  }

  async function mudarAtivo(u: Usuario, ativo: boolean) {
    try {
      await patch(`/api/equipe/${u.id}`, { ativo });
      avisar(ativo ? `${u.nome} pode entrar de novo.` : `${u.nome} foi desligado e saiu de todos os aparelhos.`);
      recarregar();
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para mudar.", "erro");
    }
  }

  if (erro) return <Erro mensagem={erro.message} tentar={recarregar} />;

  return (
    <div>
      <Titulo sobre="Quem acessa a loja" titulo="Equipe">
        <Botao onClick={() => setCriando(true)}>Novo acesso de caixa</Botao>
      </Titulo>

      <p className="mb-6 max-w-2xl text-sm text-tinta-2">
        O caixa vê só os Pix de hoje e confere comprovantes. Não vê saldo, extrato nem dados de outros dias, e devolve sozinho só até o limite que você define em Ajustes.
      </p>

      {!dados ? (
        <Esqueleto className="h-64" />
      ) : (
        <Cartao className="overflow-hidden">
          <ul className="divide-y divide-linha">
            {dados.map((u) => (
              <li key={u.id} className={`flex flex-wrap items-center gap-4 px-5 py-4 ${u.ativo ? "" : "opacity-55"}`}>
                <span className="grid size-10 shrink-0 place-items-center rounded-full bg-papel-2 font-display font-bold">{u.nome[0]}</span>
                <span className="min-w-0 flex-1">
                  <span className="block font-medium">
                    {u.nome} {u.id === eu.usuario.id && <span className="text-xs text-tinta-3">(você)</span>}
                  </span>
                  <span className="block truncate text-xs text-tinta-3">
                    {u.email} · {u.papel === "Dono" ? "Dono(a)" : "Caixa"} · {u.ultimoAcesso ? `entrou ${ha(u.ultimoAcesso)}` : "nunca entrou"}
                  </span>
                </span>
                {u.id !== eu.usuario.id && <Chave ligado={u.ativo} mudar={(v) => mudarAtivo(u, v)} rotulo={u.ativo ? "Ativo" : "Desligado"} />}
              </li>
            ))}
          </ul>
        </Cartao>
      )}

      <Modal aberto={criando} fechar={() => setCriando(false)} titulo="Novo acesso de caixa">
        <form onSubmit={criar} className="space-y-4">
          <Campo rotulo="Nome" erro={erros.nome}>{(p) => <input {...p} required value={f.nome} onChange={(e) => setF({ ...f, nome: e.target.value })} className={estiloCampo} />}</Campo>
          <Campo rotulo="E-mail" erro={erros.email}>{(p) => <input {...p} required type="email" value={f.email} onChange={(e) => setF({ ...f, email: e.target.value })} className={estiloCampo} />}</Campo>
          <Campo rotulo="Senha inicial" erro={erros.senha} dica="Pelo menos 10 caracteres. Entregue pessoalmente.">
            {(p) => <input {...p} required minLength={10} type="password" autoComplete="new-password" value={f.senha} onChange={(e) => setF({ ...f, senha: e.target.value })} className={estiloCampo} />}
          </Campo>
          <Botao type="submit" carregando={salvando} className="w-full">Criar acesso</Botao>
        </form>
      </Modal>
    </div>
  );
}
