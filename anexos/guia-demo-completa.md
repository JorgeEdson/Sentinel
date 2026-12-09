# Sentinel · Guia da demo COMPLETA (≈ 80 a 90 minutos)

Roteiro com todos os conceitos de arquitetura que o Sentinel demonstra, na ordem do deck *"Microserviços na prática: arquitetura, trade-offs e decisões reais"*. Cada parte funciona sozinha: dá para pular partes ou dividir em duas aulas. Para a versão curta, veja `guia-demo-basica.md`.

Cada passo segue o mesmo formato: **Ideia** (o conceito), **Faça** (as ações), **Mostre** (o que apontar na tela) e **Pergunte** (para provocar a turma).

| Parte | Tema | Slides do deck | Tempo |
|---|---|---|---|
| 0 | Preparação | — | antes da aula |
| 1 | Arquitetura, donos de dados e monorepo | O que são microserviços · Database per service · DDD/corte certo | 10 min |
| 2 | Comunicação assíncrona e consistência eventual | Comunicação síncrona × assíncrona · O preço da distribuição | 12 min |
| 3 | API Gateway | API Gateway: quando usar e quando exagerar | 10 min |
| 4 | Síncrono × assíncrono lado a lado | Comunicação síncrona × assíncrona · Trade-offs | 8 min |
| 5 | Resiliência | Resiliência é obrigatória, não opcional | 20 min |
| 6 | Health checks | Resiliência · Kubernetes é obrigatório? | 8 min |
| 7 | Observabilidade | Observabilidade deixou de ser diferencial | 10 min |
| 8 | Limites e custos (discussão) | O custo invisível · Monolith First · Escalar sistema × escalar organização | 8 min |

---

## Parte 0 · Preparação (antes da aula)

1. Na raiz (`C:\projetos\Sentinel`):
   ```bash
   docker compose down -v
   docker compose up -d --build
   ```
2. Espere até todos os serviços aparecerem como `healthy` em `docker ps`.
3. Abra o **painel desktop** (`Sentinel.Alertas.Acoes`) pelo Visual Studio, abrindo o `Sentinel.slnx`.
4. Abas no navegador:

   | Aba | Endereço |
   |---|---|
   | Simulador | http://localhost:5100 |
   | RabbitMQ (admin / admin) | http://localhost:15672 |
   | Aspire Dashboard | http://localhost:18888 |
   | Gateway | http://localhost:8000 |

5. No Visual Studio (ou VS Code), deixe aberto o `Sentinel.Gateway/Sentinel.Gateway/Sentinel.Gateway.http`.
6. Opcional: abra o DBeaver ou o pgAdmin conectado a `localhost:5433` (sensores / sensores) e a `localhost:5436` (relatorios / relatorios).
7. No simulador, configure **4 máquinas** com intervalo de **3s**. Ainda não inicie.

**Para usar em toda a aula:**

| Container | Papel |
|---|---|
| `sentinel-gateway` | Porta de entrada (YARP) |
| `sentinel-monitoramento-sensores` | Recebe leituras e mantém o outbox |
| `sentinel-analise-preditiva` | Classifica o risco |
| `sentinel-relatorios` | Relatório síncrono e assíncrono |
| `sentinel-simulador` | Máquinas virtuais e painel |
| `sentinel-rabbitmq` | Broker de mensagens |
| `sentinel-postgres-sensores`, `-analise`, `-alertas`, `-relatorios` | Um banco por serviço |
| `sentinel-aspire-dashboard` | Telemetria |

Regras de classificação (`ClassificadorRisco`):
- **Crítico:** temperatura > 80, fluido < 20 ou rotação < 1000.
- **Alerta:** temperatura > 70, fluido < 30 ou rotação < 1500.

---

## Parte 1 · Arquitetura, donos de dados e monorepo (10 min)

### 1.1 O desenho

**Ideia:** serviços pequenos, autônomos e orientados a uma capacidade de negócio.

**Faça:** abra o diagrama no topo do `README.md`.

**Mostre:** cada serviço tem **uma** responsabilidade:

| Serviço | Responsabilidade |
|---|---|
| Monitoramento | Recebe leituras |
| Análise | Classifica o risco |
| Alertas | Atende o operador |
| Relatórios | Consulta |

O gateway é a porta de entrada e o simulador faz o papel dos clientes externos.

**Pergunte:** "Esse corte foi feito por tabela de banco ou por capacidade de negócio?" (Ligue com o slide *DDD como apoio para o corte certo*.)

### 1.2 Database per service

**Faça:** rode `docker ps --format "table {{.Names}}\t{{.Status}}"`.

**Mostre:** os **4 PostgreSQL**, cada um num container próprio. Se o DBeaver estiver aberto, mostre:
- a tabela `dados_sensores` em `sensores_db`;
- a tabela `leituras_recebidas` em `relatorios_db`.

São **os mesmos dados**, em bancos diferentes.

**Pergunte:** "Isso é duplicação ruim?" A resposta esperada é que se trata de duplicação **controlada e consciente**, o preço da autonomia (slide *Database per service*).

### 1.3 Monorepo não é monólito

**Faça:** abra o `Sentinel.slnx` e o `Directory.Packages.props`.

**Mostre:**
- Um repositório só, uma solução, versões de pacote num lugar só.
- Mesmo assim, cada serviço tem a sua imagem, o seu banco e o seu deploy.

**Pergunte:** "Onde o código mora muda a arquitetura?" A resposta é não. O que define microserviço é **implantação e dados independentes**, e não o número de repositórios.

---

## Parte 2 · Comunicação assíncrona e consistência eventual (12 min)

### 2.1 Fluxo feliz

**Ideia:** os serviços conversam por eventos, não por chamadas diretas.

**Faça:** no simulador, deixe a **MAQ-02** no cenário **Crítico**, a **MAQ-04** em **Aleatório** e clique em **Iniciar**.

**Mostre:**
- **Simulador:** o contador **202 Accepted** sobe. A leitura foi aceita, mas ainda não foi processada.
- **RabbitMQ → Queues:** as mensagens fluem por `dados-sensor-queue`, `relatorios-leituras-queue`, `critico-queue` e `alerta-queue`.
- **Simulador:** os cards mudam de cor conforme o backend classifica.
- **Painel desktop:** o alerta crítico aparece e o som toca.

### 2.2 Topologia e publish/subscribe

**Faça:** abra `infra/rabbitmq/definitions.json` e, no RabbitMQ, a aba *Exchanges* → `dados-sensor-exchange`.

**Mostre:** a mesma exchange entrega a leitura para **duas filas**, uma da Análise e outra do Relatórios. O Relatórios foi criado **sem alterar uma linha do Monitoramento**.

**Pergunte:** "Quantos serviços o Monitoramento conhece?" A resposta é nenhum. Ele só publica "leitura registrada".

### 2.3 Consistência eventual

**Faça:** troque o cenário da **MAQ-01** de Normal para **Crítico**.

**Mostre:** a cor do card **não muda na hora**, e leva alguns segundos para mudar. É o tempo de os eventos percorrerem o sistema.

**Pergunte:** "Isso é um bug?" A resposta é não: é **consistência eventual**, um trade-off assumido (slide *O preço da distribuição*).

### 2.4 Desacoplamento temporal

**Faça:** rode `docker stop sentinel-analise-preditiva` e espere cerca de 20 segundos.

**Mostre:**
- **Simulador:** os 202 continuam. A ingestão nem percebe a queda.
- **RabbitMQ:** a `dados-sensor-queue` **acumula** mensagens.

**Faça:** rode `docker start sentinel-analise-preditiva`.

**Mostre:** o backlog é processado, e os alertas atrasados chegam ao painel.

**Pergunte:** "Com HTTP síncrono entre Monitoramento e Análise, o que os sensores teriam recebido?"

---

## Parte 3 · API Gateway (10 min)

**Ideia:** o gateway é a porta de entrada, e não o cérebro do sistema: ele não tem regra de negócio.

Use o arquivo `Sentinel.Gateway.http`:

| Passo | Requisição | Resultado esperado | O que mostra |
|---|---|---|---|
| 1 | `GET /api/analises` sem token | **401** | Autenticação centralizada: o serviço nem é chamado |
| 2 | Token de **dispositivo** + `POST /api/leituras` | **202** | Roteamento: `/api/leituras` vira `/registrar-dadosSensor` |
| 3 | Mesmo token + `GET /api/leituras` | **403** | Autorização por perfil: autenticado, mas sem permissão |
| 4 | Token de **operador** + `GET /api/leituras` | **200** e header `X-Correlation-Id` | Política de entrada aplicada a todos os requests |

**Faça:** no simulador, clique em **⚡ Disparar rajada** (30 grupos).

**Mostre:** o contador **429** sobe. O rate limit é de 60 requisições a cada 10s por dispositivo, e o serviço de trás nem é chamado.

**Faça:** abra `Sentinel.Gateway/Sentinel.Gateway/appsettings.json`, na seção `ReverseProxy`.

**Mostre:** as rotas são **configuração**, não código.

**O "furo":** abra http://localhost:5000/leituras direto, sem token. A chamada **funciona**.

**Pergunte:** "Então o gateway é inútil?" A resposta é não: em produção, os serviços ficam numa rede privada e **só o gateway é exposto**. As portas abertas aqui existem só para a aula.

**Discussão:** o gateway é um ponto único de falha? Sim, por isso roda com várias instâncias atrás de um load balancer.

---

## Parte 4 · Síncrono × assíncrono lado a lado (8 min)

**Ideia:** comunicação síncrona e assíncrona são trade-offs.

**Faça:** no simulador, aba **Síncrono × Assíncrono**, consulte **MAQ-01**.

**Mostre:**

| | Síncrono | Assíncrono |
|---|---|---|
| Como funciona | Relatórios chama 2 serviços por HTTP | Relatórios lê o próprio banco |
| Tempo | Maior | Menor |
| Dado | Sempre atual | Pode atrasar (campo "último evento") |

**Faça:** rode `docker stop sentinel-monitoramento-sensores` e consulte de novo.

**Mostre:**
- **Síncrono:** aviso e **fallback**. O campo `fontes.leituras` mostra "cache local do Relatórios (fallback)".
- **Assíncrono:** responde sem perceber a queda.

**Faça:** rode `docker start sentinel-monitoramento-sensores`.

**Mensagem:** o síncrono acopla **no tempo** (os dois precisam estar de pé) e o assíncrono acopla **no contrato do evento**.

---

## Parte 5 · Resiliência (20 min)

**Ideia:** sistemas distribuídos falham, e a questão não é "se", mas "quando". Mostre a tabela da seção *Resiliência* do `README.md`, que liga cada mecanismo do slide ao código.

### 5.1 Transactional Outbox: o broker cai e nada se perde

**Faça:** rode `docker stop sentinel-rabbitmq` e deixe a simulação rodando por cerca de 20s.

**Mostre:**
- **Simulador:** os 202 continuam, porque a API grava a leitura e o evento **na mesma transação**.
- **Aspire → Metrics:** a métrica `sentinel.outbox.pendentes` sobe.
- http://localhost:5000/health/ready responde **Degraded**: o serviço funciona, com limitação.

**Faça:** rode `docker start sentinel-rabbitmq`.

**Mostre:** o outbox esvazia sozinho e os alertas chegam. No Aspire, o span de publish traz o atributo `sentinel.outbox.espera_ms`, com quanto tempo o evento ficou esperando.

**Pergunte:** "O que aconteceria se a API publicasse direto no RabbitMQ e só depois gravasse no banco?" A resposta é **dual write**: as duas operações podem ficar inconsistentes.

### 5.2 Retry com atraso e Dead Letter Queue

**Faça:** rode `docker stop sentinel-postgres-analise`. No card da **MAQ-03**, clique em **Enviar** uma vez.

**Mostre (RabbitMQ → Queues):**
- As mensagens vão para a `dados-sensor-retry-queue`, esperam 5s e **voltam sozinhas**. São 3 novas tentativas, sem loop quente.
- Depois da 4ª falha, as mensagens caem na **`dados-sensor-dlq`**.

**Faça:** abra a `dados-sensor-dlq` → *Get messages*.

**Mostre:** os headers `x-sentinel-erro`, `x-sentinel-tentativas` e `x-sentinel-fila-origem`.

**Faça:** rode `docker start sentinel-postgres-analise`.

**Variação:** repita, mas suba o banco **antes** da 4ª tentativa. A análise acontece sem perda nenhuma.

### 5.3 Mensagem envenenada

**Faça:** no RabbitMQ, abra *Exchanges* → `dados-sensor-exchange` → *Publish message*, com routing key `dados-sensor-key` e payload `isto não é json`.

**Mostre:** ela vai **direto** para a `dados-sensor-dlq` e para a `relatorios-leituras-dlq`, **sem retry**. As outras mensagens seguem normalmente.

**Pergunte:** "Por que não tentar de novo?" A resposta é que é um erro **permanente**: tentar de novo só trava a fila.

### 5.4 Timeout e circuit breaker

**Faça:** rode `docker pause sentinel-analise-preditiva`. Na aba Síncrono × Assíncrono, consulte algumas vezes seguidas.

**Mostre:**
- **Primeiras consultas:** demoram cerca de 6s (timeout de 2s por tentativa mais retries) e trazem aviso de "tempo limite".
- **Depois de algumas falhas:** o aviso muda para **"circuit breaker ABERTO"** e a resposta fica **imediata**. O sistema para de insistir num serviço doente.
- **Aspire:** o trace mostra as tentativas e os timeouts.

**Faça:** rode `docker unpause sentinel-analise-preditiva`. Em cerca de 15s, o circuito fecha de novo.

### 5.5 Bulkhead: isolamento de falha

**Faça:** com a Análise em `docker pause`, dispare 15 relatórios síncronos ao mesmo tempo. Em PowerShell 7:
```powershell
1..15 | ForEach-Object -Parallel {
  (Invoke-WebRequest "http://localhost:5004/relatorios/sincrono/maquinas/MAQ-01" -SkipHttpErrorCheck).StatusCode
} -ThrottleLimit 15
```

**Mostre:** parte das chamadas recebe **503 na hora**, porque o limite é de 5 simultâneas mais 5 na fila. Enquanto isso, o relatório **assíncrono** responde normalmente.

**Mensagem:** uma dependência lenta não consome o serviço inteiro.

Ao final, rode `docker unpause sentinel-analise-preditiva`.

### 5.6 Idempotência (discussão, sem execução)

**Pergunte:** "O RabbitMQ entrega cada mensagem *pelo menos uma vez*. O que acontece se a Análise cair depois de gravar e antes de confirmar a mensagem?"

**Mostre no código:**
- **Análise:** índice único em máquina + horário, e o alerta usa o mesmo Id da análise.
- **Relatórios:** o Id do evento é a chave primária.
- **Painel desktop:** ignora alertas com Id repetido.

---

## Parte 6 · Health checks (8 min)

**Ideia:** a plataforma precisa saber **se reinicia** o serviço ou **se para de mandar tráfego** para ele.

**Faça:** abra http://localhost:5000/health/live e http://localhost:5000/health/ready.

**Mostre:** o *live* não verifica nada além do processo; o *ready* verifica o banco e o RabbitMQ, com o tempo de cada verificação.

**Faça:** rode `docker stop sentinel-postgres-sensores`.

**Mostre:**

| O quê | Resultado | Por quê |
|---|---|---|
| `/health/live` | Continua **200** | Reiniciar o processo não traria o banco de volta |
| `/health/ready` | **503** | O serviço não consegue atender |
| http://localhost:8000/health/destinos | Em cerca de 10s, `monitoramento: Unhealthy` | O gateway tirou o serviço do roteamento |
| Simulador | "Saúde dos serviços" fica vermelho; os envios recebem 503 imediato | O gateway não espera timeout de um serviço sabidamente fora |
| `docker ps` | Em cerca de 30s, `(unhealthy)` | Healthcheck do Docker |

**Faça:** rode `docker start sentinel-postgres-sensores`. Tudo volta sozinho.

**Faça:** compare os três `/ready` (portas 5000, 5002 e 5004) com o RabbitMQ parado (`docker stop sentinel-rabbitmq`):

| Serviço | Estado | Motivo |
|---|---|---|
| Monitoramento | **Degraded** | Ainda aceita leituras, via outbox |
| Relatórios | **Degraded** | Ainda consulta |
| Análise | **Unhealthy** | Sem fila, não há trabalho |

**Pergunte:** "Por que o Relatórios não coloca o Monitoramento no seu `/ready`?" A resposta é que isso provocaria **falha em cascata**: a queda de um serviço derrubaria o outro. Mostre http://localhost:5004/health/dependencias, que é só informativo.

Ao final, rode `docker start sentinel-rabbitmq`.

**Ligação com o deck:** esses endpoints são exatamente o que o Kubernetes e o Azure Container Apps usam em `livenessProbe` e `readinessProbe`.

---

## Parte 7 · Observabilidade (10 min)

**Ideia:** logs, métricas e traces **correlacionados**, usando o padrão OpenTelemetry.

### 7.1 Trace de ponta a ponta

**Faça:** no Aspire, abra *Traces* → um trace `simular leituras MAQ-02`.

**Mostre:** o caminho completo: simulador → gateway → Monitoramento → INSERT → publish → Análise → INSERT → publish → Relatórios e painel desktop.

**Explique:** no HTTP, o header `traceparent` é propagado automaticamente. No RabbitMQ.Client 6.x, isso foi feito **à mão** em `PropagacaoMensageria.cs`, que é o que as bibliotecas de instrumentação fazem por baixo dos panos.

### 7.2 Fan-in com links

**Mostre:** no span `dados-sensor-queue process`, há **links** para as 3 leituras do grupo. A Análise junta 3 eventos num só processamento.

### 7.3 Métricas e logs

**Mostre:**
- *Metrics*: `sentinel.analises.realizadas` por `classificacao`, `sentinel.leituras.registradas`, `sentinel.outbox.pendentes` e `sentinel.mensagens.falhas` (retry × DLQ).
- *Structured logs*: clique num log de erro da Parte 5 e veja o trace completo daquela falha.

**Pergunte:** "Como vocês achariam a causa da falha da Parte 5.2 só com `docker logs` de 5 containers?"

### 7.4 Correlation-Id × TraceId

**Faça:** no `.http` do gateway, envie uma requisição com o header `X-Correlation-Id: aula-123`.

**Mostre:** no Aspire, busque por `sentinel.correlation_id`. O Correlation-Id é **nosso**, legível e útil para suporte. O `traceparent` é o **padrão** que liga os spans entre os serviços.

---

## Parte 8 · Limites e custos (discussão, 8 min)

Use o próprio Sentinel como exemplo do slide **"O custo invisível dos microserviços"**.

**Conte com a turma:** para 4 serviços de negócio, foram necessários **11 containers**, um broker, 4 bancos, um gateway, telemetria, retry, DLQ, outbox e health checks.

**Estado em memória.** A Análise guarda as leituras de cada grupo na memória enquanto espera completar as 3. Rodar `docker compose up -d --scale sentinel-analise-preditiva=3` (depois de remover `container_name` e a porta fixa dela no compose) **quebra o agrupamento**: leituras da mesma máquina caem em instâncias diferentes.

**Pergunte:** "Como resolver?" Algumas respostas possíveis:
- o produtor envia a leitura completa num evento só;
- particionar por máquina (consistent hash);
- guardar o estado fora do processo, num Redis, por exemplo.

**Contrato duplicado.** `DadosSensor` existe no produtor e nos consumidores. O projeto original tinha um bug assim: `Horario` × `DataHora` quebrava o fluxo sem erro nenhum.

**Pergunte:** compartilhar um pacote de contratos ou duplicar? O que muda no versionamento?

**Monolith First.** Este domínio justificaria microserviços numa empresa com um time só? Quais sinais (slide *Quando microserviços costumam ser uma má ideia*) estariam presentes?

**Fechamento:** volte ao slide final, *"Microserviços são uma estratégia, não um troféu"*.

---

## Plano B: problemas comuns na hora

| Sintoma | Causa provável | Solução |
|---|---|---|
| Serviço reiniciando ou `unhealthy` logo na subida | Volume com schema antigo | `docker compose down -v` e depois `docker compose up -d --build` |
| Filas de retry ou DLQ não aparecem no RabbitMQ | Definições antigas carregadas | `docker compose restart rabbitmq` (ou `down -v`) |
| Painel desktop não abre | RabbitMQ ou `postgres-alertas` fora | Confira `sentinel-rabbitmq` e `sentinel-postgres-alertas` |
| Cards do simulador "Sem dados" | Primeira consulta ainda não feita | Espere cerca de 10s (o painel consulta a cada 5s) |
| Muitos 429 no painel do simulador | Rajada recente ou consultas repetidas | Espere 10s (a janela do rate limit) |
| Aspire sem traces | Dashboard fora | `docker start sentinel-aspire-dashboard` |
| Ficou algum container pausado | `docker pause` esquecido | `docker unpause <container>` |
