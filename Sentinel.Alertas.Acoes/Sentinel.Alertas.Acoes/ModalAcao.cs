using Sentinel.Alertas.Acoes.Modelos;
using Sentinel.Alertas.Acoes.Services;

namespace Sentinel.Alertas.Acoes
{
    public partial class ModalAcao : Form
    {
        private readonly Guid _idAlerta;
        private readonly AcoesService _acoesService;

        public ModalAcao(Guid idAlerta, AcoesService acoesService)
        {
            InitializeComponent();
            Text = "Registrar ação";

            _idAlerta = idAlerta;
            _acoesService = acoesService;
        }

        private async void btnSalvar_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtLaudo.Text))
            {
                MessageBox.Show("Informe o laudo técnico.", "Atenção", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            btnSalvar.Enabled = false;

            try
            {
                await _acoesService.RegistrarAsync(new Acao
                {
                    Id = Guid.CreateVersion7(),
                    IdAlerta = _idAlerta,
                    Laudo = txtLaudo.Text.Trim(),
                    Horario = DateTime.UtcNow
                });

                MessageBox.Show("Ação salva com sucesso!", "Sucesso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erro ao salvar ação: {ex.Message}", "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                btnSalvar.Enabled = true;
            }
        }
    }
}
