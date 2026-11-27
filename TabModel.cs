using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using Microsoft.Web.WebView2.Wpf;

namespace CustomBrowser;

public class TabModel : INotifyPropertyChanged
{
    public WebView2 View { get; } = new() { Visibility = Visibility.Collapsed };

    string _title = "New tab";
    ImageSource? _favicon;
    bool _isSelected, _isLoading;
    double _width = 190;

    public string Title { get => _title; set => Set(ref _title, value); }
    public ImageSource? Favicon { get => _favicon; set => Set(ref _favicon, value); }
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }
    public bool IsLoading { get => _isLoading; set => Set(ref _isLoading, value); }
    public double Width { get => _width; set => Set(ref _width, value); }

    public event PropertyChangedEventHandler? PropertyChanged;

    void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
