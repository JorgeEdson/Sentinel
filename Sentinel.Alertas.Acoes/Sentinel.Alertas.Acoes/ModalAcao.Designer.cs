namespace Sentinel.Alertas.Acoes
{
    partial class ModalAcao
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            btnSalvar = new Button();
            label1 = new Label();
            txtLaudo = new TextBox();
            SuspendLayout();
            btnSalvar.Location = new Point(121, 258);
            btnSalvar.Name = "btnSalvar";
            btnSalvar.Size = new Size(127, 26);
            btnSalvar.TabIndex = 0;
            btnSalvar.Text = "Salvar";
            btnSalvar.UseVisualStyleBackColor = true;
            btnSalvar.Click += btnSalvar_Click;
            label1.AutoSize = true;
            label1.Location = new Point(12, 9);
            label1.Name = "label1";
            label1.Size = new Size(84, 15);
            label1.TabIndex = 1;
            label1.Text = "Laudo Técnico";
            txtLaudo.Location = new Point(12, 39);
            txtLaudo.Multiline = true;
            txtLaudo.Name = "txtLaudo";
            txtLaudo.Size = new Size(392, 197);
            txtLaudo.TabIndex = 2;
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(424, 299);
            Controls.Add(txtLaudo);
            Controls.Add(label1);
            Controls.Add(btnSalvar);
            Name = "ModalAcao";
            Text = "ModalAcao";
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Button btnSalvar;
        private Label label1;
        private TextBox txtLaudo;
    }
}
