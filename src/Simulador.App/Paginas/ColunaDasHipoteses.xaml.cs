using System.Windows;
using System.Windows.Controls;
using Simulador.App.Base;
using Simulador.App.Telas;

namespace Simulador.App.Paginas;

/// <summary>O que a lei ainda não decidiu, ao lado da conta que muda com cada escolha.</summary>
public partial class ColunaDasHipoteses : UserControl
{
    public ColunaDasHipoteses()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                Movimento.Entrar(this);
            }
        };
    }

    private HipotesesVM Escolhas => (HipotesesVM)DataContext;

    private void Fechar(object quem, RoutedEventArgs e) => Escolhas.Aberta = false;

    private void VoltarAoPadrao(object quem, RoutedEventArgs e) => Escolhas.VoltarAoPadrao();
}
