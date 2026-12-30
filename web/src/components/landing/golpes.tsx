"use client";

import { AnimatePresence, motion } from "motion/react";
import { useState } from "react";

const GOLPES = [
  {
    nome: "Comprovante falso",
    golpe: ["Cliente mostra um comprovante feito no app de edição (ou por IA).", "O caixa olha a tela, vê o verde e o valor certo.", "Libera a mercadoria. O dinheiro nunca existiu."],
    confere: "O caixa digita os 8 últimos caracteres do código. Se o banco da loja não avisou esse Pix, a tela fica vermelha: NÃO ENTREGUE. O dono recebe o alerta na hora.",
    selo: "o caixa não precisa saber nada de banco",
  },
  {
    nome: "Valor editado",
    golpe: ["Cliente paga R$ 38,99.", "Edita o comprovante para R$ 389,90.", "Leva dez vezes mais do que pagou."],
    confere: "O código existe, mas o Confere compara com o valor que de fato entrou na conta: VALOR NÃO CONFERE. Sem discussão no balcão: é o número do banco.",
    selo: "o valor do banco, não o da tela",
  },
  {
    nome: "Falso estorno",
    golpe: ["“Paguei R$ 500 em vez de R$ 50, me devolve?”", "Pede para devolver numa chave diferente.", "A loja manda um Pix novo, e depois descobre que o primeiro nem caiu (ou volta pelo MED)."],
    confere: "Não existe campo de destino: a devolução sai sempre pela própria transação, para quem pagou. Acima do limite do caixa, só com aprovação do dono. Pedido minutos depois do pagamento acende o alerta.",
    selo: "devolução só pela transação original",
  },
  {
    nome: "Pix de teste",
    golpe: ["Golpista com conta roubada manda R$ 0,01.", "Funcionou? Minutos depois, R$ 1.250 no mesmo CPF.", "Leva a mercadoria; o dono da conta pede o MED."],
    confere: "O Confere reconhece o mesmo pagador (pela impressão digital do CPF, sem guardar o documento) e avisa: centavos e, em seguida, valor alto. Segure a entrega e confirme a identidade.",
    selo: "padrão de conta roubada",
  },
  {
    nome: "Golpe do MED",
    golpe: ["Compra, leva, e depois diz ao banco que foi fraude.", "O banco bloqueia e devolve o dinheiro ao pagador.", "A loja perde a mercadoria e o dinheiro, e o prazo para se defender corre."],
    confere: "Cada MED vira um caso com o prazo de 80 dias contando, a lista do que falta (o que foi vendido, como foi entregue) e um dossiê pronto para imprimir e contestar.",
    selo: "IN BCB 766: 80 dias para contestar",
  },
];

export function Golpes() {
  const [i, setI] = useState(0);
  const g = GOLPES[i];
  return (
    <div className="grid gap-6 lg:grid-cols-[17rem_minmax(0,1fr)] lg:gap-10">
      <div className="flex gap-2 overflow-x-auto pb-1 rolagem-fina lg:flex-col lg:overflow-visible" role="tablist" aria-label="Golpes">
        {GOLPES.map((x, n) => (
          <button
            key={x.nome}
            role="tab"
            aria-selected={n === i}
            onClick={() => setI(n)}
            className={`group flex shrink-0 items-center gap-3 rounded-2xl px-4 py-3 text-left text-sm font-semibold transition lg:py-4 ${
              n === i ? "bg-noite text-papel" : "text-tinta-2 hover:bg-papel-2"
            }`}
          >
            <span className={`num font-mono text-xs ${n === i ? "text-sinal" : "text-tinta-3"}`}>0{n + 1}</span>
            {x.nome}
          </button>
        ))}
      </div>

      <AnimatePresence mode="wait">
        <motion.div
          key={g.nome}
          initial={{ opacity: 0, y: 14 }}
          animate={{ opacity: 1, y: 0 }}
          exit={{ opacity: 0, y: -8 }}
          transition={{ duration: 0.25 }}
          className="grid gap-4 md:grid-cols-2"
          role="tabpanel"
        >
          <div className="rounded-3xl border border-golpe/20 bg-golpe-suave/50 p-6">
            <p className="text-xs font-semibold uppercase tracking-[0.18em] text-golpe">Como o golpe acontece</p>
            <ol className="mt-5 space-y-4">
              {g.golpe.map((passo, n) => (
                <motion.li
                  key={passo}
                  initial={{ opacity: 0, x: -10 }}
                  animate={{ opacity: 1, x: 0 }}
                  transition={{ delay: 0.08 * n }}
                  className="flex gap-3 text-[15px] leading-snug"
                >
                  <span className="num mt-0.5 grid size-6 shrink-0 place-items-center rounded-full bg-golpe text-[11px] font-bold text-white">{n + 1}</span>
                  {passo}
                </motion.li>
              ))}
            </ol>
          </div>
          <div className="flex flex-col rounded-3xl bg-noite p-6 text-papel">
            <p className="text-xs font-semibold uppercase tracking-[0.18em] text-sinal">Com o Confere</p>
            <p className="mt-5 text-[15px] leading-relaxed text-papel/85">{g.confere}</p>
            <p className="mt-auto pt-6">
              <span className="inline-flex items-center gap-2 rounded-full bg-sinal px-3 py-1 text-xs font-bold text-tinta">
                <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="3">
                  <path d="m5 12 5 5L20 7" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
                {g.selo}
              </span>
            </p>
          </div>
        </motion.div>
      </AnimatePresence>
    </div>
  );
}
