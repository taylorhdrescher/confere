/**
 * Leitura do Pix copia e cola (BR Code, formato EMV: id de 2 dígitos,
 * tamanho de 2 dígitos, valor). Só para mostrar ao "cliente" para quem ele
 * vai pagar; quem confere o CRC e decide é a API.
 */
function campos(texto: string) {
  const mapa = new Map<string, string>();
  let i = 0;
  while (i + 4 <= texto.length) {
    const id = texto.slice(i, i + 2);
    const tamanho = Number(texto.slice(i + 2, i + 4));
    if (Number.isNaN(tamanho)) break;
    mapa.set(id, texto.slice(i + 4, i + 4 + tamanho));
    i += 4 + tamanho;
  }
  return mapa;
}

export type DadosPix = { chave: string; recebedor: string; cidade: string; valorCentavos: number | null };

export function lerBrCode(codigo: string): DadosPix | null {
  const c = codigo.trim();
  if (!c.startsWith("000201")) return null;
  const raiz = campos(c);
  const conta = campos(raiz.get("26") ?? "");
  const chave = conta.get("01");
  if (!chave) return null;
  const valor = raiz.get("54");
  return {
    chave,
    recebedor: raiz.get("59") ?? "",
    cidade: raiz.get("60") ?? "",
    valorCentavos: valor ? Math.round(Number(valor) * 100) : null,
  };
}

const ALFABETO = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

/** Um ID de transação com cara de verdadeiro, mas que nenhum banco gerou. É o que o golpista faz. */
export function e2eInventado(agora = new Date()) {
  const p = (n: number) => String(n).padStart(2, "0");
  const carimbo = `${agora.getUTCFullYear()}${p(agora.getUTCMonth() + 1)}${p(agora.getUTCDate())}${p(agora.getUTCHours())}${p(agora.getUTCMinutes())}`;
  const sorteio = Array.from(crypto.getRandomValues(new Uint8Array(11)), (b) => ALFABETO[b % ALFABETO.length]).join("");
  return `E99999995${carimbo}${sorteio}`;
}
