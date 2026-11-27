using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace CustomBrowser;

public partial class MainWindow
{
    private bool _panelOpen;
    private string? _panelMode;

    private const string Startpage =
        "https://www.startpage.com/sp/search?query={0}";

    // ==========================================
    // OPEN / CLOSE
    // ==========================================

    private void TogglePanel(string mode)
    {
        if (_panelOpen && _panelMode == mode)
        {
            ClosePanel();
            return;
        }

        _panelMode = mode;

        PanelTitle.Text = mode switch
        {
            "settings" => "Settings",
            "bookmarks" => "Bookmarks",
            _ => "Extensions"
        };

        if (mode == "settings")
            BuildSettings();
        else if (mode == "bookmarks")
            BuildBookmarks();
        else
            _ = BuildExtensionsAsync();

        if (!_panelOpen)
            OpenPanel();
    }

    private void OpenPanel()
    {
        _panelOpen = true;
        SidePanel.Visibility = Visibility.Visible;
        AnimateWidth(SidePanel, 340, null);
    }

    private void ClosePanel()
    {
        _panelOpen = false;

        AnimateWidth(SidePanel, 0, () =>
        {
            if (!_panelOpen)
                SidePanel.Visibility = Visibility.Collapsed;
        });
    }

    private void AnimateWidth(
        FrameworkElement element,
        double to,
        Action? done)
    {
        if (!_settings.Animations)
        {
            element.BeginAnimation(WidthProperty, null);
            element.Width = to;
            done?.Invoke();
            return;
        }

        var animation = new DoubleAnimation(
            to,
            TimeSpan.FromMilliseconds(260))
        {
            EasingFunction = new CubicEase
            {
                EasingMode = EasingMode.EaseOut
            }
        };

        if (done != null)
            animation.Completed += (_, _) => done();

        element.BeginAnimation(WidthProperty, animation);
    }

    // ==========================================
    // ANIMATIONS
    // ==========================================

    private void StaggerIn()
    {
        if (!_settings.Animations)
            return;

        int i = 0;

        foreach (UIElement element in PanelContent.Children)
        {
            var transform = new TranslateTransform(0, 12);
            element.RenderTransform = transform;

            var delay = TimeSpan.FromMilliseconds(40 * i++);

            element.BeginAnimation(
                OpacityProperty,
                new DoubleAnimation(0, 1,
                    TimeSpan.FromMilliseconds(260))
                {
                    BeginTime = delay
                });

            transform.BeginAnimation(
                TranslateTransform.YProperty,
                new DoubleAnimation(12, 0,
                    TimeSpan.FromMilliseconds(260))
                {
                    BeginTime = delay,
                    EasingFunction = new CubicEase
                    {
                        EasingMode = EasingMode.EaseOut
                    }
                });
        }
    }

    // ==========================================
    // UI HELPERS
    // ==========================================

    private TextBlock Section(string text)
    {
        var block = new TextBlock
        {
            Text = text.ToUpperInvariant(),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 20, 0, 10)
        };

        block.SetResourceReference(
            TextBlock.ForegroundProperty,
            "FgDimBrush");

        return block;
    }

    private TextBlock Dim(string text, double size = 12)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };

        block.SetResourceReference(
            TextBlock.ForegroundProperty,
            "FgDimBrush");

        return block;
    }

    private TextBox MakeBox()
    {
        var box = new TextBox
        {
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 8),
            BorderThickness = new Thickness(0)
        };

        box.SetResourceReference(
            Control.BackgroundProperty, "SurfaceBrush");

        box.SetResourceReference(
            Control.ForegroundProperty, "FgBrush");

        box.SetResourceReference(
            TextBox.CaretBrushProperty, "FgBrush");

        return box;
    }

    private ToggleButton MakeChip(
        object content,
        bool isChecked)
    {
        return new ToggleButton
        {
            Style = (Style)FindResource("ChipStyle"),
            Content = content,
            IsChecked = isChecked
        };
    }

    private Button MakeAccentButton(
        string text,
        RoutedEventHandler onClick)
    {
        var button = new Button
        {
            Style = (Style)FindResource("AccentButton"),
            Content = text
        };

        button.Click += onClick;
        return button;
    }

    private static void HoverScale(
        FrameworkElement element,
        double to)
    {
        if (element.RenderTransform is not ScaleTransform transform)
            return;

        var animation = new DoubleAnimation(
            to,
            TimeSpan.FromMilliseconds(120));

        transform.BeginAnimation(
            ScaleTransform.ScaleXProperty, animation);

        transform.BeginAnimation(
            ScaleTransform.ScaleYProperty, animation);
    }

    private void SaveAndRefresh()
    {
        _settings.Save();
    }

    private void ApplyTrackingSettings()
    {
        foreach (var tab in _tabs)
        {
            if (tab.View.CoreWebView2 is not { } core)
                continue;

            core.Profile.PreferredTrackingPreventionLevel =
                _settings.BlockThirdPartyCookies
                    ? CoreWebView2TrackingPreventionLevel.Strict
                    : CoreWebView2TrackingPreventionLevel.Balanced;
        }
    }

    private ToggleButton MakeSwitch(
        bool initial,
        Action<bool> changed)
    {
        var toggle = new ToggleButton
        {
            Style = (Style)FindResource("SwitchStyle"),
            IsChecked = initial
        };

        toggle.Click += (_, _) =>
            changed(toggle.IsChecked == true);

        return toggle;
    }

    private DockPanel MakeSettingRow(
        string title,
        string description,
        bool value,
        Action<bool> changed)
    {
        var row = new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 12)
        };

        var toggle = MakeSwitch(value, changed);
        DockPanel.SetDock(toggle, Dock.Right);

        row.Children.Add(toggle);

        var text = new StackPanel
        {
            Margin = new Thickness(0, 0, 8, 0)
        };

        text.Children.Add(new TextBlock
        {
            Text = title,
            FontWeight = FontWeights.SemiBold
        });

        text.Children.Add(Dim(description));

        row.Children.Add(text);

        return row;
    }

    // ==========================================
    // SETTINGS
    // ==========================================

    private void BuildSettings()
    {
        PanelContent.Children.Clear();

        // THEME

        PanelContent.Children.Add(Section("Appearance"));

        var themeWrap = new WrapPanel();

        var themeChips =
            new List<(ToggleButton Chip, string Name)>();

        foreach (var theme in ThemeManager.Themes)
        {
            string name = theme.Name;

            var chip = MakeChip(
                ThemeChipContent(theme),
                name == _settings.ThemeName);

            themeChips.Add((chip, name));

            chip.Click += (_, _) =>
            {
                _settings.ThemeName = name;
                SaveAndRefresh();
                ApplyTheme(true);

                foreach (var (currentChip, currentName) in themeChips)
                    currentChip.IsChecked = currentName == name;
            };

            themeWrap.Children.Add(chip);
        }

        PanelContent.Children.Add(themeWrap);

        // ACCENT

        PanelContent.Children.Add(Section("Accent color"));

        var dotWrap = new WrapPanel();
        var dots = new List<Ellipse>();

        void RefreshDots()
        {
            foreach (var dot in dots)
            {
                if ((string)dot.Tag == _settings.Accent)
                    dot.SetResourceReference(
                        Shape.StrokeProperty, "FgBrush");
                else
                    dot.Stroke = Brushes.Transparent;
            }
        }

        foreach (var hex in ThemeManager.Accents)
        {
            var dot = new Ellipse
            {
                Width = 28,
                Height = 28,
                Margin = new Thickness(0, 0, 10, 10),
                StrokeThickness = 3,
                Fill = new SolidColorBrush(ThemeManager.Parse(hex)),
                Tag = hex,
                Cursor = Cursors.Hand,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };

            dot.MouseEnter += (_, _) => HoverScale(dot, 1.18);
            dot.MouseLeave += (_, _) => HoverScale(dot, 1);

            dot.MouseLeftButtonUp += (_, _) =>
            {
                _settings.Accent = hex;
                SaveAndRefresh();
                ApplyTheme(true);
                RefreshDots();
            };

            dots.Add(dot);
            dotWrap.Children.Add(dot);
        }

        RefreshDots();
        PanelContent.Children.Add(dotWrap);

        // SEARCH ENGINE

        PanelContent.Children.Add(Section("Search engine"));

        if (_settings.SearchEngine != Startpage)
        {
            _settings.SearchEngine = Startpage;
            SaveAndRefresh();
        }

        var engineCard = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, 12)
        };

        engineCard.SetResourceReference(
            Border.BackgroundProperty, "SurfaceBrush");

        var engineStack = new StackPanel();

        engineStack.Children.Add(new TextBlock
        {
            Text = "Startpage",
            FontWeight = FontWeights.SemiBold
        });

        var engineSub = Dim("Private search engine (default)", 11);
        engineSub.Margin = new Thickness(0, 2, 0, 0);
        engineStack.Children.Add(engineSub);

        engineCard.Child = engineStack;
        PanelContent.Children.Add(engineCard);

        // HOME PAGE

        PanelContent.Children.Add(Section("Home page"));

        var homeBox = MakeBox();
        homeBox.Text = _settings.HomePage;

        PanelContent.Children.Add(homeBox);

        PanelContent.Children.Add(
            MakeAccentButton("Save home page", (_, _) =>
            {
                string value = homeBox.Text.Trim();

                if (string.IsNullOrWhiteSpace(value))
                    value = "start";

                if (value != "start")
                {
                    if (!value.Contains("://"))
                        value = "https://" + value;

                    if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                        (uri.Scheme != "http" && uri.Scheme != "https"))
                    {
                        MessageBox.Show(
                            "Please enter a valid HTTP or HTTPS address.",
                            "Invalid address",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                        return;
                    }

                    value = uri.AbsoluteUri;
                }

                _settings.HomePage = value;
                SaveAndRefresh();

                homeBox.Text = value;
            }));

        PanelContent.Children.Add(
            MakeAccentButton("Use current page", (_, _) =>
            {
                string? source =
                    _selectedTab?.View.CoreWebView2?.Source;

                if (string.IsNullOrWhiteSpace(source) ||
                    !source.StartsWith("http",
                        StringComparison.OrdinalIgnoreCase))
                    return;

                _settings.HomePage = source;
                homeBox.Text = source;
                SaveAndRefresh();
            }));

        PanelContent.Children.Add(
            MakeAccentButton("Use built-in start page", (_, _) =>
            {
                _settings.HomePage = "start";
                homeBox.Text = "start";
                SaveAndRefresh();
            }));

        // PRIVACY

        PanelContent.Children.Add(Section("Privacy"));

        PanelContent.Children.Add(MakeSettingRow(
            "Ad blocker",
            "Block known advertising and tracking resources.",
            _settings.AdBlockEnabled,
            value =>
            {
                _settings.AdBlockEnabled = value;
                SaveAndRefresh();
            }));

        PanelContent.Children.Add(MakeSettingRow(
            "Do Not Track",
            "Send the DNT request header when enabled.",
            _settings.DoNotTrack,
            value =>
            {
                _settings.DoNotTrack = value;
                SaveAndRefresh();
            }));

        PanelContent.Children.Add(MakeSettingRow(
            "Block third-party cookies",
            "Use strict tracking prevention in WebView2.",
            _settings.BlockThirdPartyCookies,
            value =>
            {
                _settings.BlockThirdPartyCookies = value;
                SaveAndRefresh();
                ApplyTrackingSettings();
            }));

        // ANIMATIONS

        PanelContent.Children.Add(Section("Animations"));

        PanelContent.Children.Add(MakeSettingRow(
            "Smooth animations",
            "Enable or disable interface transitions.",
            _settings.Animations,
            value =>
            {
                _settings.Animations = value;
                SaveAndRefresh();
            }));

        // SHORTCUTS

        PanelContent.Children.Add(Section("Shortcuts"));

        PanelContent.Children.Add(
            Dim("Sites displayed on the built-in start page."));

        foreach (var item in _settings.Shortcuts.ToList())
        {
            var row = new DockPanel
            {
                Margin = new Thickness(0, 0, 0, 8)
            };

            var remove = new Button
            {
                Style = (Style)FindResource("IconButton"),
                Content = "\uE74D",
                ToolTip = "Remove"
            };

            DockPanel.SetDock(remove, Dock.Right);

            remove.Click += (_, _) =>
            {
                _settings.Shortcuts.Remove(item);
                SaveAndRefresh();
                BuildSettings();
            };

            row.Children.Add(remove);

            row.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(item.Name)
                    ? item.Url : item.Name,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            PanelContent.Children.Add(row);
        }

        PanelContent.Children.Add(Dim("Name"));

        var nameBox = MakeBox();
        PanelContent.Children.Add(nameBox);

        PanelContent.Children.Add(Dim("Address"));

        var urlBox = MakeBox();
        PanelContent.Children.Add(urlBox);

        PanelContent.Children.Add(
            MakeAccentButton("Add shortcut", (_, _) =>
            {
                string url = urlBox.Text.Trim();

                if (url.Length == 0)
                    return;

                if (!url.Contains("://"))
                    url = "https://" + url;

                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != "http" && uri.Scheme != "https"))
                    return;

                string name = nameBox.Text.Trim();

                _settings.Shortcuts.Add(new Shortcut
                {
                    Name = name.Length > 0 ? name : uri.Host,
                    Url = uri.AbsoluteUri
                });

                SaveAndRefresh();
                BuildSettings();
            }));

        StaggerIn();
    }

    private object ThemeChipContent(AppTheme theme)
    {
        var swatch = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(4),
            Background = new SolidColorBrush(
                ThemeManager.Parse(theme.Bar)),
            BorderBrush = new SolidColorBrush(
                ThemeManager.Parse(theme.Surface)),
            Margin = new Thickness(0, 0, 8, 0)
        };

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };

        panel.Children.Add(swatch);

        panel.Children.Add(new TextBlock
        {
            Text = theme.Name,
            VerticalAlignment = VerticalAlignment.Center
        });

        return panel;
    }

    // ==========================================
    // BOOKMARKS
    // ==========================================

    private void AddBookmark(Shortcut item)
    {
        if (_settings.Bookmarks.Any(
            x => string.Equals(
                x.Url, item.Url,
                StringComparison.OrdinalIgnoreCase)))
            return;

        _settings.Bookmarks.Add(item);
        SaveAndRefresh();
    }

    private void BuildBookmarks(string? message = null)
    {
        if (_panelMode != "bookmarks")
            return;

        PanelContent.Children.Clear();

        PanelContent.Children.Add(
            MakeAccentButton("Add current page", (_, _) =>
            {
                var core = _selectedTab?.View.CoreWebView2;
                string? source = core?.Source;

                if (core == null ||
                    string.IsNullOrWhiteSpace(source) ||
                    !source.StartsWith("http",
                        StringComparison.OrdinalIgnoreCase))
                    return;

                string title = string.IsNullOrWhiteSpace(core.DocumentTitle)
                    ? source : core.DocumentTitle;

                AddBookmark(new Shortcut
                {
                    Name = title,
                    Url = source
                });

                BuildBookmarks("Page added.");
            }));

        if (!string.IsNullOrWhiteSpace(message))
            PanelContent.Children.Add(Dim(message));

        PanelContent.Children.Add(
            Section("Saved (" + _settings.Bookmarks.Count + ")"));

        if (_settings.Bookmarks.Count == 0)
            PanelContent.Children.Add(Dim("No bookmarks yet."));

        foreach (var bookmark in _settings.Bookmarks.Take(300).ToList())
        {
            var row = new DockPanel
            {
                Margin = new Thickness(0, 0, 0, 6)
            };

            var remove = new Button
            {
                Style = (Style)FindResource("IconButton"),
                Content = "\uE74D",
                ToolTip = "Remove"
            };

            DockPanel.SetDock(remove, Dock.Right);

            remove.Click += (_, _) =>
            {
                _settings.Bookmarks.Remove(bookmark);
                SaveAndRefresh();
                BuildBookmarks();
            };

            row.Children.Add(remove);

            var label = new TextBlock
            {
                Text = bookmark.Name,
                ToolTip = bookmark.Url,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            label.MouseLeftButtonUp += (_, _) =>
            {
                if (_selectedTab?.View.CoreWebView2 is { } core)
                    core.Navigate(bookmark.Url);
            };

            row.Children.Add(label);
            PanelContent.Children.Add(row);
        }

        if (_settings.Bookmarks.Count > 300)
        {
            PanelContent.Children.Add(
                Dim("\u2026and " +
                    (_settings.Bookmarks.Count - 300) +
                    " more."));
        }
    }

    // ==========================================
    // EXTENSIONS
    // ==========================================

    private async Task BuildExtensionsAsync(string? message = null)
    {
        var core = _selectedTab?.View.CoreWebView2;

        IReadOnlyList<CoreWebView2BrowserExtension> list =
            Array.Empty<CoreWebView2BrowserExtension>();

        if (core != null)
        {
            try
            {
                list = await core.Profile.GetBrowserExtensionsAsync();
            }
            catch (Exception ex)
            {
                message ??= ex.Message;
            }
        }

        if (_panelMode != "extensions")
            return;

        PanelContent.Children.Clear();

        PanelContent.Children.Add(
            Dim("Install extensions from folders containing manifest.json."));

        var chromiumLink = new Hyperlink(
            new Run("Built on Chromium \u00B7 chromium.org"));

        chromiumLink.SetResourceReference(
            TextElement.ForegroundProperty, "AccentBrush");

        chromiumLink.Click += (_, _) =>
            _ = NewTabAsync("https://www.chromium.org/Home/");

        var chromiumText = new TextBlock
        {
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 12)
        };

        chromiumText.Inlines.Add(chromiumLink);
        PanelContent.Children.Add(chromiumText);

        var install = MakeAccentButton(
            "Install unpacked extension...",
            async (_, _) =>
            {
                if (core == null)
                    return;

                var dialog = new OpenFolderDialog
                {
                    Title = "Select extension folder containing manifest.json"
                };

                if (dialog.ShowDialog(this) != true)
                    return;

                try
                {
                    var extension =
                        await core.Profile.AddBrowserExtensionAsync(
                            dialog.FolderName);

                    await BuildExtensionsAsync(
                        "Installed \"" + extension.Name + "\".");
                }
                catch (Exception ex)
                {
                    await BuildExtensionsAsync(
                        "Could not install: " + ex.Message);
                }
            });

        install.IsEnabled = core != null;
        PanelContent.Children.Add(install);

        PanelContent.Children.Add(Section("Chrome Web Store"));

        PanelContent.Children.Add(
            Dim("Paste a Chrome Web Store link or extension ID."));

        var storeBox = MakeBox();
        PanelContent.Children.Add(storeBox);

        var storeButton = MakeAccentButton(
            "Install from Web Store",
            async (_, _) =>
            {
                if (core == null)
                    return;

                var id = WebStoreInstaller.ExtractId(storeBox.Text);

                if (id == null)
                {
                    await BuildExtensionsAsync(
                        "Invalid Chrome Web Store link or ID.");
                    return;
                }

                try
                {
                    var folder =
                        await WebStoreInstaller.DownloadAndUnpackAsync(id);

                    var extension =
                        await core.Profile.AddBrowserExtensionAsync(folder);

                    await BuildExtensionsAsync(
                        "Installed \"" + extension.Name + "\".");
                }
                catch (Exception ex)
                {
                    await BuildExtensionsAsync(
                        "Could not install: " + ex.Message);
                }
            });

        storeButton.IsEnabled = core != null;
        PanelContent.Children.Add(storeButton);

        if (!string.IsNullOrWhiteSpace(message))
            PanelContent.Children.Add(Dim(message));

        PanelContent.Children.Add(Section("Installed"));

        if (list.Count == 0)
            PanelContent.Children.Add(Dim("No extensions installed yet."));

        foreach (var extension in list)
            PanelContent.Children.Add(ExtensionCard(extension));

        StaggerIn();
    }

    private Border ExtensionCard(
        CoreWebView2BrowserExtension extension)
    {
        var grid = new Grid();

        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = GridLength.Auto
        });

        var info = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center
        };

        info.Children.Add(new TextBlock
        {
            Text = extension.Name,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var id = Dim("ID: " + extension.Id, 10);
        id.TextTrimming = TextTrimming.CharacterEllipsis;
        id.TextWrapping = TextWrapping.NoWrap;
        id.Margin = new Thickness(0, 2, 0, 0);

        info.Children.Add(id);
        grid.Children.Add(info);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        Grid.SetColumn(actions, 1);

        var toggle = new ToggleButton
        {
            Style = (Style)FindResource("SwitchStyle"),
            IsChecked = extension.IsEnabled,
            Margin = new Thickness(10, 0, 4, 0)
        };

        toggle.Click += async (_, _) =>
        {
            try
            {
                await extension.EnableAsync(toggle.IsChecked == true);
            }
            catch
            {
                toggle.IsChecked = extension.IsEnabled;
            }
        };

        var remove = new Button
        {
            Style = (Style)FindResource("IconButton"),
            Content = "\uE74D",
            ToolTip = "Remove extension"
        };

        remove.Click += async (_, _) =>
        {
            string result;

            try
            {
                await extension.RemoveAsync();
                result = "Extension removed.";
            }
            catch (Exception ex)
            {
                result = "Could not remove: " + ex.Message;
            }

            await BuildExtensionsAsync(result);
        };

        actions.Children.Add(toggle);
        actions.Children.Add(remove);
        grid.Children.Add(actions);

        var card = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 10),
            Child = grid
        };

        card.SetResourceReference(
            Border.BackgroundProperty, "SurfaceBrush");

        return card;
    }
}