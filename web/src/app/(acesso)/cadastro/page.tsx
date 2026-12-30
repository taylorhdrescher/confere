"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Botao, Campo, estiloCampo } from "@/components/ui";
import { ApiError, post } from "@/lib/api";

type Form = { nomeLoja: string; cidade: string; chavePix: string; nome: string; email: string; senha: string };

export default function Cadastro() {
  const router = useRouter();
  const [f, setF] = useState<Form>({ nomeLoja: "", cidade: "", chavePix: "", nome: "", email: "", senha: "" });
  const [erros, setErros] = useState<Record<string, string>>({});
  const [erro, setErro] = useState<string | null>(null);
  const [carregando, setCarregando] = useState(false);
  const mudar = (k: keyof Form) => (e: React.ChangeEvent<HTMLInputElement>) => setF((x) => ({ ...x, [k]: e.target.value }));

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    setErros({});
    setCarregando(true);
    try {
      await post("/api/auth/cadastro", f);
      router.push("/app");
    } catch (e) {
      if (e instanceof ApiError) {
        setErros(e.erros);
        setErro(e.message);
      } else setErro("Não deu para cadastrar.");
      setCarregando(false);
    }
  }

  return (
    <>
      <h1 className="font-display text-4xl font-bold tracking-tight">Cadastre a loja</h1>
      <p className="mt-2 text-sm text-tinta-2">
        Já tem conta? <Link href="/entrar" className="font-semibold text-tinta underline underline-offset-4">Entrar</Link>
      </p>
      <form onSubmit={enviar} className="mt-8 space-y-4">
        <div className="grid gap-4 sm:grid-cols-2">
          <Campo rotulo="Nome da loja" erro={erros.nomeLoja}>{(p) => <input {...p} required value={f.nomeLoja} onChange={mudar("nomeLoja")} className={estiloCampo} />}</Campo>
          <Campo rotulo="Cidade" erro={erros.cidade}>{(p) => <input {...p} required value={f.cidade} onChange={mudar("cidade")} className={estiloCampo} />}</Campo>
        </div>
        <Campo rotulo="Chave Pix da loja" erro={erros.chavePix} dica="CNPJ, e-mail, celular ou chave aleatória. Vai no QR do caixa.">
          {(p) => <input {...p} required value={f.chavePix} onChange={mudar("chavePix")} className={estiloCampo} />}
        </Campo>
        <div className="picote h-px" />
        <Campo rotulo="Seu nome" erro={erros.nome}>{(p) => <input {...p} required autoComplete="name" value={f.nome} onChange={mudar("nome")} className={estiloCampo} />}</Campo>
        <Campo rotulo="E-mail" erro={erros.email}>{(p) => <input {...p} required type="email" autoComplete="email" value={f.email} onChange={mudar("email")} className={estiloCampo} />}</Campo>
        <Campo rotulo="Senha" erro={erros.senha} dica="Pelo menos 10 caracteres.">
          {(p) => <input {...p} required type="password" autoComplete="new-password" minLength={10} value={f.senha} onChange={mudar("senha")} className={estiloCampo} />}
        </Campo>
        {erro && <p role="alert" className="rounded-xl bg-golpe-suave px-3 py-2 text-sm text-golpe">{erro}</p>}
        <Botao type="submit" carregando={carregando} className="w-full min-h-11">Criar a loja</Botao>
        <p className="text-xs text-tinta-3">Projeto de portfólio: o banco ligado ao Confere aqui é de mentira. Não use com dinheiro de verdade.</p>
      </form>
    </>
  );
}
