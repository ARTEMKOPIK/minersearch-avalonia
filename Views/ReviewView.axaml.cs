using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace MinerSearch.Avalonia.Views;

public partial class ReviewView : UserControl
{
    public ReviewView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
