# Sentinel · Demo de Arquitetura de Microserviços

O Sentinel é um sistema de monitoramento industrial usado como base nas aulas de microserviços. Os sensores das máquinas enviam leituras, uma análise preditiva classifica o risco de falha e o operador recebe alertas em tempo real.

O objetivo não é o domínio em si, mas **mostrar na prática as decisões e os trade-offs** de uma arquitetura de microserviços.

## Visão geral

### Contexto (C4 · Nível 1)

![C4 Nível 1 - Contexto](anexos/Diagramas/C4%20-%20nivel%201.png)

### Containers (C4 · Nível 2)

![C4 Nível 2 - Containers](anexos/Diagramas/C4%20-%20nivel%202.png)

Os fontes PlantUML dos diagramas estão em [`anexos/Diagramas`](anexos/Diagramas).

## Serviços

| Projeto | Papel |
|---|---|
| `Sentinel.Gateway` | Porta de entrada única (YARP) |
| `Sentinel.Monitoramento.Sensores` | Recebe as leituras dos sensores |
| `Sentinel.Analise.Preditiva` | Classifica o risco de cada máquina |
| `Sentinel.Relatorios` | Relatórios por máquina |
| `Sentinel.Alertas.Acoes` | Painel desktop do operador |
| `Sentinel.Simulador` | Simula as máquinas e visualiza o sistema ao vivo |

Cada serviço tem o **próprio banco PostgreSQL** e eles conversam principalmente **por eventos no RabbitMQ**.

## O que a demo mostra

- **Database per service:** um banco por serviço, sem compartilhamento.
- **Comunicação síncrona × assíncrona:** as duas abordagens lado a lado, com seus custos.
- **API Gateway:** autenticação, autorização e rate limit num só lugar.
- **Resiliência:** retry, circuit breaker, fallback, outbox e dead letter queue.
- **Health checks:** liveness e readiness.
- **Observabilidade:** traces, métricas e logs com OpenTelemetry.

## Como rodar

Pré-requisitos: Docker Desktop e .NET 10 SDK.

```bash
docker compose up -d --build
```

Depois, abra o painel desktop `Sentinel.Alertas.Acoes` pelo Visual Studio, a partir do `Sentinel.slnx`.

| O quê | Endereço |
|---|---|
| Simulador | http://localhost:5100 |
| API Gateway | http://localhost:8000 |
| Aspire Dashboard | http://localhost:18888 |
| RabbitMQ | http://localhost:15672 (admin / admin) |

Para encerrar e apagar os dados:

```bash
docker compose down -v
```

## Guias de demonstração

- [Demo básica (~25 min)](anexos/guia-demo-basica.md)
- [Demo completa (~80–90 min)](anexos/guia-demo-completa.md)

## Estrutura

```
Sentinel/
├── Sentinel.slnx            solução única (monorepo)
├── docker-compose.yml       sobe todo o ambiente
├── infra/                   configuração do RabbitMQ
├── Sentinel.*/              um projeto por serviço
└── anexos/                  apresentação, guias e diagramas
```

> Monorepo não é monólito: cada serviço continua com imagem, banco e deploy independentes.
