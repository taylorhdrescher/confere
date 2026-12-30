"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { ApiError, post } from "@/lib/api";
import type { Papel } from "@/lib/types";
import { Botao, useAviso } from "./ui";

/**
 * Cria a loja de demonstração (Empório Boa Vista, com 30 dias de movimento
 * inventado) e entra nela. Como dono, cai no painel; como caixa, no caixa.
 */
export function BotaoDemo({
  papel = "Dono",
  children,
  variante = "sinal",
  className = "",
}: {
  papel?: Papel;
  children: React.ReactNode;
  variante?: "sinal" | "primario" | "secundario";
  className?: string;
}) {
  const router = useRouter();
  const avisar = useAviso();
  const [carregando, setCarregando] = useState(false);

  async function entrar() {
    setCarregando(true);
    try {
      await post("/api/demo", { papel });
      router.push(papel === "Caixa" ? "/caixa" : "/app");
    } catch (e) {
      avisar(e instanceof ApiError ? e.message : "Não deu para abrir a demonstração.", "erro");
      setCarregando(false);
    }
  }

  return (
    <Botao variante={variante} carregando={carregando} onClick={entrar} className={className}>
      {children}
    </Botao>
  );
}
