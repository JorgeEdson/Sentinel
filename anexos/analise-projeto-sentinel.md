# Análise do projeto Sentinel — base para aula de Microserviços

*Análise feita em 08/12/2026 sobre C:\projetos\Sentinel e o deck "Microserviços na prática: arquitetura, trade-offs e decisões reais".*

## 0. Andamento

**Build validado em 08/12/2026: a solução inteira (`Sentinel.slnx`) compilou e rodou sem erros.**

**Etapa 1 concluída em 08/12/2026:**
- Elasticsearch removido. **PostgreSQL 17, um container por serviço** (`postgres-sensores` :5433, `postgres-analise` :5434, `postgres-alertas` :5435), com EF Core 10 e `EnsureCreated`.
- RabbitMQ 4 com topologia em `infra/rabbitmq/definitions.json` (+ `rabbitmq.conf`). Healthchecks no compose, `depends_on: service_healthy`, hosts via variáveis de ambiente.
- Os 3 projetos migrados para **.NET 10**. RabbitMQ.Client mantido na 6.8.1 (a 7.x é toda assíncrona e exigiria reescrever o código).
- Monitoramento: publisher confirms, mensagens persistentes, lock no canal, `GET /leituras`.
- Análise: consumidor registrado como HostedService (antes **nunca iniciava**), ack só após processar, sem `async void`, regra isolada em `Dominio/ClassificadorRisco.cs`, `GET /analises`.
- Contrato alinhado (`Horario`), enums como texto, IDs com `Guid.CreateVersion7()` (GeradorIdUtil removido).
- Alertas.Acoes: compila, grids configurados, lógica de remoção corrigida, lê `appsettings`, grava ações no Postgres e copia `.wav`/`appsettings` para a saída.
- README na raiz com instruções de execução e pontos para discutir em aula.
- Pendente: `.github/workflows/cicd.yml` do Monitoramento é protegido para escrita remota e precisa ser atualizado manualmente.

**Comunicação síncrona × assíncrona implementada em 08/12/2026 (Sentinel.Relatorios):**
- `/relatorios/sincrono/maquinas/{id}`: API Composition via HTTP (typed clients) para `GET /leituras` e `GET /analises`, com `AddStandardResilienceHandler` (timeout de 2s por tentativa, 2 retries, circuit breaker de 15s) e resposta parcial quando uma dependência falha.
- `/relatorios/assincrono/maquinas` e `/maquinas/{id}`: modelo de leitura em `postgres-relatorios` (:5436), alimentado por `relatorios-leituras-queue` e `relatorios-alertas-queue`, ligadas às exchanges existentes sem alterar os produtores. O consumidor é idempotente pelo Id do evento.
- Roteiro da demo (stop/pause/start de containers) no README e no `Sentinel.Relatorios.http`.

**API Gateway implementado em 08/12/2026 (Sentinel.Gateway, YARP 2.3, porta 8000):**
- Rotas públicas `/api/leituras` (POST/GET), `/api/analises` e `/api/relatorios/**`, declaradas na seção `ReverseProxy` do `appsettings.json`, com transformações de caminho.
- Autenticação JWT centralizada, com políticas por perfil (`dispositivo` para ingestão, `operador` para consulta) e endpoint `/auth/token` só para a demo. A identidade segue para os serviços em `X-Usuario`/`X-Perfil`.
- Rate limiting por cliente (consulta 10 req/10s, ingestão 60 req/10s), com 429 e `Retry-After`.
- `X-Correlation-Id` gerado ou reaproveitado, devolvido na resposta e registrado nos logs.
- Roteiro 401 → 403 → 200 → 429 no `Sentinel.Gateway.http` e no README.

**Health checks implementados em 08/12/2026:**
- `/health/live` (sem dependências) e `/health/ready` (banco próprio via `AddDbContextCheck` e RabbitMQ via um `RabbitMQHealthCheck` escrito à mão) em Monitoramento, Análise e Relatórios.
- O impacto do RabbitMQ varia por serviço: Degraded no Monitoramento e no Relatórios, Unhealthy na Análise.
- O Relatórios expõe `/health/dependencias` (Monitoramento e Análise), só informativo e fora do readiness, para evitar falha em cascata.
- O gateway tem health check ativo do YARP (`/health/ready` a cada 5s, 2 falhas seguidas tiram o destino do roteamento) e o endpoint `/health/destinos`.
- Healthcheck no docker-compose via `curl`, instalado nas imagens; `docker ps` mostra healthy/unhealthy.

**Observabilidade implementada em 08/12/2026 (OpenTelemetry 1.21 + Aspire Dashboard em :18888):**
- Traces, métricas e logs via OTLP em Gateway, Monitoramento, Análise e Relatórios (`Observabilidade/Telemetria.cs`), e traces também no painel desktop (Alertas.Acoes).
- Instrumentação de ASP.NET Core, HttpClient e Npgsql. Os endpoints `/health` ficam filtrados para não poluir os traces.
- Propagação W3C `traceparent` feita à mão nos headers do RabbitMQ (`PropagacaoMensageria.cs`), com spans producer/consumer seguindo as semantic conventions de messaging.
- Fan-in na Análise com span links para as 3 leituras do grupo.
- Métricas de negócio: `sentinel.leituras.registradas`, `sentinel.analises.realizadas`, `sentinel.analises.tempo_agrupamento`.
- `X-Correlation-Id` do gateway registrado como atributo `sentinel.correlation_id` nos spans.

**Resiliência implementada em 08/12/2026:**
- **Retry com atraso e DLQ no RabbitMQ**, sem plugin: exchange `sentinel.reprocessamento`, filas `*-retry-queue` (TTL de 5s) e `*-dlq`, tudo configurado por policies no `definitions.json`. O `Reprocessamento.cs` (Análise e Relatórios) separa erro transitório (retry, até 3 novas tentativas, contadas pelo `x-death`) de erro permanente ou mensagem envenenada (direto para a DLQ, com headers `x-sentinel-*`). O painel desktop manda o que rejeita para `alertas-painel-dlq`.
- **Transactional Outbox** no Monitoramento: a leitura e a `MensagemOutbox` vão na mesma transação, e o `PublicadorOutbox` publica em background, preservando o trace original e expondo a métrica `sentinel.outbox.pendentes`. O POST passou a responder 202 e o campo `Enviado` foi removido.
- **Idempotência**: a Análise tem índice único em (IdMaquina, Horario), reaproveita a análise numa reentrega e usa no alerta o mesmo Id da análise; o painel ignora alertas repetidos.
- **Fallback** no relatório síncrono (leituras do cache local quando o Monitoramento cai, com o campo `fontes`) e **bulkhead** (`ConcurrencyLimiter` de 5 + fila de 5).
- Exige `docker compose down -v` ao atualizar (tabelas novas e `EnsureCreated`).

**Simulador implementado em 08/12/2026 (Sentinel.Simulador, Razor Pages, porta 5100):**
- Cliente externo que só usa o gateway: token de dispositivo por máquina (`sensor-maq-xx`) para `POST /api/leituras` e token de operador para as consultas.
- Painel ao vivo com polling de 2s sobre uma "foto" em memória, atualizada a cada 5s pelo `MonitorBackend`: controle de simulação (nº de máquinas, intervalo, cenário Normal/Alerta/Crítico/Aleatório por máquina), cards coloridos pela classificação do backend, contadores 202/429/401/falhas e latência, saúde dos serviços e log.
- "Rajada" para demonstrar o rate limiting, e a aba "Síncrono × Assíncrono" com as duas respostas lado a lado (tempo, fontes e avisos).
- Spans `simular leituras MAQ-xx`: o trace começa no simulador.
- Ajuste no Monitoramento: `Horario` truncado em microssegundos, para o evento e o banco terem exatamente o mesmo valor (agrupamento e idempotência da Análise).

**Monorepo em 08/12/2026:**
- Um único repositório git na raiz (branch `main`). Os repositórios de Monitoramento, Análise e Alertas foram importados por subtree merge, com o histórico preservado (19 commits). Os `.git` antigos ficaram em `_repos-antigos/`, que está ignorado.
- Solução única `Sentinel.slnx`, `Directory.Build.props` (Nullable, ImplicitUsings, LangVersion) e `Directory.Packages.props` (Central Package Management).
- Docker build com contexto na raiz e um único `.dockerignore`. Removidos as `.sln`, `.gitignore`, `.gitattributes`, `.dockerignore` e READMEs por serviço.
- Pendente: workflow de CI do monorepo em `.github/workflows/` (a pasta é protegida para escrita remota) e remoção das pastas `.github` antigas dentro de Monitoramento e Análise.

## 1. Visão geral do que existia

Domínio: monitoramento industrial de máquinas (temperatura, fluido de arrefecimento, rotação do motor) com análise e alertas.

| Serviço | Tipo | Papel | Comunicação | Dados (original) |
|---|---|---|---|---|
| Sentinel.Monitoramento.Sensores | ASP.NET Core Minimal API | Recebe leituras via `POST /registrar-dadosSensor` | Publica em `dados-sensor-exchange` | Elasticsearch próprio |
| Sentinel.Analise.Preditiva | ASP.NET Core + BackgroundService | Agrupa 3 leituras por máquina, classifica Normal/Alerta/Crítico | Consome `dados-sensor-queue`, publica em `alerta-exchange` / `critico-exchange` | Elasticsearch próprio |
| Sentinel.Alertas.Acoes | WinForms | Painel do operador: recebe alertas, toca som, registra laudo | Consome `alerta-queue` e `critico-queue` | Elasticsearch próprio |
| Sentinel.Relatorios | — | **Só existe o .sln vazio** | — | — |

**Pontos fortes para a aula:** domínio fácil de entender, database per service, comunicação assíncrona por eventos, um "consumidor humano" (desktop) que mostra que nem todo consumidor é uma API.

## 2. Problemas encontrados (todos tratados na etapa 1, exceto o 17)

1. Script do RabbitMQ em `/docker-entrypoint-initdb.d` nunca executava.
2. Typo no binding (`sensor-dados-queue`).
3. Init do Elasticsearch em loop infinito (`localhost` dentro do container de curl; shebang bash em imagem só com sh).
4. Elasticsearch 8 com segurança ligada; 3 instâncias pesadas.
5. Sem healthchecks nem retry de conexão.
6. Hosts `localhost` dentro do compose.
7. Porta do Kestrel diferente do mapeamento; `UseHttpsRedirection` sem certificado.
8. Contrato quebrado: `Horario` × `DataHora`.
9. Mensagens não persistentes e sem publisher confirms.
10. Ack antes de processar.
11. `async void` derrubando o processo.
12. Buffer frágil com vazamento.
13. Canal do RabbitMQ compartilhado sem sincronização.
14. Alertas.Acoes não compilava (`Form1`, handler `async Task`).
15. Alertas.Acoes em runtime: grids sem colunas, lógica invertida, configuração ignorada, recursos não copiados.
16. Gerador de ID por processo (colisão ao escalar).
17. **CI quebrado** (contexto do docker build, `dotnet test` sem testes): pendente de edição manual.
18. .NET 8 fora de suporte desde 10/11/2026.
19. *(achado durante a correção)* O consumidor da Análise era registrado com `AddSingleton` em vez de `AddHostedService`, então nunca começava a consumir.

## 3. O que falta para ilustrar o deck (lacunas arquiteturais)

| Slide do deck | Situação no Sentinel | Proposta |
|---|---|---|
| Comunicação síncrona vs assíncrona | ✅ Sentinel.Relatorios com as duas abordagens lado a lado | — |
| API Gateway | ✅ Sentinel.Gateway (YARP) com roteamento, JWT, perfis, rate limiting e Correlation-Id | Próximo passo opcional: isolar a rede para que só o gateway fique exposto |
| Resiliência obrigatória | ✅ Retry HTTP e de mensagens, DLQ, timeout, circuit breaker, fallback, bulkhead, outbox e idempotência | — |
| Observabilidade | ✅ OpenTelemetry + Aspire Dashboard, trace de ponta a ponta passando pelo RabbitMQ | — |
| Governança de contratos | DTOs duplicados (agora alinhados) | Envelope de evento (`EventId`, `Tipo`, `Versao`, `OcorridoEm`, `CorrelationId`); discutir compartilhar vs duplicar |
| Database per service | ✅ Um Postgres por serviço, em containers separados | Mostrar no DBeaver/pgAdmin a duplicação controlada de dados |
| Consistência eventual / idempotência | ✅ Outbox no Monitoramento; consumidores idempotentes | — |
| Escalabilidade seletiva | `--scale` quebra o agrupamento (estado em memória) | Discussão: serviço stateful vs competing consumers; soluções possíveis |
| Health checks | ✅ live/ready em todos os serviços, Degraded × Unhealthy, health ativo no gateway | — |
| .NET Aspire / Dapr | Citados no deck, ausentes no código | Aspire AppHost como "modo dev" opcional |
| Monolith First / Modular | Não há contraponto | (Opcional) o mesmo fluxo como monolito modular |

## 4. O que falta para a **demonstração real**

- ~~Simulador de sensores~~ ✅ (Sentinel.Simulador, Razor Pages)
- **Roteiro de demo com falhas controladas**: já coberto no README (outbox, retry/DLQ, mensagem envenenada, fallback, bulkhead, health checks, trace). Falta só a escala ×3.
- **Diagrama C4** (contexto + containers) para os slides.
- **Testes**: unidade do `ClassificadorRisco` e teste de contrato produtor/consumidor.

## 5. Plano (por prioridade)

1. ~~Fazer rodar + trocar Elasticsearch por Postgres + .NET 10~~ ✅
2. ~~Simulador + roteiro da aula~~ ✅
3. ~~Observabilidade (OpenTelemetry + Aspire Dashboard)~~ ✅
4. ~~Resiliência (DLQ, idempotência, outbox, fallback, bulkhead)~~ ✅
5. ~~Relatórios (síncrono × assíncrono)~~ ✅ · ~~API Gateway (YARP)~~ ✅
6. Extras: escala horizontal com estado, Aspire AppHost, comparação com monolito modular, RabbitMQ.Client 7.
