"use client";

import { AnimatePresence, motion } from "motion/react";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useState, useSyncExternalStore } from "react";
import { Comprovante } from "@/components/comprovante";
import { Icone } from "@/components/icones";
import { Logo } from "@/components/logo";
import { Girando } from "@/components/ui";
import { ApiError, post } from "@/lib/api";
import { e2eInventado, lerBrCode } from "@/lib/brcode";
import { centavosDeTexto, reais } from "@/lib/format";
import type { Comprovante as TComprovante } from "@/lib/types";

/** Um comprovante na memória do "celular". `falso`: nunca houve Pix. `exibido`: o valor que o golpista pôs na tela. */
type Guardado = TComprovante & { falso?: boolean; exibidoCentavos?: number; med?: boolean };

const CHAVE = "confere-celular";
const NOMES = ["Joana Silva Prado", "Rogério Antunes Pacheco", "Camila Duarte Reis", "Marcos Vinícius Leal", "Tereza Nunes Barros"];

// ---- os comprovantes ficam no aparelho (localStorage), como num app de banco
const ouvintes = new Set<() => void>();
function lerGuardados(): Guardado[] {
  try {
    return JSON.parse(localStorage.getItem(CHAVE) ?? "[]");
  } catch {
    return [];
  }
}
let cache: Guardado[] | null = null;
function guardar(lista: Guardado[]) {
  cache = lista.slice(0, 20);
  localStorage.setItem(CHAVE, JSON.stringify(cache));
  ouvintes.forEach((f) => f());
}
function useGuardados() {
  return useSyncExternalStore(
    (f) => {
      ouvintes.add(f);
      return () => ouvintes.delete(f);
    },
    () => (cache ??= lerGuardados()),
    () => VAZIO,
  );
}
const VAZIO: Guardado[] = [];

function Celular() {
  const codigoInicial = useSearchParams().get("codigo") ?? "";
  const guardados = useGuardados();
  const [codigo, setCodigo] = useState(codigoInicial);
  const [pagador, setPagador] = useState(NOMES[0]);
  const [valorDigitado, setValorDigitado] = useState("");
  const [aberto, setAberto] = useState<Guardado | null>(null);
  const [carregando, setCarregando] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [editando, setEditando] = useState("");


  const dados = lerBrCode(codigo);
  const valor = dados?.valorCentavos ?? centavosDeTexto(valorDigitado);

  async function executar(nome: string, acao: () => Promise<void>) {
    setCarregando(nome);
    setErro(null);
    setAviso(null);
    try {
      await acao();
    } catch (e) {
      setErro(e instanceof ApiError ? e.message : "Não deu certo.");
    } finally {
      setCarregando(null);
    }
  }

  function mostrar(g: Guardado) {
    guardar([g, ...guardados.filter((x) => x.endToEndId !== g.endToEndId)]);
    setAberto(g);
    setEditando("");
  }

  const pagar = () =>
    executar("pagar", async () => {
      const c = await post<TComprovante>("/api/publico/banco/pagar", { copiaECola: codigo, pagador, valorCentavos: dados?.valorCentavos ? null : valor });
      mostrar(c);
    });

  const falso = () => {
    if (!dados) return setErro("Cole o código Pix do caixa: o comprovante falso copia o nome da loja e o valor dele.");
    mostrar({
      endToEndId: e2eInventado(),
      valorCentavos: valor || 100_00,
      recebedor: dados.recebedor,
      chave: dados.chave,
      pagador,
      banco: "Banco Exemplo",
      em: new Date().toISOString(),
      falso: true,
    });
    setAviso("Comprovante inventado: nenhum Pix saiu. Mostre para o caixa conferir.");
  };

  const teste = () =>
    executar("teste", async () => {
      if (!dados) throw new ApiError(0, "Cole o código Pix do caixa primeiro.");
      const c = await post<TComprovante>("/api/publico/banco/pagar-chave", { chave: dados.chave, pagador, valorCentavos: 1 });
      guardar([c, ...guardados]);
      setAviso("R$ 0,01 enviados. Agora pague o valor alto, com o mesmo nome: o dono vai receber o alerta de Pix de teste.");
    });

  const pedirMed = (g: Guardado) =>
    executar("med", async () => {
      await post("/api/publico/banco/med", { endToEndId: g.endToEndId, motivo: "Diz que não reconhece o Pix (golpe)" });
      const atualizado = { ...g, med: true };
      guardar(guardados.map((x) => (x.endToEndId === g.endToEndId ? atualizado : x)));
      setAberto(atualizado);
      setAviso("Pedido de devolução (MED) aberto. Em segundos o banco da loja bloqueia e devolve; veja o painel do dono.");
    });

  const editar = () => {
    if (!aberto) return;
    const novo = { ...aberto, exibidoCentavos: centavosDeTexto(editando) || aberto.valorCentavos };
    guardar(guardados.map((x) => (x.endToEndId === aberto.endToEndId ? novo : x)));
    setAberto(novo);
    setAviso("Valor do comprovante alterado na tela. O que entrou na conta da loja continua o mesmo.");
  };

  return (
    <div className="mx-auto grid max-w-6xl gap-10 px-5 py-8 lg:grid-cols-[minmax(0,26rem)_minmax(0,1fr)] lg:gap-16 lg:py-14">
      {/* ------------- o celular */}
      <div className="mx-auto w-full max-w-[26rem]">
        <div className="relative overflow-hidden rounded-[2.75rem] border-[10px] border-tinta bg-[#f1f0fb] shadow-2xl">
          <div className="bg-gradient-to-br from-[#2b2a6b] to-[#4b3fd1] px-6 pb-8 pt-6 text-white">
            <div className="flex items-center justify-between text-xs opacity-70">
              <span>Banco Exemplo</span>
              <span>de mentira</span>
            </div>
            <p className="mt-6 text-sm opacity-80">Olá, {pagador.split(" ")[0]}</p>
            <p className="font-display text-2xl font-bold">{aberto ? "Comprovante" : "Pagar com Pix"}</p>
          </div>

          <div className="-mt-4 min-h-[30rem] rounded-t-[1.75rem] bg-[#f1f0fb] p-5">
            <AnimatePresence mode="wait">
              {aberto ? (
                <motion.div key="comprovante" initial={{ opacity: 0, y: 16 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0 }}>
                  <Comprovante
                    valorCentavos={aberto.exibidoCentavos ?? aberto.valorCentavos}
                    recebedor={aberto.recebedor}
                    pagador={aberto.pagador}
                    banco={aberto.banco}
                    e2e={aberto.endToEndId}
                    em={aberto.em}
                    falso={aberto.falso}
                  />
                  {aberto.med && <p className="mt-3 rounded-xl bg-golpe-suave px-3 py-2 text-xs text-golpe">Você pediu este dinheiro de volta (MED).</p>}
                  <button onClick={() => setAberto(null)} className="mt-4 w-full rounded-2xl bg-[#2b2a6b] py-3.5 text-sm font-semibold text-white">
                    Fazer outro Pix
                  </button>
                </motion.div>
              ) : (
                <motion.div key="pagar" initial={{ opacity: 0, y: 16 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0 }} className="space-y-4">
                  <label className="block">
                    <span className="text-xs font-medium text-tinta-2">Pix copia e cola</span>
                    <textarea
                      value={codigo}
                      onChange={(e) => setCodigo(e.target.value)}
                      rows={3}
                      placeholder="Cole aqui o código da tela do caixa"
                      className="mt-1 w-full resize-none rounded-2xl border border-[#d9d7f0] bg-white p-3 font-mono text-[11px] text-tinta outline-none focus:border-[#4b3fd1]"
                    />
                  </label>
                  {codigo && !dados && <p className="text-xs text-golpe">Esse código não parece um Pix.</p>}
                  {dados && (
                    <div className="rounded-2xl bg-white p-4">
                      <p className="text-xs text-tinta-3">Para</p>
                      <p className="font-semibold">{dados.recebedor}</p>
                      <p className="text-xs text-tinta-3">{dados.cidade} · chave {dados.chave.slice(0, 8)}…</p>
                      <p className="mt-3 text-xs text-tinta-3">Valor</p>
                      {dados.valorCentavos ? (
                        <p className="num font-display text-3xl font-bold">{reais(dados.valorCentavos)}</p>
                      ) : (
                        <input
                          inputMode="numeric"
                          value={valorDigitado ? reais(centavosDeTexto(valorDigitado)) : ""}
                          onChange={(e) => setValorDigitado(e.target.value)}
                          placeholder="R$ 0,00"
                          className="num w-full font-display text-3xl font-bold outline-none"
                        />
                      )}
                    </div>
                  )}
                  <label className="block">
                    <span className="text-xs font-medium text-tinta-2">Seu nome (inventado)</span>
                    <select value={pagador} onChange={(e) => setPagador(e.target.value)} className="mt-1 w-full rounded-2xl border border-[#d9d7f0] bg-white p-3 text-sm outline-none">
                      {NOMES.map((n) => (
                        <option key={n}>{n}</option>
                      ))}
                    </select>
                  </label>
                  <button
                    onClick={pagar}
                    disabled={!dados || !valor || carregando !== null}
                    className="flex w-full items-center justify-center gap-2 rounded-2xl bg-[#4b3fd1] py-4 font-semibold text-white transition active:scale-[0.98] disabled:opacity-40"
                  >
                    {carregando === "pagar" && <Girando />} Pagar {valor ? reais(valor) : ""}
                  </button>

                  {guardados.length > 0 && (
                    <div className="pt-2">
                      <p className="text-xs font-medium text-tinta-2">Seus comprovantes</p>
                      <ul className="mt-2 space-y-1.5">
                        {guardados.slice(0, 5).map((g) => (
                          <li key={g.endToEndId}>
                            <button onClick={() => setAberto(g)} className="flex w-full items-center justify-between rounded-xl bg-white px-3 py-2 text-left text-xs">
                              <span className="truncate">{g.recebedor}</span>
                              <span className="num font-semibold">
                                {reais(g.exibidoCentavos ?? g.valorCentavos)}
                                {g.falso && <span className="ml-1.5 text-golpe">· falso</span>}
                              </span>
                            </button>
                          </li>
                        ))}
                      </ul>
                    </div>
                  )}
                </motion.div>
              )}
            </AnimatePresence>
          </div>
        </div>
        {erro && <p role="alert" className="mt-4 rounded-2xl bg-golpe-suave px-4 py-3 text-sm text-golpe">{erro}</p>}
        {aviso && <p role="status" className="mt-4 rounded-2xl bg-tinta px-4 py-3 text-sm text-papel">{aviso}</p>}
      </div>

      {/* ------------- o "modo golpista" */}
      <div>
        <Logo />
        <h1 className="mt-6 font-display text-4xl font-extrabold leading-[0.95] tracking-tight sm:text-5xl">O celular do cliente</h1>
        <p className="mt-4 max-w-xl text-tinta-2">
          Um app de banco de mentira. Ele não grava nada na loja: só manda os avisos assinados para o Confere, como um banco de verdade faria.
          Agora tente enganar o caixa.
        </p>

        <div className="mt-8 grid gap-3 sm:grid-cols-2">
          <Golpe titulo="Comprovante falso" texto="Gera um comprovante igualzinho, com ID de transação inventado. Nenhum Pix sai." onClick={falso} />
          <Golpe titulo="Pix de teste" texto="Manda R$ 0,01 na chave da loja. Depois pague o valor alto com o mesmo nome." onClick={teste} carregando={carregando === "teste"} />
          <div className="rounded-3xl border border-linha bg-cartao p-5 sm:col-span-2">
            <p className="font-display text-lg font-bold">Editar o valor do comprovante</p>
            <p className="mt-1 text-sm text-tinta-2">Pague pouco, abra o comprovante e troque o valor que aparece.</p>
            <div className="mt-4 flex gap-2">
              <input
                inputMode="numeric"
                disabled={!aberto || aberto.falso}
                value={editando ? reais(centavosDeTexto(editando)) : ""}
                onChange={(e) => setEditando(e.target.value)}
                placeholder={aberto && !aberto.falso ? "novo valor" : "abra um comprovante real"}
                className="num min-w-0 flex-1 rounded-full border border-linha-forte bg-papel px-4 py-2 text-sm outline-none disabled:opacity-50"
              />
              <button onClick={editar} disabled={!aberto || aberto.falso || !editando} className="rounded-full bg-tinta px-4 py-2 text-sm font-semibold text-papel disabled:opacity-30">
                Trocar
              </button>
            </div>
          </div>
          <div className="rounded-3xl border border-golpe/25 bg-golpe-suave/50 p-5 sm:col-span-2">
            <p className="font-display text-lg font-bold">Golpe do MED</p>
            <p className="mt-1 text-sm text-tinta-2">
              Depois de levar a mercadoria, diga ao banco que foi golpe. O banco da loja bloqueia e devolve o dinheiro, e manda os avisos fora de ordem de propósito.
            </p>
            <button
              onClick={() => aberto && pedirMed(aberto)}
              disabled={!aberto || aberto.falso || aberto.med || carregando !== null}
              className="mt-4 inline-flex items-center gap-2 rounded-full bg-golpe px-5 py-2.5 text-sm font-semibold text-white disabled:opacity-35"
            >
              {carregando === "med" && <Girando />} Pedir este Pix de volta
            </button>
            {!aberto && <p className="mt-2 text-xs text-tinta-3">Abra um comprovante de um Pix de verdade primeiro.</p>}
          </div>
        </div>

        <p className="mt-8 flex items-center gap-2 text-sm text-tinta-3">
          <Icone nome="caixa" className="size-4" />
          Está sem a tela do caixa? <Link href="/caixa" className="font-semibold text-tinta underline underline-offset-4">Abrir o caixa</Link>
        </p>
      </div>
    </div>
  );
}

function Golpe({ titulo, texto, onClick, carregando = false }: { titulo: string; texto: string; onClick: () => void; carregando?: boolean }) {
  return (
    <button onClick={onClick} className="group rounded-3xl border border-linha bg-cartao p-5 text-left transition hover:-translate-y-0.5 hover:border-tinta">
      <p className="flex items-center justify-between font-display text-lg font-bold">
        {titulo}
        {carregando ? <Girando /> : <Icone nome="seta" className="size-4 transition group-hover:translate-x-1" />}
      </p>
      <p className="mt-1 text-sm text-tinta-2">{texto}</p>
    </button>
  );
}

export default function Pagar() {
  return (
    <main className="min-h-dvh">
      <Suspense>
        <Celular />
      </Suspense>
    </main>
  );
}
