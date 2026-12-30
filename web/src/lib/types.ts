/** Os formatos que a API devolve (JSON, enums como texto, dinheiro em centavos). */

export type Papel = "Dono" | "Caixa";

export type Usuario = { id: number; nome: string; email: string; papel: Papel; ativo: boolean; ultimoAcesso: string | null };

export type Loja = {
  id: number;
  nome: string;
  cidade: string;
  chavePix: string;
  abre: string;
  fecha: string;
  limiteDevolucaoCaixaCentavos: number;
  demo: boolean;
  expiraEm: string | null;
};

export type Eu = { usuario: Usuario; loja: Loja; agora: string };

export type StatusCobranca = "Aguardando" | "Paga" | "Divergente" | "Expirada" | "Cancelada";

export type Cobranca = {
  id: number;
  txid: string;
  valorCentavos: number;
  descricao: string | null;
  status: StatusCobranca;
  criadaEm: string;
  expiraEm: string;
  copiaECola: string;
  recebimentoId: number | null;
  valorRecebidoCentavos: number | null;
  pagaEm: string | null;
  pagador: string | null;
  criadaPor: string;
};

export type Origem = "Cobranca" | "Chave";
export type Situacao = "Disponivel" | "Bloqueado" | "ParcialmenteDevolvido" | "Devolvido";

export type PixResumo = {
  id: number;
  endToEndFinal: string;
  valorCentavos: number;
  pagador: string;
  recebidoEm: string;
  origem: Origem;
  situacao: Situacao;
  cobrancaId: number | null;
  venda: string | null;
  solto: boolean;
};

export type Pix = {
  id: number;
  endToEndId: string;
  txid: string | null;
  valorCentavos: number;
  pagadorNome: string;
  pagadorDocumento: string;
  pagadorBanco: string | null;
  recebidoEm: string;
  origem: Origem;
  situacao: Situacao;
  livreCentavos: number;
  reservadoCentavos: number;
  bloqueadoCentavos: number;
  devolvidoCentavos: number;
  cobrancaId: number | null;
  cobrancaDescricao: string | null;
  venda: string | null;
  solto: boolean;
  alertas: number;
  temMed: boolean;
};

export type Pagina<T> = { itens: T[]; total: number; numero: number; tamanho: number };

export type StatusDevolucao = "AguardandoAprovacao" | "Enviada" | "Concluida" | "Falhou" | "Recusada";

export type DevolucaoResumo = {
  id: number;
  valorCentavos: number;
  motivo: string;
  status: StatusDevolucao;
  solicitadaEm: string;
  solicitadaPor: string;
  concluidaEm: string | null;
  motivoRecusa: string | null;
  falha: string | null;
};

export type Devolucao = DevolucaoResumo & {
  recebimentoId: number;
  decididaPor: string | null;
  decididaEm: string | null;
  idDevolucao: string | null;
  pix: PixResumo;
};

export type CodigoAlerta =
  | "PixDeTeste"
  | "PagadorComMed"
  | "EstornoRapido"
  | "ValorDiferente"
  | "ForaDoHorario"
  | "ComprovanteFalso"
  | "PixRepetido"
  | "PagoForaDoPrazo"
  | "MedAberto";

export type Gravidade = "Informacao" | "Atencao" | "Perigo";

export type Alerta = {
  id: number;
  codigo: CodigoAlerta;
  gravidade: Gravidade;
  mensagem: string;
  recebimentoId: number | null;
  criadoEm: string;
  resolvidoEm: string | null;
  nota: string | null;
};

export type DetalhePix = {
  pix: Pix;
  devolucoes: DevolucaoResumo[];
  alertas: Alerta[];
  casoMedId: number | null;
  outrosDoPagador: PixResumo[];
  conferenciasDoComprovante: number;
  associadoPor: string | null;
};

export type ResultadoConferencia = "Confirmado" | "ValorNaoConfere" | "NaoEncontrado" | "Indisponivel" | "CodigoInvalido";

export type Conferencia = { resultado: ResultadoConferencia; mensagem: string; pix: PixResumo | null };

export type StatusMed = "EmAnalise" | "Devolvido" | "Contestado" | "Encerrado";
export type ResultadoMed = "Favoravel" | "Desfavoravel" | "PrazoEsgotado";
export type TipoEvidencia = "Venda" | "Entrega" | "Atendimento" | "Conversa" | "Outro";

export type CasoMed = {
  id: number;
  recebimentoId: number;
  idNotificacao: string;
  motivo: string;
  status: StatusMed;
  resultado: ResultadoMed | null;
  valorPixCentavos: number;
  bloqueadoCentavos: number;
  devolvidoCentavos: number;
  pagador: string;
  abertoEm: string;
  devolvidoEm: string | null;
  prazoContestacao: string | null;
  diasParaContestar: number | null;
  evidencias: number;
  faltando: TipoEvidencia[];
};

export type Evidencia = { id: number; tipo: TipoEvidencia; descricao: string; criadaPor: string; criadaEm: string };

export type CasoDetalhe = {
  caso: CasoMed;
  pix: Pix;
  venda: string | null;
  atendente: string | null;
  cobrancaCriadaEm: string | null;
  evidencias: Evidencia[];
  alertas: Alerta[];
  conferenciasDoComprovante: number;
  loja: string;
  lojaChave: string;
  contestadoPor: string | null;
  contestadoEm: string | null;
  regraPrazo: string;
};

export type Painel = {
  hoje: {
    recebidoCentavos: number;
    quantidade: number;
    ticketMedioCentavos: number;
    soltos: number;
    devolvidoCentavos: number;
    recebidoOntemMesmaHoraCentavos: number;
  };
  pendencias: {
    devolucoesAguardando: number;
    alertasAbertos: number;
    alertasPerigo: number;
    medAbertos: number;
    medMenorPrazoDias: number | null;
    eventosAguardando: number;
    eventosFalharam: number;
  };
  bloqueadoCentavos: number;
  barrados30Dias: { comprovantesFalsos: number; valorCentavos: number; conferencias: number };
  serie: { dia: string; recebidoCentavos: number; quantidade: number }[];
  alertas: Alerta[];
};

export type StatusEvento = "Processado" | "Aguardando" | "Falhou" | "Ignorado";

export type Evento = {
  id: number;
  eventoId: string;
  tipo: string;
  status: StatusEvento;
  tentativas: number;
  duplicatas: number;
  erro: string | null;
  ocorridoEm: string;
  recebidoEm: string;
  processadoEm: string | null;
};

export type Integracao = {
  urlWebhook: string;
  segredoFinal: string;
  segredoTrocadoEm: string;
  eventos: Evento[];
  processados: number;
  aguardando: number;
  falharam: number;
  duplicatas: number;
};

/** O comprovante que o app do "Banco Exemplo" mostra ao cliente. */
export type Comprovante = {
  endToEndId: string;
  valorCentavos: number;
  recebedor: string;
  chave: string;
  pagador: string;
  banco: string;
  em: string;
};
