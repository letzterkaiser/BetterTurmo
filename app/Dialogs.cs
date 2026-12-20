using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace BetterTurmo;

// Alerts whose buttons say what they do ("Save", "Don't save", "Delete") instead of Yes / No.
// The first button is the default (Enter); the last is Cancel (Esc). Returns the index of the button pressed, or -1 if closed.
public static class Dialogs
{
    public static int Choose(Window owner, string title, string message, params string[] buttons)
    {
        int result = -1;
        var win = new Window
        {
            Title = title, Width = 440, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen, Owner = owner,
            Background = (Brush)Application.Current.Resources["Panel"], Foreground = (Brush)Application.Current.Resources["Fg"], FontFamily = new FontFamily("Segoe UI"), FontSize = 13,
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        for (int i = 0; i < buttons.Length; i++)
        {
            int idx = i;
            var b = new Button { Content = buttons[i], MinWidth = 90, MinHeight = 32, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0), IsDefault = i == 0, IsCancel = i == buttons.Length - 1 && buttons.Length > 1 };
            if (i == 0) b.Background = new SolidColorBrush(Color.FromRgb(0x2F, 0x5F, 0xA8));   // the likely action gets the accent
            b.Click += (s, e) => { result = idx; win.Close(); };
            row.Children.Add(b);
        }
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        root.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)Application.Current.Resources["DimHi"] });
        root.Children.Add(row);
        win.Content = root;
        win.ShowDialog();
        return result;
    }
}
