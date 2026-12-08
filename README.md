# Sentinel - Demo de Arquitetura de Microserviços

Sistema de monitoramento industrial usado como base das aulas de microserviços.
Sensores de máquinas enviam leituras, uma análise preditiva classifica o risco e um painel desktop avisa o operador.

## Arquitetura

```
                 HTTP POST                       dados-sensor-exchange                    alerta-exchange / critico-exchange
 [Sensores] ─────────────────► Monitoramento.Sensores ─────────────────────► Analise.Preditiva ───────────────────────────────► Alertas.Acoes (WinForms)
                                      │                     RabbitMQ                │                    RabbitMQ                         │
                                      ▼                                             ▼                                                  ▼
                               postgres-sensores                             postgres-analise                                   postgres-alertas
                                (sensores_db)                                  (analise_db)                                       (alertas_db)
```

| Serviço | Responsabilidade | Banco (container próprio) |
|---|---|---|
| **Sentinel.Monitoramento.Sensores** | Recebe leituras via API e publica o evento `DadosSensorRegistrado` | `postgres-sensores` → `sensores_db` |
| **Sentinel.Analise.Preditiva** | Agrupa as 3 leituras de uma máquina, classifica (Normal / Alerta / Crítico) e publica alertas | `postgres-analise` → `analise_db` |
| **Sentinel.Alertas.Acoes** | Painel do operador: recebe alertas, toca som e registra o laudo técnico | `postgres-alertas` → `alertas_db` |
| **Sentinel.Relatorios** | Relatório por máquina, de duas formas: **síncrona** (HTTP) e **assíncrona** (eventos) | `postgres-relatorios` → `relatorios_db` |
| **Sentinel.Gateway** | Porta de entrada única (YARP): roteamento, JWT, perfis, rate limiting, Correlation-Id | Sem banco (não tem regra de negócio) |
| **Sentinel.Simulador** | Razor Pages: simula as máquinas e dá uma visualização ao vivo do sistema. É um cliente externo, que só usa o gateway | Sem banco (estado em memória) |

Princípios que a demo mostra:
- **Database per service**: cada serviço tem o seu banco, em um container separado, e nenhum serviço lê o banco do outro.
- **Comunicação assíncrona**: os serviços só conversam por eventos no RabbitMQ (desacoplamento temporal).
- **Topologia versionada**: exchanges, filas e bindings estão em `infra/rabbitmq/definitions.json`.

## Estrutura do monorepo

Todos os serviços vivem num único repositório, com **uma solução**, configuração de build compartilhada e versões de pacote centralizadas:

```
Sentinel/
├── Sentinel.slnx                       solução única (clientes, serviços e arquivos da solução)
├── Directory.Build.props               Nullable, ImplicitUsings e LangVersion para todos os projetos
├── Directory.Packages.props            versões de TODOS os pacotes NuGet num lugar só (Central Package Management)
├── docker-compose.yml                  sobe o ambiente inteiro
├── .dockerignore                       vale para todos os builds (o contexto do Docker é a raiz)
├── infra/rabbitmq/                     topologia do RabbitMQ (exchanges, filas, policies)
├── Sentinel.Gateway/                   API Gateway (YARP)
├── Sentinel.Monitoramento.Sensores/    ingestão de leituras + outbox
├── Sentinel.Analise.Preditiva/         classificação de risco
├── Sentinel.Relatorios/                relatórios síncrono e assíncrono
├── Sentinel.Simulador/                 Razor Pages: máquinas simuladas + painel
├── Sentinel.Alertas.Acoes/             WinForms: painel do operador (roda fora do Docker)
└── anexos/                             apresentação e análise do projeto
```

- **Abrir no Visual Studio:** basta abrir o `Sentinel.slnx`.
- **Pela linha de comando:** use `dotnet build Sentinel.slnx`. Em Linux ou macOS, acrescente `-p:EnableWindowsTargeting=true` por causa do projeto WinForms.
- **Atualizar um pacote:** a versão muda só no `Directory.Packages.props`, e os `.csproj` referenciam o pacote sem versão.
- **Docker:** o contexto de build de todas as imagens é a raiz (`context: .` no compose). Por isso cada Dockerfile consegue copiar os `Directory.*.props`.
- **Histórico:** Monitoramento, Análise e Alertas vieram de repositórios separados, e os commits originais foram preservados no monorepo. Use `git log --oneline --graph` para ver.

Pontos para discutir em aula:
- **Monorepo não é monólito.** Os serviços continuam com deploy, banco e imagem independentes. O que muda é só onde o código mora.
- **Trade-off.** Ganha-se em refatorações atômicas entre serviços, uma única fonte de versões e menos repositórios para manter. Em troca, o CI precisa ser seletivo e construir só o que mudou, e a governança fica num lugar só.

## Como rodar

Pré-requisitos: Docker Desktop e .NET 10 SDK (para o painel desktop).

```bash
docker compose up -d --build
```

> **Atualizando de uma versão anterior?** Esta versão muda tabelas (outbox, índice único) e a topologia do RabbitMQ (filas de retry e DLQ). Como o banco é criado com `EnsureCreated`, recrie os volumes uma vez: `docker compose down -v` e depois `docker compose up -d --build`.

Depois, abra o painel `Sentinel.Alertas.Acoes` pelo Visual Studio (ou `dotnet run` na pasta do projeto).

| O quê | Onde |
|---|---|
| **Simulador** (painel da demo) | http://localhost:5100 |
| **API Gateway** (entrada única) | http://localhost:8000 |
| **Aspire Dashboard** (observabilidade) | http://localhost:18888 |
| Swagger do Monitoramento | http://localhost:5000/swagger |
| Swagger da Análise | http://localhost:5002/swagger |
| Swagger do Relatórios | http://localhost:5004/swagger |
| RabbitMQ Management | http://localhost:15672 (admin / admin) |
| postgres-sensores | localhost:5433 (sensores / sensores) |
| postgres-analise | localhost:5434 (analise / analise) |
| postgres-alertas | localhost:5435 (alertas / alertas) |
| postgres-relatorios | localhost:5436 (relatorios / relatorios) |

## Simulador (Sentinel.Simulador)

Abra **http://localhost:5100**. É a forma mais visual de conduzir a aula.

O simulador é um **cliente externo**: fala só com o gateway, como faria um app de verdade.
- Cada máquina simulada obtém o **próprio token de dispositivo** (`sensor-maq-01`, `sensor-maq-02`...) e envia as 3 leituras (temperatura, fluido e rotação) com o mesmo horário em `POST /api/leituras`.
- O painel consulta análises, relatório e saúde com um token de **operador**, a cada 5s. O navegador lê uma "foto" em memória, então abrir várias abas não multiplica as chamadas nem estoura o rate limit de consultas.
- Cada grupo de leituras abre um span `simular leituras MAQ-xx`. No Aspire Dashboard, o trace começa no simulador e vai até o painel desktop.

| Na tela | O que mostra |
|---|---|
| **Iniciar / Parar, nº de máquinas, intervalo** | Tráfego contínuo para os gráficos e traces |
| **Cenário por máquina** (Normal, Alerta, Crítico, Aleatório) | Os valores respeitam os limiares do `ClassificadorRisco`. A **cor do card vem da classificação feita pelo backend**: se o cenário mudou e a cor demora alguns segundos, é a consistência eventual em ação |
| **Enviar** (no card) | Um grupo de leituras na hora |
| **Disparar rajada** | Muitas leituras de um só dispositivo. O contador **429** sobe, mostrando o rate limit do gateway (60 req / 10s por dispositivo) |
| **Contadores** (202, 429, 401/403, falhas, latência) | O efeito de cada falha provocada nos outros roteiros, em tempo real |
| **Saúde dos serviços** | `/health/destinos` do gateway: o health check ativo do YARP |
| **Síncrono × Assíncrono** (aba) | As duas formas do relatório lado a lado, com tempo, `fontes` e avisos. Ideal para mostrar fallback, timeout, circuit breaker e consistência eventual |

Sugestão de aula: deixe 3 a 5 máquinas simulando, com uma em "Aleatório", e execute os roteiros das seções seguintes (`docker stop` / `docker pause`) olhando o simulador, o Aspire Dashboard e o painel do RabbitMQ ao mesmo tempo.

## Teste rápido

Envie as 3 leituras de uma máquina com o **mesmo `horario`** (arquivo pronto em
`Sentinel.Monitoramento.Sensores/Sentinel.Monitoramento.Sensores/Sentinel.Monitoramento.Sensores.http`):

```bash
curl -X POST http://localhost:5000/registrar-dadosSensor -H "Content-Type: application/json" \
  -d '{"idMaquina":"MAQ-01","idSensor":"TEMP-01","tipoSensor":"Temperatura","valor":85.5,"horario":"2026-12-08T20:00:00Z"}'
curl -X POST http://localhost:5000/registrar-dadosSensor -H "Content-Type: application/json" \
  -d '{"idMaquina":"MAQ-01","idSensor":"FLUI-01","tipoSensor":"FluidoArrefecimento","valor":45,"horario":"2026-12-08T20:00:00Z"}'
curl -X POST http://localhost:5000/registrar-dadosSensor -H "Content-Type: application/json" \
  -d '{"idMaquina":"MAQ-01","idSensor":"ROT-01","tipoSensor":"RotacaoMotor","valor":2200,"horario":"2026-12-08T20:00:00Z"}'
```

Temperatura acima de 80 °C gera um alerta **crítico** no painel. Regras completas em
`Sentinel.Analise.Preditiva/.../Dominio/ClassificadorRisco.cs`.

## Comunicação síncrona × assíncrona (Sentinel.Relatorios)

O Relatórios responde a mesma pergunta, "como está a máquina X?", de duas formas:

```
                       ┌──── HTTP GET /leituras ────► Monitoramento.Sensores
 /relatorios/sincrono ─┤                                                         (no momento da consulta)
                       └──── HTTP GET /analises ────► Analise.Preditiva

                                   dados-sensor-exchange ─► relatorios-leituras-queue ─┐
 /relatorios/assincrono ◄── postgres-relatorios ◄──                                    ├── ConsumidorEventos
                                   alerta/critico-exchange ► relatorios-alertas-queue ─┘   (o tempo todo, em segundo plano)
```

| | Síncrono (`/relatorios/sincrono/maquinas/{id}`) | Assíncrono (`/relatorios/assincrono/maquinas/{id}`) |
|---|---|---|
| Padrão | API Composition | Modelo de leitura alimentado por eventos (pub/sub) |
| Frescor do dado | Sempre atual | Consistência eventual (campo `ultimoEventoRecebidoEm`) |
| Se o Monitoramento cair | Resposta parcial com aviso → circuit breaker abre | Continua respondendo normalmente |
| Latência | Soma de rede + o serviço mais lento | Só o banco local |
| Acoplamento | Temporal: os outros precisam estar no ar | Só com o contrato do evento |
| Custo | Simples, sem dado duplicado | Dado duplicado, mais uma fila e mais um banco |

O que vale destacar na aula:
- **Nenhum produtor foi alterado** para o Relatórios receber os eventos. Bastou ligar novas filas às exchanges que já existiam, em `definitions.json`. Isso é publish/subscribe.
- **O modelo assíncrono só conhece o que é publicado.** Análises "Normal" não aparecem nele, porque a Análise só publica eventos de alerta.
- **O consumidor é idempotente.** O Id do evento é a chave primária, então reentregas não duplicam o relatório.
- **A resiliência está no HttpClient** (`AddStandardResilienceHandler` em `Program.cs`): timeout de 2s por tentativa, 2 retries e um circuit breaker que abre por 15s.

### Roteiro da demo

1. Envie as 3 leituras da MAQ-01 (veja o teste rápido acima).
2. Chame os dois endpoints. Os dados batem, e o síncrono demora mais.
3. Rode `docker stop sentinel-monitoramento-sensores`.
   - **Síncrono:** responde parcialmente, com um aviso. Chamando várias vezes, o circuit breaker abre e a falha fica imediata; acompanhe com `docker logs -f sentinel-relatorios`.
   - **Assíncrono:** responde normalmente.
4. Rode `docker start sentinel-monitoramento-sensores`. Depois de cerca de 15s, o circuito fecha de novo.
5. **Lentidão em vez de queda:** rode `docker pause sentinel-analise-preditiva`. O síncrono passa a esperar o timeout; para voltar, rode `docker unpause sentinel-analise-preditiva`.
6. **Consistência eventual:** rode `docker stop sentinel-relatorios`, envie novas leituras e veja `relatorios-leituras-queue` crescer no painel do RabbitMQ. Ao rodar `docker start sentinel-relatorios`, o relatório se atualiza sozinho.

## API Gateway (Sentinel.Gateway)

```
                          ┌──────────────── Sentinel.Gateway :8000 ─────────────────┐
  Sensores (dispositivo) ─┤ JWT ─► perfil ─► rate limit ─► Correlation-Id ─► rota   ├─► POST /registrar-dadosSensor  (Monitoramento)
  Operadores ─────────────┤                                                         ├─► GET  /leituras               (Monitoramento)
                          │          sem regra de negócio, sem banco                ├─► GET  /analises               (Análise)
                          └─────────────────────────────────────────────────────────┘─► GET  /relatorios/...         (Relatórios)
```

| API pública (gateway) | Destino interno | Perfil exigido | Rate limit |
|---|---|---|---|
| `POST /api/leituras` | Monitoramento `POST /registrar-dadosSensor` | `dispositivo` | 60 req / 10s |
| `GET /api/leituras` | Monitoramento `GET /leituras` | `operador` | 10 req / 10s |
| `GET /api/analises` | Análise `GET /analises` | `operador` | 10 req / 10s |
| `GET /api/relatorios/**` | Relatórios `GET /relatorios/**` | `operador` | 10 req / 10s |

O papel do gateway, conforme o slide da apresentação:
- **Roteamento e contrato público.** O cliente vê `/api/leituras`, e a rota interna `/registrar-dadosSensor` pode mudar sem afetar ninguém. As rotas ficam declaradas no `appsettings.json`, na seção `ReverseProxy`.
- **Autenticação centralizada.** O gateway valida o JWT e repassa `X-Usuario` e `X-Perfil` aos serviços, que não precisam conhecer tokens.
- **Rate limiting por cliente.** Quem passa do limite recebe `429` com `Retry-After`, e o serviço de trás nem chega a ser chamado.
- **Políticas de entrada.** Todo request ganha um `X-Correlation-Id`, devolvido na resposta e registrado nos logs.
- **O que ele não faz:** regra de negócio. O gateway não tem banco nem `if` de domínio.

Pontos para discussão:
- **Tráfego norte-sul × leste-oeste.** Clientes passam pelo gateway, mas o Relatórios chama o Monitoramento direto pela rede interna.
- **Confiança no gateway.** Os serviços aceitam `X-Usuario` sem validar. Isso só é seguro porque, em produção, eles não ficam expostos para fora; aqui as portas 5000/5002/5004 continuam abertas só para a aula. Vale mostrar que chamar `:5000` direto "fura" a autenticação.
- **Ponto único de falha.** Com o gateway fora (`docker stop sentinel-gateway`), nenhum cliente entra. Em produção ele roda com várias instâncias atrás de um load balancer.
- **Emissão de token.** O endpoint `/auth/token` existe só para a demo. Em produção, quem emite o token é um Identity Provider (Keycloak, Entra ID), e o gateway apenas valida.

### Roteiro da demo

Use o arquivo `Sentinel.Gateway/Sentinel.Gateway/Sentinel.Gateway.http`:

1. Chame `GET /api/analises` sem token: o gateway responde **401**.
2. Gere um token de **dispositivo** e envie uma leitura com `POST /api/leituras`: **202 Accepted**. A leitura foi aceita, e o evento sai pelo outbox.
3. Com esse mesmo token, consulte `GET /api/leituras`: **403**, porque o usuário está autenticado mas não tem o perfil necessário.
4. Gere um token de **operador** e faça as consultas: **200**, com o header `X-Correlation-Id` na resposta.
5. Repita uma consulta mais de 10 vezes em 10 segundos: **429**, com `Retry-After`.
6. Mostre que `http://localhost:5000/leituras` responde sem token. É o "furo" que justifica isolar a rede.

## Health checks

Os health checks funcionam em três camadas:

```
 Docker ──── curl /health/ready a cada 10s ───► cada serviço ──► "docker ps" mostra (healthy)/(unhealthy)
 Gateway ─── GET  /health/ready a cada 5s ────► cada serviço ──► destino Unhealthy sai do roteamento (503 imediato)
 Pessoa ──── GET  /health/destinos ───────────► gateway ───────► visão consolidada
```

**Liveness × Readiness**

| | `/health/live` | `/health/ready` |
|---|---|---|
| Pergunta | O processo está vivo? | Consigo atender agora? |
| Verifica | Nada além de responder | Dependências **próprias** (banco e RabbitMQ) |
| Se falhar, a plataforma... | **reinicia** o container | **tira do balanceamento**, sem reiniciar |
| Kubernetes / Azure Container Apps | `livenessProbe` | `readinessProbe` |

**O impacto de cada dependência muda por serviço** (`Unhealthy` responde 503; `Degraded` responde 200, mas atende com limitações):

| Serviço | Banco próprio fora | RabbitMQ fora |
|---|---|---|
| Monitoramento | Unhealthy | **Degraded**: continua aceitando leituras; os eventos esperam no outbox |
| Análise | Unhealthy | **Unhealthy**: consumir a fila é a razão de existir do serviço |
| Relatórios | Unhealthy | **Degraded**: as consultas funcionam, só param de chegar eventos novos |
| Gateway | (não tem) | (não usa) |

**Por que o banco não entra no liveness:** se o Postgres cair, reiniciar o serviço não resolve nada e ainda gera um loop de restarts.

**Por que o Relatórios não inclui Monitoramento e Análise no seu `/health/ready`:** se incluísse, a queda de um serviço derrubaria os outros "por tabela". Seria falha em cascata causada pelo próprio health check. A saúde dos outros serviços aparece só em `/health/dependencias`, que é informativo.

### Roteiro da demo

1. Rode `docker ps`. Todos os serviços aparecem como `(healthy)`.
2. Abra `http://localhost:5000/health/ready` e veja o status de cada verificação, com o tempo de cada uma.
3. Abra `http://localhost:8000/health/destinos`, que mostra a visão do gateway: tudo `Healthy`.
4. **Derrube o banco do Monitoramento** com `docker stop sentinel-postgres-sensores`.
   - `:5000/health/live` continua 200, porque o processo está vivo e não deve ser reiniciado.
   - `:5000/health/ready` passa a responder 503.
   - Em cerca de 10s, `/health/destinos` mostra `monitoramento: Unhealthy`, e `GET /api/leituras` pelo gateway passa a responder 503 na hora.
   - Depois de cerca de 30s, `docker ps` mostra `sentinel-monitoramento-sensores (unhealthy)`.
5. Rode `docker start sentinel-postgres-sensores`. Tudo volta sozinho, sem reiniciar nenhum serviço.
6. **Derrube o broker** com `docker stop sentinel-rabbitmq` e compare os três `/health/ready`:
   - Monitoramento e Relatórios ficam **Degraded**.
   - Análise fica **Unhealthy**.
7. Abra `http://localhost:5004/health/dependencias` com o Monitoramento parado. A dependência aparece como fora, mas o `/health/ready` do Relatórios continua 200.

## Observabilidade (OpenTelemetry + Aspire Dashboard)

Todos os serviços, inclusive o painel desktop, enviam **traces, métricas e logs** via OTLP para o Aspire Dashboard, que fica em http://localhost:18888.

**Um trace de ponta a ponta atravessa HTTP e mensageria:**

```
POST /api/leituras (gateway)
 └─ POST /registrar-dadosSensor (monitoramento)
     ├─ INSERT dados_sensores (npgsql)
     └─ dados-sensor-exchange publish ──(traceparent no header da mensagem)──┐
                                                                            ▼
        dados-sensor-queue process (analise)  ◄── links para os traces das outras 2 leituras
         ├─ INSERT analises_preditivas (npgsql)
         └─ critico-exchange publish ──(traceparent)──┬──► critico-queue process (alertas-acoes, desktop)
                                                      └──► relatorios-alertas-queue process (relatorios)
                                                            └─ INSERT alertas_recebidos (npgsql)
```

| Sinal | O que entra | Onde ver no dashboard |
|---|---|---|
| **Traces** | ASP.NET Core, HttpClient (YARP e Relatórios), Npgsql, spans próprios de mensageria | *Traces*: abra um trace do `POST /api/leituras` |
| **Métricas** | Requisições HTTP, runtime (GC, threads), Npgsql e métricas de negócio: `sentinel.leituras.registradas`, `sentinel.analises.realizadas` (por classificação), `sentinel.analises.tempo_agrupamento` | *Metrics* |
| **Logs** | Os `ILogger` de sempre, já com TraceId e SpanId | *Structured logs*: clique num log para ir ao trace |

Pontos para a aula:
- **Propagação de contexto.** No HTTP, o header `traceparent` (padrão W3C) é enviado e lido automaticamente. No RabbitMQ.Client 6.x não há isso, então `Observabilidade/PropagacaoMensageria.cs` grava e lê o `traceparent` nos headers da mensagem, à mão. É o que as bibliotecas de instrumentação fazem por baixo dos panos.
- **Fan-in com links.** A Análise junta 3 leituras que vieram de 3 requisições, ou seja, 3 traces. O processamento continua o trace da última leitura e aponta para os outros dois com *span links*.
- **Correlation-Id × TraceId.** O `X-Correlation-Id` do gateway vira o atributo `sentinel.correlation_id` nos spans, e dá para buscar por ele. O que realmente liga os serviços entre si é o `traceparent`.
- **Health checks ficam fora dos traces.** Docker e gateway chamam `/health` a cada poucos segundos e poluiriam o dashboard, por isso esses endpoints são filtrados.
- **Código repetido nos serviços.** `Telemetria.cs` se repete em cada serviço. Numa empresa, isso vira um pacote interno, que é o papel do *ServiceDefaults* do .NET Aspire.

### Roteiro da demo

1. Abra http://localhost:18888. A aba *Resources* fica vazia no modo standalone; o conteúdo está em *Traces*, *Metrics* e *Structured logs*.
2. Envie as 3 leituras de uma máquina **pelo gateway**, com temperatura acima de 80, usando o `Sentinel.Gateway.http`.
3. Em *Traces*, abra o trace de um `POST /api/leituras` e siga o caminho: gateway → Monitoramento → INSERT → publish → Análise → publish → Relatórios e painel desktop.
4. No span `dados-sensor-queue process`, mostre os **links** para os traces das outras duas leituras.
5. **Achar a causa de uma falha:** rode `docker stop sentinel-postgres-analise` e envie leituras. O span de processamento aparece em vermelho, com a exceção e o log de erro no mesmo trace. Depois, rode `docker start sentinel-postgres-analise`.
6. **Ver o custo do síncrono:** com `docker pause sentinel-analise-preditiva`, chame `/api/relatorios/sincrono/...`. O trace mostra as tentativas de retry e os timeouts de 2s.
7. Em *Metrics*, veja `sentinel.analises.realizadas` separado por `classificacao`.

## Resiliência

Sistemas distribuídos falham, e a pergunta não é "se", mas "quando". O mapa abaixo liga cada mecanismo do slide ao lugar onde ele aparece no código:

| Mecanismo | Onde está | O que acontece |
|---|---|---|
| **Retry com critério** (HTTP) | Relatórios → `AddStandardResilienceHandler` | 2 novas tentativas com backoff exponencial e jitter, só para erros transitórios (5xx, 408, 429, timeout) |
| **Retry com atraso** (mensagens) | Análise e Relatórios → `Reprocessamento.cs` + policies no `definitions.json` | A mensagem que falha espera 5s numa `*-retry-queue` (TTL) e volta sozinha. São 3 novas tentativas, sem loop quente |
| **Dead Letter Queue** | filas `*-dlq` | Tentativas esgotadas ou **mensagem envenenada** (JSON inválido) vão para a DLQ, com o motivo nos headers `x-sentinel-*`. Uma mensagem ruim não trava as outras |
| **Timeout** | Relatórios (2s por tentativa, 6s no total); publisher confirms (5s) | Ninguém espera para sempre |
| **Circuit breaker** | Relatórios → HttpClient | Com 50% de falha em 10s, para de chamar por 15s e falha na hora |
| **Fallback** | Relatórios síncrono | Com o Monitoramento fora, as leituras vêm do cache local (modelo assíncrono), com aviso e campo `fontes` |
| **Bulkhead** (isolamento) | Relatórios síncrono → `ConcurrencyLimiter` | No máximo 5 relatórios síncronos simultâneos (+5 na fila). Uma dependência lenta não derruba o serviço inteiro |
| **Transactional Outbox** | Monitoramento → `MensagemOutbox` + `PublicadorOutbox` | A leitura e o evento são gravados na mesma transação. Com o RabbitMQ fora, a API segue aceitando, e os eventos saem quando ele voltar |
| **Idempotência** | Análise (índice único máquina+horário, alerta com o mesmo Id da análise), Relatórios (Id do evento como PK), painel (ignora Id repetido) | Entrega "pelo menos uma vez" não gera duplicidade |
| **Health checks** | Todos os serviços e o gateway | Veja a seção Health checks |

**Retry e DLQ no RabbitMQ (sem plugin):**

```
  dados-sensor-queue ──falhou (reject)──► sentinel.reprocessamento ──► dados-sensor-retry-queue (espera 5s, TTL)
          ▲                                                                       │
          └─────────────────────────── volta sozinha ◄────────────────────────────┘
          │
          └── 4ª falha, ou erro permanente ──► dados-sensor-dlq  (headers: x-sentinel-erro, x-sentinel-tentativas...)
```

Toda a configuração fica nas **policies** do `definitions.json`, e nada disso está no código das filas. A contagem de tentativas vem do header `x-death`, que o próprio RabbitMQ mantém.

### Roteiro da demo

Para esta parte, deixe abertos o painel do RabbitMQ (http://localhost:15672, aba *Queues*) e o Aspire Dashboard.

1. **Outbox: o broker cai e nada se perde.**
   - Rode `docker stop sentinel-rabbitmq`.
   - Envie leituras pelo gateway. As respostas continuam **202**.
   - No dashboard, a métrica `sentinel.outbox.pendentes` sobe, e o `/health/ready` do Monitoramento fica **Degraded**.
   - Rode `docker start sentinel-rabbitmq`. Em segundos, o outbox esvazia, os alertas chegam ao painel e o trace mostra quanto tempo cada evento esperou (atributo `sentinel.outbox.espera_ms`).
2. **Retry com atraso e DLQ.**
   - Rode `docker stop sentinel-postgres-analise` e envie as 3 leituras de uma máquina.
   - Na aba *Queues*, as mensagens passam pela `dados-sensor-retry-queue` e voltam a cada 5s.
   - Depois da 4ª falha, elas caem na `dados-sensor-dlq`. Abra a DLQ, use *Get messages* e mostre os headers `x-sentinel-erro` e `x-sentinel-tentativas`.
   - Rode `docker start sentinel-postgres-analise`.
   - Faça o mesmo de novo, mas suba o banco **antes** da 4ª tentativa: a análise acontece sem perda nenhuma.
3. **Mensagem envenenada.** No painel do RabbitMQ, abra a exchange `dados-sensor-exchange` e publique, com routing key `dados-sensor-key`, o payload `isto não é json`. Ela vai **direto** para a `dados-sensor-dlq` e para a `relatorios-leituras-dlq`, sem retry, porque tentar de novo não adianta. As demais mensagens seguem normalmente.
4. **Fallback.**
   - Rode `docker stop sentinel-monitoramento-sensores` e chame `/api/relatorios/sincrono/maquinas/MAQ-01`.
   - As leituras continuam aparecendo, com `fontes.leituras = "cache local do Relatórios (fallback)"` e um aviso de que podem estar desatualizadas.
5. **Bulkhead.**
   - Rode `docker pause sentinel-analise-preditiva`. Agora cada relatório síncrono demora cerca de 6s.
   - Dispare 15 chamadas simultâneas ao relatório síncrono (direto na porta 5004 ou com um token de operador): 10 são atendidas (5 rodando e 5 na fila) e as demais recebem **503 imediato**.
   - Enquanto isso, `/relatorios/assincrono/...` responde normalmente.
   - Para voltar, rode `docker unpause sentinel-analise-preditiva`.
6. **Idempotência.** Pergunte à turma o que acontece se a Análise cair depois de gravar e antes do ack. A resposta está no código: o índice único (máquina + horário) e o alerta com o mesmo Id da análise.

## Pontos para discutir em aula (já visíveis no código)

- **Dual write** (resolvido com o Outbox): mostre o `git diff` do `Program.cs` do Monitoramento. Antes, ele publicava no RabbitMQ e gravava no banco separadamente; agora, as duas coisas vão na mesma transação.
- **Estado em memória** na Análise: rodar `docker compose up -d --scale sentinel-analise-preditiva=2` quebra o agrupamento. Antes, remova o `container_name` e a porta fixa desse serviço no compose.
- **Contrato duplicado**: `DadosSensor` existe no produtor e no consumidor. Antes, um `Horario` × `DataHora` quebrava o fluxo sem erro nenhum.
- **Desacoplamento temporal**: rode `docker stop sentinel-analise-preditiva`, envie leituras, veja a fila crescer no RabbitMQ e depois rode `docker start` para ver o backlog ser processado.

## Limpar tudo

```bash
docker compose down -v
```
