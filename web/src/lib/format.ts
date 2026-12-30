/*
 * Formatação em português do Brasil, sempre no horário de Brasília (a loja
 * é daqui, mesmo que o navegador esteja em outro fuso).
 */

const FUSO = "America/Sao_Paulo";

const brl = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" });

/** 12345 → "R$ 123,45" */
export const reais = (centavos: number) => brl.format(centavos / 100);

/** 12345 → "123,45" (sem o "R$", para números grandes de destaque) */
export const reaisSemSimbolo = (centavos: number) =>
  (centavos / 100).toLocaleString("pt-BR", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

/** "14:32" */
export const hora = (instante: string) => new Date(instante).toLocaleTimeString("pt-BR", { timeZone: FUSO, hour: "2-digit", minute: "2-digit" });

/** "15/01 14:32" */
export const quando = (instante: string) =>
  new Date(instante).toLocaleString("pt-BR", { timeZone: FUSO, day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit" });

/** "15/01/2027" */
export const dataBr = (instante: string) => new Date(instante).toLocaleDateString("pt-BR", { timeZone: FUSO, day: "2-digit", month: "2-digit", year: "numeric" });

/** "15 de janeiro de 2027" */
export const dataLonga = (instante: string) => new Date(instante).toLocaleDateString("pt-BR", { timeZone: FUSO, day: "numeric", month: "long", year: "numeric" });

/** Dia sem hora ("2027-01-15") → "qui 15" */
export function diaCurto(iso: string) {
  const [a, m, d] = iso.split("-").map(Number);
  const dt = new Date(Date.UTC(a, m - 1, d, 15));
  return dt.toLocaleDateString("pt-BR", { timeZone: FUSO, weekday: "short", day: "numeric" }).replace(".", "");
}

/** "agora", "há 5 min", "há 2 h", "ontem", "há 3 dias" */
export function ha(instante: string, agora = Date.now()) {
  const s = Math.max(0, (agora - new Date(instante).getTime()) / 1000);
  if (s < 45) return "agora";
  if (s < 3600) return `há ${Math.round(s / 60)} min`;
  if (s < 86400) return `há ${Math.round(s / 3600)} h`;
  const dias = Math.round(s / 86400);
  return dias === 1 ? "ontem" : `há ${dias} dias`;
}

/** "E9999…07fGZfpr": o E2E inteiro não cabe; o final é o que o caixa confere. */
export const e2eCurto = (e2e: string) => `${e2e.slice(0, 5)}…${e2e.slice(-8)}`;

/** Agrupa o E2E de 4 em 4 para ler em voz alta sem se perder. */
export const e2eEmBlocos = (e2e: string) => e2e.replace(/(.{4})/g, "$1 ").trim();

/** O valor que a pessoa digita no teclado do caixa ("1234" → 1234 centavos). */
export function centavosDeTexto(texto: string) {
  const digitos = texto.replace(/\D/g, "").slice(0, 9);
  return digitos ? Number(digitos) : 0;
}

/** "08:00:00" → "08:00" */
export const hhmm = (t: string) => t.slice(0, 5);
