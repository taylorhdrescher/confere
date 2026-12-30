"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useState } from "react";
import { BotaoDemo } from "@/components/botao-demo";
import { Botao, Campo, estiloCampo } from "@/components/ui";
import { ApiError, post } from "@/lib/api";
import type { Eu } from "@/lib/types";

function Formulario() {
  const router = useRouter();
  const volta = useSearchParams().get("volta");
  const [email, setEmail] = useState("");
  const [senha, setSenha] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [carregando, setCarregando] = useState(false);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    setCarregando(true);
    try {
      const eu = await post<Eu>("/api/auth/entrar", { email, senha });
      const destino = volta?.startsWith("/") && !volta.startsWith("//") ? volta : eu.usuario.papel === "Caixa" ? "/caixa" : "/app";
      router.push(destino);
    } catch (e) {
      setErro(e instanceof ApiError ? e.message : "Não deu para entrar.");
      setCarregando(false);
    }
  }

  return (
    <form onSubmit={enviar} className="space-y-4">
      <Campo rotulo="E-mail">{(p) => <input {...p} type="email" autoComplete="email" required value={email} onChange={(e) => setEmail(e.target.value)} className={estiloCampo} />}</Campo>
      <Campo rotulo="Senha">{(p) => <input {...p} type="password" autoComplete="current-password" required value={senha} onChange={(e) => setSenha(e.target.value)} className={estiloCampo} />}</Campo>
      {erro && <p role="alert" className="rounded-xl bg-golpe-suave px-3 py-2 text-sm text-golpe">{erro}</p>}
      <Botao type="submit" carregando={carregando} className="w-full min-h-11">Entrar</Botao>
    </form>
  );
}

export default function Entrar() {
  return (
    <>
      <h1 className="font-display text-4xl font-bold tracking-tight">Entrar</h1>
      <p className="mt-2 text-sm text-tinta-2">
        Ainda não tem conta? <Link href="/cadastro" className="font-semibold text-tinta underline underline-offset-4">Cadastre a loja</Link>
      </p>
      <div className="mt-8">
        <Suspense>
          <Formulario />
        </Suspense>
      </div>
      <div className="mt-10 rounded-3xl border border-dashed border-linha-forte p-5">
        <p className="text-sm font-semibold">Só quer olhar?</p>
        <p className="mt-1 text-sm text-tinta-2">Abra a loja de demonstração, com 30 dias de movimento inventado.</p>
        <div className="mt-4 flex flex-wrap gap-2">
          <BotaoDemo>Como dono</BotaoDemo>
          <BotaoDemo papel="Caixa" variante="secundario">Como caixa</BotaoDemo>
        </div>
      </div>
    </>
  );
}
