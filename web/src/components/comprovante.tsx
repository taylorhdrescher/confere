import { e2eEmBlocos, quando, reais } from "@/lib/format";

/**
 * O comprovante como o cliente mostra na tela do celular. É justamente o
 * que NÃO prova nada: qualquer um edita. O Confere confere o código dele
 * contra o que o banco da loja avisou.
 */
export function Comprovante({
  valorCentavos,
  recebedor,
  pagador,
  banco,
  e2e,
  em,
  falso = false,
  className = "",
}: {
  valorCentavos: number;
  recebedor: string;
  pagador: string;
  banco: string;
  e2e: string;
  em: string;
  falso?: boolean;
  className?: string;
}) {
  return (
    <div className={`serrilha relative bg-cartao px-5 py-7 text-tinta shadow-[0_24px_60px_-30px_rgb(14_17_16/0.55)] ${className}`}>
      <div className="flex items-center justify-between">
        <p className="text-[11px] font-semibold uppercase tracking-[0.2em] text-tinta-3">Comprovante Pix</p>
        <span className="grid size-6 place-items-center rounded-full bg-ok text-white">
          <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="3">
            <path d="m5 12 5 5L20 7" strokeLinecap="round" strokeLinejoin="round" />
          </svg>
        </span>
      </div>
      <p className="mt-3 text-xs text-tinta-3">Valor</p>
      <p className="num font-display text-3xl font-bold tracking-tight">{reais(valorCentavos)}</p>
      <div className="picote my-4 h-px" />
      <dl className="space-y-2 text-xs">
        <Linha rotulo="Para" valor={recebedor} />
        <Linha rotulo="De" valor={pagador} />
        <Linha rotulo="Banco" valor={banco} />
        <Linha rotulo="Quando" valor={quando(em)} />
      </dl>
      <div className="picote my-4 h-px" />
      <p className="text-[10px] uppercase tracking-[0.18em] text-tinta-3">ID da transação</p>
      <p className="mt-1 break-all font-mono text-[11px] leading-relaxed text-tinta-2">{e2eEmBlocos(e2e)}</p>
      {falso && <span className="sr-only">Este comprovante é falso: o Pix nunca foi feito.</span>}
    </div>
  );
}

function Linha({ rotulo, valor }: { rotulo: string; valor: string }) {
  return (
    <div className="flex justify-between gap-4">
      <dt className="text-tinta-3">{rotulo}</dt>
      <dd className="truncate text-right font-medium">{valor}</dd>
    </div>
  );
}
