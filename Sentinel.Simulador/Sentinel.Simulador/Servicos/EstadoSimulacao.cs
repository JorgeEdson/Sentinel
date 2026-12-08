using System.Collections.Concurrent;
using Sentinel.Simulador.Modelos;

namespace Sentinel.Simulador.Servicos
{
    public class EstadoSimulacao
    {
        private const int TamanhoLog = 60;

        private readonly object _lock = new();
        private readonly List<MaquinaSimulada> _maquinas = [];
        private readonly ConcurrentQueue<EventoLog> _log = new();
        private readonly ConcurrentQueue<(DateTime Quando, long Ms)> _envios = new();

        private long _enviadas, _aceitas, _limitadas, _naoAutorizadas, _falhas;

        public EstadoSimulacao() => DefinirQuantidade(3);

        public bool Rodando { get; private set; }
        public int IntervaloMs { get; private set; } = 3000;
        public EstadoBackend Backend { get; set; } = new();

        public void Iniciar() { Rodando = true; Registrar("info", "Simulação iniciada."); }
        public void Parar() { Rodando = false; Registrar("info", "Simulação parada."); }

        public void Configurar(int quantidade, int intervaloMs)
        {
            IntervaloMs = Math.Clamp(intervaloMs, 1000, 60000);
            DefinirQuantidade(Math.Clamp(quantidade, 1, 12));
            Registrar("info", $"Configuração: {quantidade} máquina(s), uma leitura completa a cada {IntervaloMs / 1000.0:0.#}s.");
        }

        public void DefinirCenario(string idMaquina, Cenario cenario)
        {
            lock (_lock)
            {
                var maquina = _maquinas.FirstOrDefault(m => m.Id == idMaquina);
                if (maquina is null) return;
                maquina.Cenario = cenario;
            }
            Registrar("info", $"{idMaquina}: cenário alterado para {cenario}.");
        }

        public IReadOnlyList<MaquinaSimulada> Maquinas()
        {
            lock (_lock)
                return _maquinas.Select(m => new MaquinaSimulada { Id = m.Id, Cenario = m.Cenario }).ToList();
        }

        public void RegistrarEnvio(ResultadoEnvio resultado)
        {
            Interlocked.Increment(ref _enviadas);
            switch (resultado.Status)
            {
                case >= 200 and < 300: Interlocked.Increment(ref _aceitas); break;
                case 429: Interlocked.Increment(ref _limitadas); break;
                case 401 or 403: Interlocked.Increment(ref _naoAutorizadas); break;
                default: Interlocked.Increment(ref _falhas); break;
            }

            _envios.Enqueue((DateTime.UtcNow, resultado.DuracaoMs));
            while (_envios.TryPeek(out var antigo) && antigo.Quando < DateTime.UtcNow.AddSeconds(-60))
                _envios.TryDequeue(out _);
        }

        public void Registrar(string nivel, string texto)
        {
            _log.Enqueue(new EventoLog(DateTime.UtcNow, nivel, texto));
            while (_log.Count > TamanhoLog)
                _log.TryDequeue(out _);
        }

        public void ZerarContadores()
        {
            _enviadas = _aceitas = _limitadas = _naoAutorizadas = _falhas = 0;
            _envios.Clear();
            Registrar("info", "Contadores zerados.");
        }

        public object Foto()
        {
            var backend = Backend;
            var ultimas = backend.Analises
                .GroupBy(a => a.IdMaquina)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.Horario).First());
            var resumo = backend.Resumo.ToDictionary(r => r.IdMaquina);

            var janela = _envios.Where(e => e.Quando > DateTime.UtcNow.AddSeconds(-30)).ToList();

            return new
            {
                Rodando,
                IntervaloMs,
                Maquinas = Maquinas().Select(m =>
                {
                    ultimas.TryGetValue(m.Id, out var analise);
                    resumo.TryGetValue(m.Id, out var r);
                    return new
                    {
                        m.Id,
                        Cenario = m.Cenario.ToString(),
                        Classificacao = analise?.Classificacao ?? "SemDados",
                        Temperatura = analise?.Temperatura,
                        Fluido = analise?.FluidoArrefecimento,
                        Rotacao = analise?.RotacaoMotor,
                        HorarioAnalise = analise?.Horario,
                        TotalLeituras = r?.TotalLeituras ?? 0,
                        TotalAlertas = r?.TotalAlertas ?? 0,
                        TotalCriticos = r?.TotalCriticos ?? 0
                    };
                }),
                Contadores = new
                {
                    Enviadas = Interlocked.Read(ref _enviadas),
                    Aceitas = Interlocked.Read(ref _aceitas),
                    Limitadas = Interlocked.Read(ref _limitadas),
                    NaoAutorizadas = Interlocked.Read(ref _naoAutorizadas),
                    Falhas = Interlocked.Read(ref _falhas),
                    LatenciaMediaMs = janela.Count == 0 ? 0 : Math.Round(janela.Average(e => e.Ms)),
                    LeiturasPorSegundo = Math.Round(janela.Count / 30.0, 1)
                },
                Servicos = backend.Destinos.Select(c => new
                {
                    Nome = c.Cluster,
                    Saude = c.Destinos.Count == 0 ? "Unknown"
                        : c.Destinos.All(d => d.Saude == "Healthy") ? "Healthy"
                        : c.Destinos.Any(d => d.Saude == "Unhealthy") ? "Unhealthy" : "Unknown"
                }),
                Backend = new { backend.AtualizadoEm, backend.Erro },
                Log = _log.Reverse().Take(40)
            };
        }

        private void DefinirQuantidade(int quantidade)
        {
            lock (_lock)
            {
                while (_maquinas.Count < quantidade)
                    _maquinas.Add(new MaquinaSimulada { Id = $"MAQ-{_maquinas.Count + 1:00}" });
                if (_maquinas.Count > quantidade)
                    _maquinas.RemoveRange(quantidade, _maquinas.Count - quantidade);
            }
        }
    }
}
