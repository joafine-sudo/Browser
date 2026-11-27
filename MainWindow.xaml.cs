using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;

namespace CustomBrowser;

public partial class MainWindow : Window
{
    private readonly Settings _settings = Settings.Load();
    private readonly ObservableCollection<TabModel> _tabs = new();

    private CoreWebView2Environment? _environment;
    private TabModel? _selectedTab;

    private bool _loadingBarVisible;
    private bool _isMaximized;
    private bool _isInitializing;

    private Rect _restoreBounds;

    public MainWindow()
    {
        InitializeComponent();

        TabStrip.ItemsSource = _tabs;

        ApplyTheme(false);

        Loaded += async (_, _) => await InitializeAsync();
    }

    // ==========================================
    // INITIALIZATION
    // ==========================================

    private async Task InitializeAsync()
    {
        if (_isInitializing)
            return;

        _isInitializing = true;

        try
        {
            string dataDirectory = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "CustomBrowser",
                "Profile");

            Directory.CreateDirectory(dataDirectory);

            var options = new CoreWebView2EnvironmentOptions
            {
                AreBrowserExtensionsEnabled = true
            };

            _environment = await CoreWebView2Environment.CreateAsync(
                null,
                dataDirectory,
                options);

            await NewTabAsync();

            UpdateTabWidths();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Browser initialization failed:\n\n{ex.Message}",
                "Initialization Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Close();
        }
        finally
        {
            _isInitializing = false;
        }
    }

    // ==========================================
    // THEME
    // ==========================================

    private void ApplyTheme(bool animate)
    {
        var theme = ThemeManager.Find(_settings.ThemeName);

        ThemeManager.Apply(
            theme,
            _settings.Accent,
            animate && _settings.Animations);

        foreach (var tab in _tabs)
        {
            if (tab.View.CoreWebView2 != null)
            {
                tab.View.CoreWebView2.Profile.PreferredColorScheme =
                    GetColorScheme(theme);
            }
        }
    }

    private static CoreWebView2PreferredColorScheme GetColorScheme(
        AppTheme theme)
    {
        return theme.Dark
            ? CoreWebView2PreferredColorScheme.Dark
            : CoreWebView2PreferredColorScheme.Light;
    }

    // ==========================================
    // TAB MANAGEMENT
    // ==========================================

    private async Task NewTabAsync(string? target = null)
    {
        if (_environment == null)
            return;

        var tab = new TabModel();

        Host.Children.Add(tab.View);
        _tabs.Add(tab);

        SelectTab(tab);
        UpdateTabWidths();

        tab.PropertyChanged += (_, e) =>
        {
            if (tab != _selectedTab)
                return;

            if (e.PropertyName == nameof(TabModel.IsLoading))
                RefreshLoadingBar();

            if (e.PropertyName == nameof(TabModel.Title))
                Title = $"{tab.Title} - Private Browser";
        };

        try
        {
            await tab.View.EnsureCoreWebView2Async(_environment);

            var core = tab.View.CoreWebView2;

            if (core == null)
            {
                throw new InvalidOperationException(
                    "WebView2 initialization returned null.");
            }

            core.Profile.PreferredColorScheme =
                GetColorScheme(
                    ThemeManager.Find(_settings.ThemeName));

            core.Profile.PreferredTrackingPreventionLevel =
                _settings.BlockThirdPartyCookies
                    ? CoreWebView2TrackingPreventionLevel.Strict
                    : CoreWebView2TrackingPreventionLevel.Balanced;

            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;

            if (_settings.AdBlockEnabled)
            {
                await core.AddScriptToExecuteOnDocumentCreatedAsync(
                    AdBlocker.CosmeticScript);
            }

            // RESOURCE FILTERING

            core.AddWebResourceRequestedFilter(
                "*",
                CoreWebView2WebResourceContext.All);

            core.WebResourceRequested += (_, e) =>
            {
                if (_settings.DoNotTrack)
                {
                    try
                    {
                        e.Request.Headers.SetHeader("DNT", "1");
                    }
                    catch
                    {
                    }
                }

                if (!_settings.AdBlockEnabled)
                    return;

                if (Uri.TryCreate(
                    e.Request.Uri,
                    UriKind.Absolute,
                    out var uri) &&
                    AdBlocker.ShouldBlock(uri))
                {
                    e.Response = _environment.CreateWebResourceResponse(
                        Stream.Null,
                        403,
                        "Blocked",
                        "Content-Type: text/plain");
                }
            };

            // NAVIGATION EVENTS

            core.DocumentTitleChanged += (_, _) =>
            {
                tab.Title = string.IsNullOrWhiteSpace(core.DocumentTitle)
                    ? "New Tab"
                    : core.DocumentTitle;
            };

            core.SourceChanged += (_, _) =>
            {
                if (tab == _selectedTab)
                    UpdateAddress();
            };

            core.NavigationStarting += (_, _) =>
            {
                tab.IsLoading = true;

                if (tab == _selectedTab)
                    UpdateAddress();
            };

            core.NavigationCompleted += (_, _) =>
            {
                tab.IsLoading = false;

                if (tab == _selectedTab)
                    UpdateAddress();
            };

            core.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;

                if (!string.IsNullOrWhiteSpace(e.Uri))
                    _ = NewTabAsync(e.Uri);
            };

            core.WebMessageReceived += (_, e) =>
                OnStartMessage(core, e);

            // FAVICON

            core.FaviconChanged += async (_, _) =>
            {
                try
                {
                    using var stream = await core.GetFaviconAsync(
                        CoreWebView2FaviconImageFormat.Png);

                    if (stream == null)
                    {
                        tab.Favicon = null;
                        return;
                    }

                    var bitmap = new BitmapImage();

                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = stream;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    tab.Favicon = bitmap;
                }
                catch
                {
                    tab.Favicon = null;
                }
            };

            Navigate(core, target ?? _settings.HomePage);
        }
        catch (Exception ex)
        {
            _tabs.Remove(tab);
            Host.Children.Remove(tab.View);

            tab.View.Dispose();

            if (_selectedTab == tab)
            {
                _selectedTab = null;

                if (_tabs.Count > 0)
                    SelectTab(_tabs[0]);
                else
                    Close();
            }

            UpdateTabWidths();

            MessageBox.Show(
                $"Unable to create tab:\n\n{ex.Message}",
                "Tab Error",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void SelectTab(TabModel tab)
    {
        if (!_tabs.Contains(tab))
            return;

        _selectedTab = tab;

        foreach (var current in _tabs)
        {
            current.IsSelected = current == tab;

            current.View.Visibility =
                current == tab
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        Title = $"{tab.Title} - Private Browser";

        UpdateAddress(true);
        RefreshLoadingBar();
    }

    private void CloseTab(TabModel tab)
    {
        if (!_tabs.Contains(tab))
            return;

        void RemoveTab()
        {
            if (!_tabs.Contains(tab))
                return;

            int index = _tabs.IndexOf(tab);
            bool wasSelected = _selectedTab == tab;

            _tabs.Remove(tab);
            Host.Children.Remove(tab.View);

            tab.View.Dispose();

            if (_tabs.Count == 0)
            {
                Close();
                return;
            }

            if (wasSelected)
            {
                SelectTab(
                    _tabs[Math.Min(index, _tabs.Count - 1)]);
            }

            UpdateTabWidths();
        }

        var container =
            TabStrip.ItemContainerGenerator.ContainerFromItem(tab)
            as FrameworkElement;

        if (container == null || !_settings.Animations)
        {
            RemoveTab();
            return;
        }

        var scale = new ScaleTransform(1, 1);

        container.RenderTransformOrigin = new Point(0.5, 0.5);
        container.RenderTransform = scale;

        var fade = new DoubleAnimation(
            0,
            TimeSpan.FromMilliseconds(150));

        fade.Completed += (_, _) => RemoveTab();

        scale.BeginAnimation(
            ScaleTransform.ScaleXProperty,
            new DoubleAnimation(
                0.6,
                TimeSpan.FromMilliseconds(150)));

        container.BeginAnimation(
            OpacityProperty,
            fade);
    }

    private void UpdateTabWidths()
    {
        if (_tabs.Count == 0)
            return;

        double available =
            TitleBar.ActualWidth -
            CaptionButtons.ActualWidth - 90;

        double width = Math.Clamp(
            available / _tabs.Count,
            90,
            220);

        foreach (var tab in _tabs)
            tab.Width = width;
    }

    // ==========================================
    // TAB EVENTS
    // ==========================================

    private void Tab_MouseDown(
        object sender,
        MouseButtonEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext
            is not TabModel tab)
            return;

        if (e.ChangedButton == MouseButton.Left)
            SelectTab(tab);
        else if (e.ChangedButton == MouseButton.Middle)
            CloseTab(tab);
    }

    private void CloseTab_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext
            is TabModel tab)
        {
            CloseTab(tab);
        }
    }

    // ==========================================
    // ADDRESS BAR
    // ==========================================

    private void UpdateAddress(bool force = false)
    {
        var source =
            _selectedTab?.View.CoreWebView2?.Source ?? "";

        bool internalPage =
            source.StartsWith(
                "data:",
                StringComparison.OrdinalIgnoreCase) ||
            source.StartsWith(
                "about:",
                StringComparison.OrdinalIgnoreCase) ||
            source.Length == 0;

        if (force || !Address.IsKeyboardFocusWithin)
            Address.Text = internalPage ? "" : source;

        LockIcon.Text =
            source.StartsWith(
                "https:",
                StringComparison.OrdinalIgnoreCase)
                ? "\uE72E"
                : internalPage
                    ? "\uE721"
                    : "\uE785";
    }

    private void Address_KeyDown(
        object sender,
        KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            string input = Address.Text.Trim();

            var core = _selectedTab?.View.CoreWebView2;

            if (input.Length == 0 || core == null)
                return;

            try
            {
                core.Navigate(ToUrl(input));
                _selectedTab!.View.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Navigation failed:\n{ex.Message}",
                    "Navigation Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            UpdateAddress(true);
            Keyboard.ClearFocus();
            e.Handled = true;
        }
    }

    private void Address_GotKeyboardFocus(
        object sender,
        KeyboardFocusChangedEventArgs e)
    {
        FocusRing.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(
                1,
                TimeSpan.FromMilliseconds(150)));

        Address.Dispatcher.BeginInvoke(
            new Action(Address.SelectAll));
    }

    private void Address_LostKeyboardFocus(
        object sender,
        KeyboardFocusChangedEventArgs e)
    {
        FocusRing.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(
                0,
                TimeSpan.FromMilliseconds(200)));
    }

    private string ToUrl(string input)
    {
        input = input.Trim();

        if (Uri.TryCreate(
            input,
            UriKind.Absolute,
            out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp ||
             uri.Scheme == Uri.UriSchemeHttps))
        {
            return uri.AbsoluteUri;
        }

        if (!input.Contains(' ') && input.Contains('.'))
            return "https://" + input;

        return string.Format(
            Startpage,
            Uri.EscapeDataString(input));
    }

    // ==========================================
    // LOADING BAR
    // ==========================================

    private void RefreshLoadingBar()
    {
        bool loading = _selectedTab?.IsLoading == true;

        if (loading == _loadingBarVisible)
            return;

        _loadingBarVisible = loading;

        if (loading)
        {
            LoadingBar.BeginAnimation(
                OpacityProperty,
                new DoubleAnimation(
                    1,
                    TimeSpan.FromMilliseconds(150)));

            LoadingT.BeginAnimation(
                TranslateTransform.XProperty,
                new DoubleAnimation(
                    -190,
                    Math.Max(LoadingBar.ActualWidth, 500),
                    TimeSpan.FromMilliseconds(1100))
                {
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase()
                });
        }
        else
        {
            var fade = new DoubleAnimation(
                0,
                TimeSpan.FromMilliseconds(250));

            fade.Completed += (_, _) =>
            {
                if (!_loadingBarVisible)
                {
                    LoadingT.BeginAnimation(
                        TranslateTransform.XProperty,
                        null);
                }
            };

            LoadingBar.BeginAnimation(
                OpacityProperty,
                fade);
        }
    }

    // ==========================================
    // NAVIGATION BUTTONS
    // ==========================================

    private void Back_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_selectedTab?.View.CoreWebView2?.CanGoBack == true)
            _selectedTab.View.GoBack();
    }

    private void Forward_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_selectedTab?.View.CoreWebView2?.CanGoForward == true)
            _selectedTab.View.GoForward();
    }

    private void Reload_Click(
        object sender,
        RoutedEventArgs e)
    {
        _selectedTab?.View.Reload();
    }

    private void NewTab_Click(
        object sender,
        RoutedEventArgs e)
    {
        _ = NewTabAsync();
    }

    private void Home_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_selectedTab?.View.CoreWebView2 is { } core)
            Navigate(core, _settings.HomePage);
    }

    private void Navigate(
        CoreWebView2 core,
        string target)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(target))
                target = "start";

            if (target == "start")
            {
                core.NavigateToString(
                    StartPage.Build(
                        _settings,
                        ThemeManager.Find(_settings.ThemeName)));
            }
            else
            {
                core.Navigate(ToUrl(target));
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Unable to navigate:\n{ex.Message}",
                "Navigation Error",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    // ==========================================
    // SIDE PANEL EVENTS
    // ==========================================

    private void Bookmarks_Click(
        object sender,
        RoutedEventArgs e)
    {
        TogglePanel("bookmarks");
    }

    private void Settings_Click(
        object sender,
        RoutedEventArgs e)
    {
        TogglePanel("settings");
    }

    private void Extensions_Click(
        object sender,
        RoutedEventArgs e)
    {
        TogglePanel("extensions");
    }

    private void ClosePanel_Click(
        object sender,
        RoutedEventArgs e)
    {
        ClosePanel();
    }

    // ==========================================
    // START PAGE MESSAGES
    // ==========================================

    private void OnStartMessage(
        CoreWebView2 core,
        CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var document =
                JsonDocument.Parse(e.WebMessageAsJson);

            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
                return;

            if (!root.TryGetProperty("token", out var token) ||
                token.ValueKind != JsonValueKind.String ||
                token.GetString() != StartPage.Token)
            {
                return;
            }

            if (!root.TryGetProperty("type", out var typeElement) ||
                typeElement.ValueKind != JsonValueKind.String)
            {
                return;
            }

            string? type = typeElement.GetString();

            if (type == "settings")
            {
                TogglePanel("settings");
                return;
            }

            if (!root.TryGetProperty("url", out var urlElement) ||
                urlElement.ValueKind != JsonValueKind.String)
            {
                return;
            }

            string url = urlElement.GetString()?.Trim() ?? "";

            if (type == "add")
            {
                string name = "";

                if (root.TryGetProperty("name", out var nameElement) &&
                    nameElement.ValueKind == JsonValueKind.String)
                {
                    name = nameElement.GetString()?.Trim() ?? "";
                }

                if (!url.Contains("://"))
                    url = "https://" + url;

                if (!Uri.TryCreate(
                    url,
                    UriKind.Absolute,
                    out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp &&
                     uri.Scheme != Uri.UriSchemeHttps))
                {
                    return;
                }

                _settings.Shortcuts.Add(
                    new Shortcut
                    {
                        Name = name.Length > 0 ? name : uri.Host,
                        Url = uri.ToString()
                    });
            }
            else if (type == "remove")
            {
                _settings.Shortcuts.RemoveAll(
                    x => string.Equals(
                        x.Url,
                        url,
                        StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                return;
            }

            _settings.Save();

            if (core == _selectedTab?.View.CoreWebView2)
                Navigate(core, "start");
        }
        catch (JsonException)
        {
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Start page message error: {ex.Message}");
        }
    }

    // ==========================================
    // WINDOW CONTROLS
    // ==========================================

    private void Min_Click(
        object sender,
        RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void Close_Click(
        object sender,
        RoutedEventArgs e)
    {
        Close();
    }

    private void Max_Click(
        object sender,
        RoutedEventArgs e)
    {
        ToggleMaximize();
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(
        IntPtr hwnd,
        uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(
        IntPtr monitor,
        ref MONITORINFO info);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int L;
        public int T;
        public int R;
        public int B;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int Size;
        public RECT Monitor;
        public RECT Work;
        public int Flags;
    }

    private void ToggleMaximize()
    {
        if (_isMaximized)
            RestoreFromMaximize();
        else
            MaximizeToWorkArea();
    }

    private void MaximizeToWorkArea()
    {
        var info = new MONITORINFO
        {
            Size = Marshal.SizeOf<MONITORINFO>()
        };

        IntPtr monitor = MonitorFromWindow(
            new WindowInteropHelper(this).Handle,
            2);

        var source = PresentationSource.FromVisual(this);

        if (monitor == IntPtr.Zero ||
            !GetMonitorInfo(monitor, ref info) ||
            source?.CompositionTarget == null)
        {
            return;
        }

        var transform = source.CompositionTarget.TransformFromDevice;

        _restoreBounds = WindowState == WindowState.Maximized
            ? RestoreBounds
            : new Rect(Left, Top, Width, Height);

        _isMaximized = true;

        WindowState = WindowState.Normal;

        Left = info.Work.L * transform.M11;
        Top = info.Work.T * transform.M22;

        Width = (info.Work.R - info.Work.L) * transform.M11;
        Height = (info.Work.B - info.Work.T) * transform.M22;

        UpdateMaxButton();
    }

    private void RestoreFromMaximize()
    {
        _isMaximized = false;

        WindowState = WindowState.Normal;

        Left = _restoreBounds.Left;
        Top = _restoreBounds.Top;

        Width = _restoreBounds.Width;
        Height = _restoreBounds.Height;

        UpdateMaxButton();
    }

    private void UpdateMaxButton()
    {
        MaxButton.Content = _isMaximized
            ? "\uE923"
            : "\uE922";

        MaxButton.ToolTip = _isMaximized
            ? "Restore"
            : "Maximize";
    }

    private void Window_StateChanged(
        object? sender,
        EventArgs e)
    {
        if (WindowState != WindowState.Maximized)
            return;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (WindowState != WindowState.Maximized)
                return;

            if (_isMaximized)
            {
                WindowState = WindowState.Normal;
                RestoreFromMaximize();
            }
            else
            {
                MaximizeToWorkArea();
            }
        }));
    }

    private void Window_SizeChanged(
        object sender,
        SizeChangedEventArgs e)
    {
        UpdateTabWidths();
    }

    // ==========================================
    // KEYBOARD SHORTCUTS
    // ==========================================

    private void Window_PreviewKeyDown(
        object sender,
        KeyEventArgs e)
    {
        bool control =
            (Keyboard.Modifiers & ModifierKeys.Control) != 0;

        if (control && e.Key == Key.T)
        {
            _ = NewTabAsync();
            e.Handled = true;
        }
        else if (control && e.Key == Key.W)
        {
            if (_selectedTab != null)
                CloseTab(_selectedTab);

            e.Handled = true;
        }
        else if (control && e.Key == Key.L)
        {
            Address.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.F5)
        {
            _selectedTab?.View.Reload();
            e.Handled = true;
        }
        else if (e.Key == Key.F11)
        {
            ToggleMaximize();
            e.Handled = true;
        }
    }
}