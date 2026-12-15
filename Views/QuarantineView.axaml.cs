using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace MinerSearch.Avalonia.Views;

public partial class QuarantineView : UserControl
{
    public QuarantineView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
