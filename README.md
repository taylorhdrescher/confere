# Confere · o Pix caiu de verdade?

Antifraude de Pix para o pequeno comércio. O Confere mostra **na tela do caixa, em tempo real**, que
o dinheiro entrou na conta da loja, porque quem avisa é o próprio banco (por webhook assinado), e
não o print do cliente. O caixa nunca vê saldo nem extrato e ninguém precisa dar a senha do banco.
Comprovante falso, valor editado, falso estorno e golpe do MED param no balcão.

Feito em **C# / ASP.NET Core 10 + SignalR + EF Core** (API) e **Next.js 16 + React 19** (site).

![Página inicial](docs/telas/01-inicio.jpg)

## A dor que ele resolve

- **44% dos pequenos negócios** já sofreram tentativa de fraude em 12 meses, segundo pesquisa do
  Sebrae com 4.466 empresas ([TrendsCE](https://www.trendsce.com.br/2026/07/28/sebrae-alerta-que-44-dos-pequenos-negocios-ja-enfrentaram-tentativas-de-fraude/)).
- O golpe mais comum no balcão é o **comprovante falso**: o cliente mostra uma tela igualzinha à do
  banco (hoje feita até por IA), leva a mercadoria e o dinheiro nunca entra
  ([Seu Crédito Digital](https://seucreditodigital.com.br/golpe-comprovante-falso-pix/)).
- No **falso estorno**, a pessoa paga e pede a devolução "para outra chave": a loja devolve um
  dinheiro que nunca foi dela ([Atibaia.com.br](https://www.atibaia.com.br/noticia/golpe-do-falso-estorno-no-pix-veja-como-proteger-sua-loja-na-black-friday)).
- No **golpe do MED**, o pagador diz ao banco que foi fraude depois de levar a compra. O banco
  bloqueia e devolve. Desde **01/09/2026 (IN BCB 766)** a loja tem **80 dias** para contestar
  (antes eram 30), mas só ganha com provas da venda e da entrega
  ([Agência Brasil](https://agenciabrasil.ebc.com.br/economia/noticia/2026-09/nova-regra-do-pix-amplia-prazo-para-contestar-golpe)).
- O Banco Central prepara um novo radar antifraude para 2027: quem não acompanha os próprios Pix fica
  sem defesa ([Mix Vale](https://www.mixvale.com.br/2026/12/28/banco-central-cria-novo-radar-antifraude-para-o-pix-em-2027)).

A única prova de pagamento é o crédito na conta da loja. O Confere leva essa prova até o caixa.

## Como funciona

| O caixa cobra | O banco avisa: caiu | Comprovante falso |
| --- | --- | --- |
| ![QR do caixa](docs/telas/02-caixa-qr.jpg) | ![Tela verde CAIU](docs/telas/03-caixa-caiu.jpg) | ![NÃO ENTREGUE](docs/telas/04-comprovante-falso.jpg) |

1. **Cobrar.** O caixa digita o valor num teclado de maquininha e o Confere gera o **QR Pix**
   (BR Code, padrão EMV com CRC16) com um identificador da venda.
2. **Caiu.** O banco da loja manda um aviso assinado. O Confere confere a assinatura, aplica o
   pagamento e, pelo **SignalR**, a tela do caixa fica **verde inteira** (com um "plim"). Se entrou
   valor diferente do cobrado, fica âmbar e manda combinar a diferença.
3. **"Já paguei."** Sem QR? O caixa digita os **8 últimos caracteres do ID da transação** que aparece
   no comprovante, e o valor. O Confere procura nos Pix que o banco avisou: **PODE ENTREGAR**,
   **VALOR NÃO CONFERE** (comprovante editado) ou **NÃO ENTREGUE** (comprovante inventado).
4. **Devolver.** Só pela **própria transação** e para a conta de onde o dinheiro saiu: não existe
   campo para outra chave. O caixa devolve sozinho até um limite; acima dele, o dono aprova.
5. **MED.** O caso abre sozinho quando o banco avisa, com a contagem dos 80 dias, o que falta de
   prova e um **dossiê pronto para imprimir** (ou salvar em PDF) com tudo o que o Confere registrou.
6. **Alertas.** Nove padrões de golpe: Pix de teste (R$ 0,01 antes do valor alto), pagador que já
   pediu MED, estorno rápido, valor diferente, fora do horário, comprovante falso, Pix repetido,
   pago depois do vencimento e MED aberto.

| Celular do cliente (banco de mentira) | Painel do dono | Dossiê do MED |
| --- | --- | --- |
| ![Celular do cliente](docs/telas/05-celular-do-cliente.jpg) | ![Painel](docs/telas/06-painel.jpg) | ![Dossiê do MED](docs/telas/07-dossie-med.jpg) |

### O banco de mentira

Para a demonstração funcionar sem banco de verdade, o Confere traz um **banco simulado** que se
comporta como um banco real se comportaria (e às vezes pior, de propósito):

- manda os avisos por **HTTP de verdade**, assinados com o segredo da loja;
- **tenta de novo** quando a API não responde (1 s, 2 s, 4 s…);
- às vezes manda o **mesmo aviso duas vezes**;
- no MED, manda o **bloqueio antes da notificação**, fora de ordem.

A página **"celular do cliente"** (`/pagar`) é um app de banco de mentira para pagar o QR e testar
os golpes: gerar um comprovante falso, editar o valor do comprovante, mandar um Pix de teste e pedir
o MED de um Pix já pago.

![Banco e avisos](docs/telas/08-banco-e-avisos.jpg)

### Dois papéis

- **Dono:** painel, todos os Pix, devoluções, MED, alertas, integração com o banco, equipe e ajustes.
- **Caixa:** cobra, confere comprovante e vê só os Pix **de hoje**. Não vê saldo, extrato nem outros
  dias. Desligar um caixa derruba a sessão dele em todos os aparelhos na hora.

## Rodar no seu computador

Precisa do **.NET 10 SDK** e do **Node 24**. Sem banco para instalar: em desenvolvimento a API usa
SQLite num arquivo local.

```bash
# 1. API (porta 8092)
cd api/src/Confere.Api
dotnet run --launch-profile http

# 2. Site (porta 3102), em outro terminal
cd web
npm ci
npm run dev
```

Abra http://localhost:3102 e clique em **Abrir a demonstração**: o Confere cria o "Empório Boa
Vista", com 30 dias de movimento inventado, um MED com prazo correndo, alertas, devoluções e
comprovantes falsos barrados. Você entra como dona (ou como caixa). A faixa do topo abre o
"celular do cliente". Cada demonstração é apagada sozinha depois de 48 h.

A documentação interativa da API fica em http://localhost:8092/docs (OpenAPI em `/openapi/v1.json`).

## Arquitetura

```
confere/
├── api/
│   ├── src/Confere.Dominio   o domínio puro: Pix (BR Code, E2E), cobranças, recebimentos,
│   │                         devoluções, MED (prazos), alertas. Sem ASP.NET, sem banco.
│   ├── src/Confere.Api       ASP.NET Core 10 · Minimal APIs · EF Core · SignalR
│   │   ├── Comum             banco, segurança, erros, tempo real, rotinas, efeitos pós-commit
│   │   ├── Lojas             cadastro, login, equipe, a loja de demonstração
│   │   ├── Integracao        o webhook do banco: assinatura, caixa de entrada, reprocessamento
│   │   ├── Cobrancas         QR Pix do caixa
│   │   ├── Recebimentos      Pix recebidos, conferência de comprovante
│   │   ├── Devolucoes        devolução pela própria transação, aprovação do dono
│   │   ├── Med               casos de MED, provas, contestação, alertas
│   │   └── Banco             a interface com o banco e o banco simulado
│   └── tests/Confere.Testes  domínio + integração (HTTP, webhooks assinados, PostgreSQL no CI)
└── web/                      Next.js 16 · React 19 · Tailwind 4 · Motion · SignalR
```

É um **monólito modular**: um programa só, com cada pasta cuidando de um assunto. O projeto
`Confere.Dominio` não conhece ASP.NET nem banco: as regras de dinheiro (reservar, bloquear, devolver,
prazo do MED) são testadas em milissegundos, sem subir nada.

### Destaques técnicos

- **Caixa de entrada do webhook (inbox).** Todo aviso do banco é guardado antes de ser aplicado, com
  índice único por (loja, id do evento): aviso repetido só aumenta um contador. Aviso que chega antes
  do anterior (um bloqueio de MED antes da notificação) fica **esperando** e é aplicado sozinho
  quando o que faltava chega, ou pela rotina em segundo plano.
- **Assinatura com hora.** Cabeçalho `Confere-Assinatura: t=...,v1=HMAC-SHA256(segredo, "t.corpo")`,
  comparado em tempo constante (`FixedTimeEquals`), com tolerância de 5 minutos contra repetição. O
  segredo de cada loja fica **cifrado** com Data Protection e pode ser trocado.
- **Concorrência.** O Pix tem um token de versão: duas devoluções ao mesmo tempo, ou uma devolução
  enquanto o banco conclui outra, não gastam o mesmo dinheiro duas vezes. Em conflito, a operação lê
  de novo e tenta outra vez (até 3).
- **Tempo real só depois de salvar.** As notificações do SignalR saem só depois que a transação do
  banco de dados termina: a tela nunca mostra "caiu" de algo que não foi gravado. Grupos separados
  para a loja (caixas) e para o dono.
- **Multi-loja (multi-tenant).** Filtros globais do EF Core: toda consulta já sai filtrada pela loja
  de quem está logado. Pix de outra loja responde 404.
- **Dois bancos de dados.** SQLite no desenvolvimento e PostgreSQL em produção e no CI, com uma
  migração gerada para o PostgreSQL e um teste que falha se o modelo mudar sem migração nova.
- **Relógio injetado.** Vencimento do QR, prazo do MED, alerta fora do horário e demo que expira
  usam `TimeProvider`; nos testes ele é falso e começa em 15/01/2027.

### Segurança e privacidade

- Sessão em cookie `HttpOnly`; a sessão cai na hora se a pessoa for desligada (versão da sessão
  conferida a cada pedido).
- Proteção **CSRF** (token em cookie lido pelo site e devolvido no cabeçalho), exceto no webhook,
  que se prova pela assinatura.
- O **CPF de quem pagou** é guardado só mascarado (`***.977.211-**`) e, para reconhecer quem volta,
  uma impressão digital HMAC. O corpo bruto do aviso é redigido antes de ir para a caixa de entrada.
- **Limite de requisições** por IP em login, cadastro, demonstração, webhook e simulador, e por
  pessoa na conferência de comprovante.
- Erros no formato ProblemDetails, sem vazar detalhes internos; cabeçalhos de segurança no site.

### Em produção

Configure por variáveis de ambiente (o `appsettings.Development.json` é só para o computador):

| Chave | Para quê |
| --- | --- |
| `Confere__Banco=postgres` e `ConnectionStrings__Confere` | Usar o PostgreSQL |
| `Confere__ChavePagador` (32+ caracteres) | A chave da impressão digital do CPF. Trocar invalida o "mesmo pagador" |
| `Confere__PastaChaves` | Pasta **persistente** das chaves do Data Protection; sem ela, os segredos de webhook cifrados não abrem depois de reiniciar |
| `Confere__UrlPublica` | O endereço público que vai no webhook |
| `Confere__Simulador__Ativo=false` | Desliga o banco de mentira |
| `Confere__AtrasDeProxy=true` | Atrás de um proxy reverso (lê o IP real) |

## Testes

```bash
cd api && dotnet test        # 65 testes
cd web && npm run lint && npm run typecheck && npm run build
```

- **Domínio (sem ASP.NET):** BR Code e CRC16, ID de transação (E2E), saldo do Pix (livre, reservado,
  bloqueado, devolvido), devoluções parciais e limite do caixa, prazos do MED (30 → 80 dias),
  provas obrigatórias, alertas.
- **Integração (servidor de teste + HTTP):** login, CSRF, validação, papéis, sessão que cai ao
  desligar, isolamento entre lojas; webhook sem assinatura, com assinatura velha, repetido e fora de
  ordem; conferência de comprovante (real, editado, inventado); devolução concorrente; MED de ponta a
  ponta; pagamento pelo simulador; a demonstração; a rotina que vence QRs e apaga demos.

O CI (GitHub Actions) roda os testes da API num **PostgreSQL de verdade** e o lint, os tipos e o
build do site.

## Números

- Domínio: ~1.000 linhas de C# · API: ~2.800 · testes: ~1.100
- Site: ~4.700 linhas de TypeScript/React

## Fontes

- [Sebrae: 44% dos pequenos negócios já enfrentaram tentativas de fraude (TrendsCE)](https://www.trendsce.com.br/2026/07/28/sebrae-alerta-que-44-dos-pequenos-negocios-ja-enfrentaram-tentativas-de-fraude/)
- [Agência Brasil: nova regra do Pix amplia prazo para contestar golpe (IN BCB 766)](https://agenciabrasil.ebc.com.br/economia/noticia/2026-09/nova-regra-do-pix-amplia-prazo-para-contestar-golpe)
- [Seu Crédito Digital: o golpe do comprovante falso de Pix](https://seucreditodigital.com.br/golpe-comprovante-falso-pix/)
- [Atibaia.com.br: golpe do falso estorno no Pix](https://www.atibaia.com.br/noticia/golpe-do-falso-estorno-no-pix-veja-como-proteger-sua-loja-na-black-friday)
- [Mix Vale: Banco Central cria novo radar antifraude para o Pix em 2027](https://www.mixvale.com.br/2026/12/28/banco-central-cria-novo-radar-antifraude-para-o-pix-em-2027)
- [Banco Central: Pix e o padrão BR Code](https://www.bcb.gov.br/estabilidadefinanceira/pix)

## Aviso

Projeto de portfólio. O banco da demonstração é de mentira e todos os nomes, CPFs e lojas são
inventados. Não use com dinheiro de verdade sem a integração oficial de um banco (API Pix e webhooks
do seu PSP).

## Licença

[MIT](LICENSE) · Taylor Hamilton Drescher
