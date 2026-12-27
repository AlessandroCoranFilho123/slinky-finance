using System;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace SlinkyFinance.Avalonia;

/// <summary>
/// Calendário mensal compacto e moderno (substitui o <see cref="Calendar"/> Fluent dentro do
/// SeletorData): cabeçalho com setas centralizadas, grade de dias com estados
/// (fora do mês / hoje / selecionado) pintados pela paleta do tema. Semana começa no domingo,
/// como o calendário WPF de referência em pt-BR.
/// </summary>
public partial class CalendarioCompacto : UserControl
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");

    private DateTime _mesExibido;      // primeiro dia do mês mostrado
    private DateTime? _selecionada;

    /// <summary>Disparada quando o usuário escolhe um dia.</summary>
    public event EventHandler<DateTime>? DataEscolhida;

    public CalendarioCompacto()
    {
        InitializeComponent();
        _mesExibido = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        Montar();
    }

    /// <summary>Define a data selecionada (e navega para o mês dela). Usado ao abrir o popup.</summary>
    public void DefinirSelecionada(DateTime? data)
    {
        _selecionada = data;
        if (data is not null)
        {
            _mesExibido = new DateTime(data.Value.Year, data.Value.Month, 1);
        }
        Montar();
    }

    private void MesAnterior(object? sender, RoutedEventArgs e)
    {
        _mesExibido = _mesExibido.AddMonths(-1);
        Montar();
    }

    private void ProximoMes(object? sender, RoutedEventArgs e)
    {
        _mesExibido = _mesExibido.AddMonths(1);
        Montar();
    }

    private void Montar()
    {
        string mes = _mesExibido.ToString("MMMM", Cultura);
        TxtMes.Text = char.ToUpperInvariant(mes[0]) + mes[1..] + " " + _mesExibido.Year;

        DiasGrid.Children.Clear();

        int diasNoMes = DateTime.DaysInMonth(_mesExibido.Year, _mesExibido.Month);
        int primeiroDiaSemana = (int)_mesExibido.DayOfWeek;              // 0=domingo
        int totalCelulas = ((primeiroDiaSemana + diasNoMes + 6) / 7) * 7; // semanas completas
        DateTime hoje = DateTime.Today;

        for (int i = 0; i < totalCelulas; i++)
        {
            DateTime data = _mesExibido.AddDays(i - primeiroDiaSemana);
            bool foraDoMes = data.Month != _mesExibido.Month;

            var botao = new Button { Content = data.Day.ToString("d", Cultura) };
            botao.Classes.Add("cal-dia");
            if (foraDoMes) botao.Classes.Add("cal-dia-fora");
            if (data.Date == hoje) botao.Classes.Add("cal-dia-hoje");
            if (_selecionada is not null && data.Date == _selecionada.Value.Date)
            {
                botao.Classes.Add("cal-dia-selecionada");
            }

            DateTime capturada = data.Date;
            botao.Click += (_, _) =>
            {
                _selecionada = capturada;
                Montar();
                DataEscolhida?.Invoke(this, capturada);
            };

            DiasGrid.Children.Add(botao);
        }
    }
}
