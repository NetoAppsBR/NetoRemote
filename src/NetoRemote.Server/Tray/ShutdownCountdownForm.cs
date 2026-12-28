using System.Drawing;
using NetoRemote.Core.Power;

namespace NetoRemote.Server.Tray;

/// <summary>
/// Janela de aviso sempre por cima (inclusive de vídeos em tela cheia) exibida durante os 30 segundos
/// antes de desligar ou reiniciar o PC, com botão grande para cancelar imediatamente.
/// </summary>
public sealed class ShutdownCountdownForm : Form
{
    private readonly Label _titleLabel;
    private readonly Label _detailLabel;
    private readonly Button _cancelButton;

    public ShutdownCountdownForm(Action onCancelClicked)
    {
        Text = "NetoRemote — Aviso de Energia";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        ShowInTaskbar = true;
        BackColor = Color.FromArgb(18, 22, 31);
        ForeColor = Color.White;
        Size = new Size(520, 230);
        Padding = new Padding(24);

        _titleLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 56,
            Font = new Font("Segoe UI", 20f, FontStyle.Bold),
            ForeColor = Color.FromArgb(248, 250, 252),
            TextAlign = ContentAlignment.MiddleCenter,
            Text = "Desligando o PC em 30s"
        };

        _detailLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 46,
            Font = new Font("Segoe UI", 12f, FontStyle.Regular),
            ForeColor = Color.FromArgb(203, 213, 225),
            TextAlign = ContentAlignment.MiddleCenter,
            Text = "Você também pode cancelar pelo iPhone ou dizendo \"Alexa, ligar computador\"."
        };

        _cancelButton = new Button
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(185, 28, 28),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            Text = "CANCELAR AGORA",
            Cursor = Cursors.Hand
        };
        _cancelButton.FlatAppearance.BorderSize = 0;
        _cancelButton.Click += (_, _) => onCancelClicked();

        Controls.Add(_cancelButton);
        Controls.Add(_detailLabel);
        Controls.Add(_titleLabel);
    }

    public void UpdateCountdown(PowerCountdownState state)
    {
        var verb = state.Action == PowerCountdownAction.Restart ? "Reiniciando" : "Desligando";
        _titleLabel.Text = $"{verb} o PC em {state.SecondsRemaining}s";
        _detailLabel.Text = $"Solicitado por: {state.Source}. Clique abaixo, use o iPhone ou diga \"Alexa, ligar computador\".";
    }
}
