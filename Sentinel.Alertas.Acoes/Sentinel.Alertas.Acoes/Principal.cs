using System.Media;
using Sentinel.Alertas.Acoes.Modelos;
using Sentinel.Alertas.Acoes.Services;

namespace Sentinel.Alertas.Acoes
{
    public partial class Principal : Form
    {
        private readonly RabbitMQService _rabbitMQService;
        private readonly AcoesService _acoesService;

        public Principal(RabbitMQService rabbitMQService, AcoesService acoesService)
        {
            InitializeComponent();
            Text = "Sentinel - Painel de Alertas";

            _rabbitMQService = rabbitMQService;
            _acoesService = acoesService;

            ConfigurarGrid(dgvCriticos);
            ConfigurarGrid(dgvAlertas);

            _rabbitMQService.AlertaRecebido += alerta => AdicionarNaTela(dgvAlertas, alerta, "alerta.wav");
            _rabbitMQService.CriticoRecebido += alerta => AdicionarNaTela(dgvCriticos, alerta, "critico.wav");

            Shown += (_, _) => _rabbitMQService.IniciarConsumo();
        }

        private static void ConfigurarGrid(DataGridView grid)
        {
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.ReadOnly = true;
            grid.MultiSelect = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            grid.Columns.Add("Id", "Id");
            grid.Columns.Add("Horario", "Horário");
            grid.Columns.Add("IdMaquina", "Máquina");
            grid.Columns.Add("Mensagem", "Mensagem");

            grid.Columns["Id"]!.Visible = false;
            grid.Columns["Horario"]!.FillWeight = 15;
            grid.Columns["IdMaquina"]!.FillWeight = 15;
            grid.Columns["Mensagem"]!.FillWeight = 70;
        }

        private void AdicionarNaTela(DataGridView grid, Alerta alerta, string som)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => AdicionarNaTela(grid, alerta, som)));
                return;
            }

            if (grid.Rows.Cast<DataGridViewRow>().Any(r => r.Cells["Id"].Value is Guid id && id == alerta.Id))
                return;

            grid.Rows.Insert(0, alerta.Id, alerta.Horario.ToLocalTime().ToString("dd/MM HH:mm:ss"), alerta.IdMaquina, alerta.Mensagem);
            TocarSom(som);
        }

        private static void TocarSom(string arquivo)
        {
            var caminho = Path.Combine(AppContext.BaseDirectory, "Resources", arquivo);
            if (!File.Exists(caminho))
                return;

            try
            {
                new SoundPlayer(caminho).Play();
            }
            catch
            {
            }
        }

        private void dgvCriticos_CellClick(object? sender, DataGridViewCellEventArgs e) => AbrirModal(dgvCriticos, e.RowIndex);

        private void dgvAlertas_CellClick(object? sender, DataGridViewCellEventArgs e) => AbrirModal(dgvAlertas, e.RowIndex);

        private void AbrirModal(DataGridView grid, int indiceLinha)
        {
            if (indiceLinha < 0 || indiceLinha >= grid.Rows.Count)
                return;

            var linha = grid.Rows[indiceLinha];
            if (linha.Cells["Id"].Value is not Guid idAlerta)
                return;

            using var modal = new ModalAcao(idAlerta, _acoesService);

            if (modal.ShowDialog(this) == DialogResult.OK)
                grid.Rows.Remove(linha);
        }
    }
}
