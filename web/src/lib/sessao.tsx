"use client";

import { createContext, useContext } from "react";
import type { Eu } from "./types";

export const SessaoContexto = createContext<{ eu: Eu; recarregar: () => Promise<void> } | null>(null);

export function useSessao() {
  const s = useContext(SessaoContexto);
  if (!s) throw new Error("useSessao fora da área logada");
  return s;
}

export function useEhDono() {
  return useSessao().eu.usuario.papel === "Dono";
}
