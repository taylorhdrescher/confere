import Link from "next/link";
import { BotaoDemo } from "@/components/botao-demo";
import { Icone } from "@/components/icones";
import { Balcao } from "@/components/landing/balcao";
import { CaixaDeEntrada } from "@/components/landing/capo";
import { Golpes } from "@/components/landing/golpes";
import { PrazoMed } from "@/components/landing/prazo-med";
import { Logo } from "@/components/logo";
import { FONTES } from "@/lib/fontes";

const FAIXA = ["comprovante falso", "valor editado", "falso estorno", "pix de teste", "golpe do MED", "pix agendado que não caiu", "print de outro dia", "comprovante feito por IA"];

export default function Inicio() {
  return (
    <main className="overflow-x-clip">
      {/* ------------------------------------------------ topo */}
      <header className="mx-auto flex max-w-7xl items-center justify-between gap-4 px-5 py-5 sm:px-8">
        <Logo />
        <nav className="hidden items-center gap-7 text-sm text-tinta-2 md:flex">
          <a href="#golpes" className="hover:text-tinta">Golpes</a>
          <a href="#med" className="hover:text-tinta">MED</a>
          <a href="#como" className="hover:text-tinta">Como funciona</a>
          <a href="#fontes" className="hover:text-tinta">Fontes</a>
        </nav>
        <div className="flex items-center gap-2">
          <Link href="/entrar" className="rounded-full px-3 py-2 text-sm font-medium text-tinta-2 hover:text-tinta">Entrar</Link>
          <BotaoDemo variante="primario" className="hidden sm:inline-flex">Ver a demonstração</BotaoDemo>
        </div>
      </header>

      {/* ------------------------------------------------ hero */}
      <section className="mx-auto grid max-w-7xl items-center gap-12 px-5 pb-20 pt-8 sm:px-8 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.05fr)] lg:gap-16 lg:pt-14">
        <div>
          <p className="inline-flex items-center gap-2 rounded-full border border-linha-forte bg-cartao px-3 py-1 text-xs font-medium text-tinta-2">
            <span className="size-1.5 rounded-full bg-golpe" />
            44% dos pequenos negócios já sofreram tentativa de fraude
          </p>
          <h1 className="mt-6 font-display text-[clamp(2.7rem,5.6vw,4.7rem)] font-extrabold leading-[0.92] tracking-[-0.035em]">
            O comprovante mente.
            <br />
            <span className="relative inline-block">
              A conta, não.
              <svg viewBox="0 0 300 18" className="absolute -bottom-2 left-0 h-4 w-full" preserveAspectRatio="none" aria-hidden>
                <path d="M3 13 C 80 3, 200 3, 297 11" fill="none" stroke="var(--color-sinal)" strokeWidth="7" strokeLinecap="round" />
              </svg>
            </span>
          </h1>
          <p className="mt-7 max-w-xl text-lg leading-relaxed text-tinta-2">
            O Confere mostra no caixa, em tempo real, se o Pix entrou na conta da loja. Sem dar a senha do banco a ninguém.
            Comprovante falso, falso estorno e golpe do MED param no balcão.
          </p>
          <div className="mt-8 flex flex-wrap items-center gap-3">
            <BotaoDemo className="min-h-12 px-6 text-base">
              Abrir a demonstração <Icone nome="seta" className="size-4" />
            </BotaoDemo>
            <BotaoDemo papel="Caixa" variante="secundario" className="min-h-12 px-6 text-base">
              Entrar como caixa
            </BotaoDemo>
          </div>
          <p className="mt-4 text-xs text-tinta-3">Loja de mentira, com nomes e documentos inventados. Some sozinha em 48 horas.</p>
        </div>
        <Balcao />
      </section>

      {/* ------------------------------------------------ faixa */}
      <div className="border-y border-linha bg-tinta py-3 text-papel" aria-hidden>
        <div className="flex w-max animate-desliza gap-10 whitespace-nowrap font-display text-lg font-semibold">
          {[...FAIXA, ...FAIXA].map((g, n) => (
            <span key={n} className="flex items-center gap-10">
              {g}
              <span className="text-golpe">✕</span>
            </span>
          ))}
        </div>
      </div>

      {/* ------------------------------------------------ números */}
      <section className="mx-auto grid max-w-7xl gap-px overflow-hidden px-5 py-20 sm:grid-cols-3 sm:px-8">
        {[
          { n: "44%", t: "dos MEIs e pequenas empresas sofreram tentativa de fraude em 12 meses.", f: "Sebrae, 4.466 entrevistados" },
          { n: "80 dias", t: "para a loja contestar um MED, desde 01/09/2026. Antes eram 30.", f: "IN BCB 766" },
          { n: "1 prova", t: "de pagamento vale: o crédito na conta da loja. O print do cliente não prova nada.", f: "por isso o Confere existe" },
        ].map((x) => (
          <div key={x.n} className="border-t border-linha-forte py-6 sm:pr-8">
            <p className="num font-display text-6xl font-extrabold tracking-tight">{x.n}</p>
            <p className="mt-3 max-w-xs text-[15px] leading-snug text-tinta-2">{x.t}</p>
            <p className="mt-3 text-xs text-tinta-3">{x.f}</p>
          </div>
        ))}
      </section>

      {/* ------------------------------------------------ golpes */}
      <section id="golpes" className="mx-auto max-w-7xl scroll-mt-10 px-5 pb-24 sm:px-8">
        <p className="text-xs font-semibold uppercase tracking-[0.2em] text-tinta-3">Os golpes do balcão</p>
        <h2 className="mt-3 max-w-3xl font-display text-4xl font-bold leading-[1.02] tracking-tight sm:text-5xl">
          Cinco jeitos de levar a mercadoria sem pagar. Cinco jeitos de parar.
        </h2>
        <div className="mt-12">
          <Golpes />
        </div>
      </section>

      {/* ------------------------------------------------ MED */}
      <section id="med" className="scroll-mt-10 bg-noite py-24 text-papel">
        <div className="mx-auto max-w-7xl px-5 sm:px-8">
          <div className="grid gap-12 lg:grid-cols-[minmax(0,0.8fr)_minmax(0,1.2fr)] lg:gap-20">
            <div>
              <p className="text-xs font-semibold uppercase tracking-[0.2em] text-sinal">MED: o golpe depois da venda</p>
              <h2 className="mt-3 font-display text-4xl font-bold leading-[1.02] tracking-tight sm:text-5xl">O prazo para se defender agora é de 80 dias. Ele corre sozinho.</h2>
              <p className="mt-6 text-[15px] leading-relaxed text-papel/70">
                Quando o pagador diz ao banco que foi golpe, o banco bloqueia e devolve o dinheiro. A loja só recupera se contestar a tempo e com provas.
                O Confere abre o caso sozinho, conta os dias, diz o que falta e monta o dossiê.
              </p>
            </div>
            <PrazoMed />
          </div>
        </div>
      </section>

      {/* ------------------------------------------------ como funciona */}
      <section id="como" className="mx-auto max-w-7xl scroll-mt-10 px-5 py-24 sm:px-8">
        <div className="grid gap-12 lg:grid-cols-2 lg:gap-16">
          <div>
            <p className="text-xs font-semibold uppercase tracking-[0.2em] text-tinta-3">Por baixo do capô</p>
            <h2 className="mt-3 font-display text-4xl font-bold leading-[1.02] tracking-tight sm:text-5xl">Quem avisa é o banco. O Confere confere a assinatura.</h2>
            <ul className="mt-8 space-y-5 text-[15px] leading-relaxed text-tinta-2">
              {[
                ["cadeado", "Cada aviso do banco vem assinado (HMAC-SHA256) e com hora: aviso forjado ou velho é recusado."],
                ["recibo", "O mesmo aviso duas vezes conta uma só. Aviso fora de ordem espera o que falta e é aplicado depois."],
                ["raio", "O caixa vê o “CAIU” em tempo real, sem atualizar a página."],
                ["escudo", "O caixa nunca vê saldo nem extrato. O CPF de quem pagou é guardado mascarado; para reconhecer quem volta, só a impressão digital (HMAC)."],
                ["devolver", "Devolução só pela própria transação, com limite para o caixa e aprovação do dono."],
              ].map(([icone, texto]) => (
                <li key={texto} className="flex gap-4">
                  <span className="grid size-9 shrink-0 place-items-center rounded-xl bg-tinta text-sinal">
                    <Icone nome={icone as "cadeado"} className="size-[18px]" />
                  </span>
                  {texto}
                </li>
              ))}
            </ul>
          </div>
          <div className="lg:pt-24">
            <CaixaDeEntrada />
            <p className="mt-3 text-xs text-tinta-3">Encenação da caixa de entrada de avisos. Na demonstração, um banco de mentira manda avisos de verdade, com repetições e fora de ordem de propósito.</p>
          </div>
        </div>
      </section>

      {/* ------------------------------------------------ chamada final */}
      <section className="mx-auto max-w-7xl px-5 pb-24 sm:px-8">
        <div className="relative overflow-hidden rounded-[2.5rem] bg-sinal px-6 py-14 sm:px-14 sm:py-20">
          <h2 className="max-w-3xl font-display text-[clamp(2.4rem,5.5vw,4.5rem)] font-extrabold leading-[0.95] tracking-tight">
            Abra o caixa, pague com o celular de mentira e tente enganar.
          </h2>
          <p className="mt-5 max-w-xl text-[15px] text-tinta/75">A demonstração tem um “celular do cliente” com os golpes prontos: comprovante falso, valor editado, Pix de teste e pedido de MED.</p>
          <div className="mt-8 flex flex-wrap gap-3">
            <BotaoDemo papel="Caixa" variante="primario" className="min-h-12 px-6 text-base">Abrir o caixa</BotaoDemo>
            <BotaoDemo variante="secundario" className="min-h-12 px-6 text-base">Ver o painel do dono</BotaoDemo>
          </div>
          <svg viewBox="0 0 32 32" className="pointer-events-none absolute -bottom-10 -right-6 size-72 opacity-[0.12] sm:size-96" aria-hidden>
            <path d="M7 3h18v24l-3-2-3 2-3-2-3 2-3-2-3 2z" />
          </svg>
        </div>
      </section>

      {/* ------------------------------------------------ fontes */}
      <footer id="fontes" className="border-t border-linha">
        <div className="mx-auto grid max-w-7xl gap-10 px-5 py-14 sm:px-8 md:grid-cols-[1fr_2fr]">
          <div>
            <Logo />
            <p className="mt-3 max-w-xs text-sm text-tinta-3">Projeto de portfólio. O banco da demonstração é de mentira; não use com dinheiro de verdade.</p>
          </div>
          <div>
            <p className="text-xs font-semibold uppercase tracking-[0.2em] text-tinta-3">Fontes</p>
            <ul className="mt-4 grid gap-2 text-sm sm:grid-cols-2">
              {FONTES.map((f) => (
                <li key={f.url}>
                  <a href={f.url} target="_blank" rel="noreferrer" className="text-tinta-2 underline decoration-linha-forte underline-offset-4 hover:text-tinta hover:decoration-tinta">
                    {f.titulo}
                  </a>
                </li>
              ))}
            </ul>
          </div>
        </div>
      </footer>
    </main>
  );
}
