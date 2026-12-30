import type { CodigoAlerta, Gravidade, ResultadoMed, Situacao, StatusCobranca, StatusDevolucao, StatusEvento, StatusMed, TipoEvidencia } from "./types";

export const SITUACAO: Record<Situacao, { texto: string; cor: string }> = {
  Disponivel: { texto: "Na conta", cor: "bg-ok" },
  Bloqueado: { texto: "Bloqueado (MED)", cor: "bg-golpe" },
  ParcialmenteDevolvido: { texto: "Devolvido em parte", cor: "bg-alerta" },
  Devolvido: { texto: "Devolvido", cor: "bg-tinta-3" },
};

export const COBRANCA: Record<StatusCobranca, { texto: string; cor: string }> = {
  Aguardando: { texto: "Esperando o Pix", cor: "bg-azul" },
  Paga: { texto: "Paga", cor: "bg-ok" },
  Divergente: { texto: "Valor diferente", cor: "bg-alerta" },
  Expirada: { texto: "Venceu", cor: "bg-tinta-3" },
  Cancelada: { texto: "Cancelada", cor: "bg-tinta-3" },
};

export const DEVOLUCAO: Record<StatusDevolucao, { texto: string; cor: string }> = {
  AguardandoAprovacao: { texto: "Espera sua aprovação", cor: "bg-alerta" },
  Enviada: { texto: "Enviada ao banco", cor: "bg-azul" },
  Concluida: { texto: "Devolvida", cor: "bg-ok" },
  Falhou: { texto: "O banco recusou", cor: "bg-golpe" },
  Recusada: { texto: "Recusada", cor: "bg-tinta-3" },
};

export const MED: Record<StatusMed, { texto: string; cor: string }> = {
  EmAnalise: { texto: "Em análise no banco", cor: "bg-alerta" },
  Devolvido: { texto: "Devolvido · dá para contestar", cor: "bg-golpe" },
  Contestado: { texto: "Contestado · aguardando", cor: "bg-azul" },
  Encerrado: { texto: "Encerrado", cor: "bg-tinta-3" },
};

export const RESULTADO_MED: Record<ResultadoMed, string> = {
  Favoravel: "a favor da loja",
  Desfavoravel: "contra a loja",
  PrazoEsgotado: "prazo esgotado",
};

export const EVIDENCIA: Record<TipoEvidencia, { nome: string; exemplo: string }> = {
  Venda: { nome: "O que foi vendido", exemplo: "Nota fiscal 4.812: 2 queijos canastra e 1 café, R$ 189,90." },
  Entrega: { nome: "Como foi entregue", exemplo: "Retirou no balcão às 14:32; imagem da câmera do caixa guardada." },
  Atendimento: { nome: "Quem atendeu", exemplo: "Bianca, no caixa 2. Lembra do cliente: pediu embalagem para presente." },
  Conversa: { nome: "Conversa com o cliente", exemplo: "Pedido feito pelo WhatsApp em 14/01, com endereço e nome." },
  Outro: { nome: "Outra prova", exemplo: "Boletim de ocorrência, registro de entrega da transportadora..." },
};

export const ALERTA: Record<CodigoAlerta, string> = {
  PixDeTeste: "Pix de teste",
  PagadorComMed: "Pagador com MED",
  EstornoRapido: "Estorno rápido",
  ValorDiferente: "Valor diferente",
  ForaDoHorario: "Fora do horário",
  ComprovanteFalso: "Comprovante falso",
  PixRepetido: "Pix repetido",
  PagoForaDoPrazo: "Pago fora do prazo",
  MedAberto: "MED aberto",
};

export const GRAVIDADE: Record<Gravidade, { texto: string; cor: string; fundo: string }> = {
  Perigo: { texto: "Perigo", cor: "bg-golpe", fundo: "bg-golpe-suave text-golpe" },
  Atencao: { texto: "Atenção", cor: "bg-alerta", fundo: "bg-alerta-suave text-alerta" },
  Informacao: { texto: "Para saber", cor: "bg-azul", fundo: "bg-papel-2 text-tinta-2" },
};

export const EVENTO: Record<StatusEvento, { texto: string; cor: string }> = {
  Processado: { texto: "Aplicado", cor: "bg-ok" },
  Aguardando: { texto: "Esperando", cor: "bg-alerta" },
  Falhou: { texto: "Falhou", cor: "bg-golpe" },
  Ignorado: { texto: "Ignorado", cor: "bg-tinta-3" },
};

export const TIPO_EVENTO: Record<string, string> = {
  "pix.recebido": "Pix recebido",
  "devolucao.concluida": "Devolução concluída",
  "devolucao.falhou": "Devolução falhou",
  "med.notificacao": "MED: notificação",
  "med.bloqueio": "MED: bloqueio",
  "med.devolucao": "MED: devolução",
  "med.rejeitada": "MED: rejeitado",
  "med.contestacao_resultado": "MED: resultado",
};
