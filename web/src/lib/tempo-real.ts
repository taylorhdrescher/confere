"use client";

import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from "@microsoft/signalr";
import { useEffect, useRef, useState } from "react";

export type EstadoConexao = "conectando" | "ao-vivo" | "caiu";

type Ouvintes = Record<string, (dados: never) => void>;

/**
 * Liga a tela ao canal em tempo real da loja (SignalR, em /hubs/loja).
 * A API manda "cobranca", "recebimento", "alerta", "devolucao", "med" e
 * "evento". Se a internet cair, reconecta sozinho e avisa a tela para
 * buscar de novo o que perdeu.
 */
export function useTempoReal(ouvintes: Ouvintes, aoReconectar?: () => void) {
  const [estado, setEstado] = useState<EstadoConexao>("conectando");
  const atuais = useRef(ouvintes);
  const reconectou = useRef(aoReconectar);
  useEffect(() => {
    atuais.current = ouvintes;
    reconectou.current = aoReconectar;
  });

  useEffect(() => {
    let parado = false;
    const conexao: HubConnection = new HubConnectionBuilder()
      .withUrl("/hubs/loja", { withCredentials: true })
      .withAutomaticReconnect([0, 1000, 3000, 5000, 10000, 15000])
      .configureLogging(LogLevel.None)
      .build();

    for (const nome of ["cobranca", "recebimento", "alerta", "devolucao", "med", "evento"]) {
      conexao.on(nome, (dados: never) => atuais.current[nome]?.(dados));
    }
    conexao.onreconnecting(() => setEstado("conectando"));
    conexao.onreconnected(() => {
      setEstado("ao-vivo");
      reconectou.current?.();
    });
    conexao.onclose(() => !parado && setEstado("caiu"));

    const iniciar = async () => {
      try {
        await conexao.start();
        if (!parado) setEstado("ao-vivo");
      } catch {
        if (parado) return;
        setEstado("caiu");
        setTimeout(() => !parado && conexao.state === HubConnectionState.Disconnected && iniciar(), 5000);
      }
    };
    iniciar();
    return () => {
      parado = true;
      conexao.stop();
    };
  }, []);

  return estado;
}
