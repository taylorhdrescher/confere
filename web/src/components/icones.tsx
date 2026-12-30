/** Ícones de traço (24×24), desenhados aqui para não depender de biblioteca. */
const CAMINHOS = {
  painel: "M4 13h6V4H4zm10 7h6v-9h-6zM4 20h6v-4H4zm10-11h6V4h-6z",
  pix: "M12 3 3 12l9 9 9-9zM8 12l4-4 4 4-4 4z",
  devolver: "M9 14 4 9l5-5M4 9h10a6 6 0 0 1 0 12h-3",
  escudo: "M12 3 4 6v6c0 4.5 3.4 8.3 8 9 4.6-.7 8-4.5 8-9V6zm-3 9 2 2 4-4",
  sino: "M6 16V11a6 6 0 1 1 12 0v5l2 2H4zm4 4a2 2 0 0 0 4 0",
  plug: "M9 3v5m6-5v5M6 8h12v3a6 6 0 0 1-12 0zm6 9v4",
  equipe: "M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8zm-6 10a6 6 0 0 1 12 0m1-10a3 3 0 1 0 0-6m2 16h3a5 5 0 0 0-4-5",
  ajustes: "M4 7h10m4 0h2M4 17h4m4 0h8M14 4v6M8 14v6",
  caixa: "M4 7h16v13H4zM8 7V4h8v3m-8 6h8",
  sair: "M15 4h4v16h-4M10 8l-4 4 4 4m-4-4h11",
  seta: "M5 12h14m-6-6 6 6-6 6",
  copiar: "M8 8h12v12H8zM4 16V4h12",
  check: "m5 12 5 5L20 7",
  x: "M6 6l12 12M18 6 6 18",
  relogio: "M12 7v5l3 2m6-2a9 9 0 1 1-18 0 9 9 0 0 1 18 0",
  qr: "M4 4h6v6H4zm10 0h6v6h-6zM4 14h6v6H4zm10 0h2v2h-2zm4 0h2v2h-2zm-4 4h2v2h-2zm4 0h2v2h-2z",
  celular: "M8 3h8a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H8a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1zm3 15h2",
  impressora: "M7 9V3h10v6M7 17H4v-7h16v7h-3m-10-3h10v7H7z",
  busca: "m20 20-4.5-4.5M10.5 17a6.5 6.5 0 1 0 0-13 6.5 6.5 0 0 0 0 13z",
  lupa: "m20 20-4.5-4.5M10.5 17a6.5 6.5 0 1 0 0-13 6.5 6.5 0 0 0 0 13zM8 10.5h5",
  raio: "M13 3 5 14h6l-1 7 8-11h-6z",
  recibo: "M6 3h12v18l-2-1.5-2 1.5-2-1.5-2 1.5-2-1.5L6 21zm3 5h6m-6 4h6m-6 4h3",
  alerta: "M12 4 2.5 20h19zm0 6v4m0 3v.5",
  mais: "M12 5v14M5 12h14",
  cadeado: "M6 11h12v9H6zm2 0V8a4 4 0 0 1 8 0v3",
  apagar: "M9 6V4h6v2m-9 0h12l-1 14H7zM4 6h16",
} as const;

export type NomeIcone = keyof typeof CAMINHOS;

export function Icone({ nome, className = "size-5", espessura = 1.8 }: { nome: NomeIcone; className?: string; espessura?: number }) {
  return (
    <svg viewBox="0 0 24 24" className={className} fill="none" stroke="currentColor" strokeWidth={espessura} strokeLinecap="round" strokeLinejoin="round" aria-hidden>
      <path d={CAMINHOS[nome]} />
    </svg>
  );
}
