using System.Windows;
using System.Windows.Controls;

namespace MyPlace.Win.Pages;

public partial class AddonsPage : UserControl
{
    private readonly AppHost _host;

    public AddonsPage(AppHost host)
    {
        InitializeComponent();
        _host = host;
        PathText.Text = "Папка для аддонов (уже создана): " + host.Folder.AddonsDir;
    }

    private void Open_Click(object sender, RoutedEventArgs e) => UiHelpers.OpenFolder(_host.Folder.AddonsDir);
}
