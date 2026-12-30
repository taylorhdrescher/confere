/**
 * Chamadas à API feitas pelo navegador.
 *
 * Sempre para o próprio site (/api/...): o Next.js repassa para a API em C#
 * (ver next.config.ts). Em todo pedido que altera algo mandamos o token
 * anti-CSRF no cabeçalho X-XSRF-TOKEN, copiado do cookie CONFERE_XSRF que a
 * API criou. Um site malicioso não consegue ler esse cookie, então não
 * consegue forjar o pedido em nome de quem está logado.
 */

export class ApiError extends Error {
  constructor(
    public status: number,
    message: string,
    public erros: Record<string, string> = {},
  ) {
    super(message);
  }
}

function lerCookie(nome: string) {
  const achado = document.cookie.split("; ").find((c) => c.startsWith(`${nome}=`));
  return achado ? decodeURIComponent(achado.slice(nome.length + 1)) : null;
}

const COOKIE_CSRF = "CONFERE_XSRF";

async function tokenCsrf(novo = false) {
  const atual = novo ? null : lerCookie(COOKIE_CSRF);
  if (atual) return atual;
  await fetch("/api/auth/csrf", { credentials: "same-origin" });
  return lerCookie(COOKIE_CSRF) ?? "";
}

/** Os erros de validação do ASP.NET vêm como { campo: ["mensagem"] }; a tela quer { campo: "mensagem" }. */
function errosDeCampo(corpo: { errors?: Record<string, string[]> }) {
  const saida: Record<string, string> = {};
  for (const [campo, msgs] of Object.entries(corpo.errors ?? {})) {
    const nome = campo.charAt(0).toLowerCase() + campo.slice(1);
    saida[nome] = traduzir(msgs[0] ?? "");
  }
  return saida;
}

/** As mensagens padrão da validação vêm em inglês: as mais comuns em português. */
function traduzir(msg: string) {
  if (/is required/i.test(msg)) return "Preencha este campo.";
  if (/not a valid e-mail/i.test(msg)) return "Esse e-mail não parece certo.";
  if (/minimum length of (\d+)/i.test(msg)) return `Use pelo menos ${msg.match(/minimum length of (\d+)/i)![1]} caracteres.`;
  if (/maximum length of (\d+)/i.test(msg)) return `Use até ${msg.match(/maximum length of (\d+)/i)![1]} caracteres.`;
  if (/must be between/i.test(msg)) return "Valor fora do permitido.";
  return msg;
}

export async function api<T>(caminho: string, init: RequestInit = {}, tokenNovo = false): Promise<T> {
  const metodo = (init.method ?? "GET").toUpperCase();
  const headers = new Headers(init.headers);
  headers.set("Accept", "application/json");
  if (metodo !== "GET") headers.set("X-XSRF-TOKEN", await tokenCsrf(tokenNovo));

  let resposta: Response;
  try {
    resposta = await fetch(caminho, { ...init, method: metodo, headers, credentials: "same-origin" });
  } catch {
    throw new ApiError(0, "Sem conexão com o servidor. Confira a internet.");
  }

  if (!resposta.ok) {
    let detalhe = resposta.status === 401 ? "Sua sessão terminou. Entre de novo." : "Algo deu errado. Tente de novo.";
    let erros: Record<string, string> = {};
    let titulo: string | undefined;
    try {
      const corpo = await resposta.json();
      titulo = corpo.title;
      erros = errosDeCampo(corpo);
      detalhe = corpo.detail ?? (Object.keys(erros).length ? "Confira os campos marcados." : corpo.title ?? detalhe);
    } catch {
      // resposta sem corpo JSON (ex.: 401 vazio)
    }
    // Token CSRF vencido (ex.: a sessão mudou em outra aba): pega um novo e tenta uma vez mais.
    if (resposta.status === 403 && titulo === "CSRF" && !tokenNovo) return api<T>(caminho, init, true);
    throw new ApiError(resposta.status, detalhe, erros);
  }

  if (resposta.status === 204) return undefined as T;
  const texto = await resposta.text();
  return (texto ? JSON.parse(texto) : undefined) as T;
}

function comCorpo(metodo: string) {
  return <T>(caminho: string, corpo?: unknown) =>
    api<T>(caminho, {
      method: metodo,
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(corpo ?? {}),
    });
}

export const post = comCorpo("POST");
export const put = comCorpo("PUT");
export const patch = comCorpo("PATCH");
