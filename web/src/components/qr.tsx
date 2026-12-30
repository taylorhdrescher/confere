"use client";

import QRCode from "qrcode";
import { useEffect, useState } from "react";

/**
 * Desenha o QR Code do Pix copia e cola. É o mesmo texto que o app do banco
 * lê; o Confere só gera o desenho (nada sai do navegador).
 */
export function QrPix({ codigo, className = "size-64", escuro = "#0e1110" }: { codigo: string; className?: string; escuro?: string }) {
  const [svg, setSvg] = useState<string | null>(null);

  useEffect(() => {
    let vivo = true;
    QRCode.toString(codigo, { type: "svg", margin: 0, errorCorrectionLevel: "M", color: { dark: escuro, light: "#0000" } }).then((s) => vivo && setSvg(s));
    return () => {
      vivo = false;
    };
  }, [codigo, escuro]);

  return (
    <div
      role="img"
      aria-label="QR Code do Pix"
      className={`${className} [&>svg]:size-full`}
      // SVG gerado aqui mesmo pela biblioteca qrcode a partir do código Pix.
      dangerouslySetInnerHTML={svg ? { __html: svg } : undefined}
    />
  );
}
