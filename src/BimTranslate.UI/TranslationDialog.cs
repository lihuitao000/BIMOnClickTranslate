using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BimTranslate.Core.Host;
using BimTranslate.Core.Models;
using BimTranslate.Core.Services;
using BimTranslate.Core.Translation;
using WpfColor = System.Windows.Media.Color;

namespace BimTranslate.UI
{
    /// <summary>
    /// 图纸一键翻译交互窗口：选择图纸、目标语言、译文颜色、字体、放置位置（右侧/下侧），
    /// 点击“一键翻译”后由 TranslationService 完成翻译与写入。
    /// </summary>
    public sealed class TranslationDialog : Window
    {
        private static readonly SolidColorBrush PrimaryBrush = Freeze("#1E3A5F");
        private static readonly SolidColorBrush AccentBrush = Freeze("#1565C0");
        private static readonly SolidColorBrush TextBrush = Freeze("#1F2937");
        private static readonly SolidColorBrush MutedBrush = Freeze("#64748B");
        private static readonly SolidColorBrush CardBorderBrush = Freeze("#D7DEE8");
        private static readonly SolidColorBrush SurfaceBrush = Freeze("#FFFFFF");
        private static readonly SolidColorBrush PageBrush = Freeze("#F4F6FA");

        private readonly ITranslationHost _host;
        private readonly ITranslationProvider _provider;
        private readonly List<CheckBox> _drawingCheckBoxes = new List<CheckBox>();
        private IReadOnlyList<DrawingInfo> _drawings = new List<DrawingInfo>();
        private readonly List<ColorOption> _colorOptions = new List<ColorOption>();

        private ComboBox _languageCombo;
        private ComboBox _fontCombo;
        private ComboBox _colorCombo;
        private RadioButton _rightRadio;
        private RadioButton _belowRadio;
        private TextBlock _previewText;
        private TextBlock _previewMeta;
        private TextBlock _statusText;
        private Button _translateButton;
        private TextColor _selectedColor;

        public TranslationDialog(ITranslationHost host, TranslationSettings initialSettings)
            : this(host, initialSettings, null)
        {
        }

        public TranslationDialog(ITranslationHost host, TranslationSettings initialSettings, ITranslationProvider provider)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _provider = provider ?? new GlossaryTranslationProvider();
            var initial = initialSettings ?? new TranslationSettings();
            _selectedColor = initial.Color;
            Report = null;

            BuildWindow(initial);
            LoadDrawings(initial);
        }

        /// <summary>翻译完成后的报告；用户取消时为 null。</summary>
        public TranslationReport Report { get; private set; }

        private static SolidColorBrush Freeze(string hex)
        {
            var brush = new SolidColorBrush((WpfColor)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        private void BuildWindow(TranslationSettings initial)
        {
            Title = "图纸一键翻译 · BIM On-Click Translate";
            Width = 760;
            Height = 760;
            MinWidth = 660;
            MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = PageBrush;
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI, Arial");
            FontSize = 13;
            Foreground = TextBrush;
            ResizeMode = ResizeMode.CanResize;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            root.Children.Add(BuildHeader());

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(20, 16, 20, 8)
            };
            var content = new StackPanel();
            content.Children.Add(BuildDrawingSection());
            content.Children.Add(BuildSettingsSection(initial));
            content.Children.Add(BuildPreviewSection());
            scroll.Content = content;
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            var footer = BuildFooter();
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            Content = root;
        }

        private UIElement BuildHeader()
        {
            var header = new Border
            {
                Background = new LinearGradientBrush(
                    (WpfColor)ColorConverter.ConvertFromString("#1E3A5F"),
                    (WpfColor)ColorConverter.ConvertFromString("#2563A6"),
                    0),
                Padding = new Thickness(24, 18, 24, 18)
            };
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = "图纸一键翻译",
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            });
            stack.Children.Add(new TextBlock
            {
                Text = "选中图纸，一键把注释与标签翻译为英语 / 法语 / 西班牙语，并自动排布在原文右侧或下侧  ·  " + _host.PlatformName,
                FontSize = 12,
                Foreground = Freeze("#DCE8F7"),
                Margin = new Thickness(0, 6, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            header.Child = stack;
            return header;
        }

        private UIElement BuildCard(string title, UIElement body, UIElement headerAction = null)
        {
            var card = new Border
            {
                Background = SurfaceBrush,
                BorderBrush = CardBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(16, 12, 16, 14),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var stack = new StackPanel();
            var titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var titleText = new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = PrimaryBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(titleText, Dock.Left);
            titleRow.Children.Add(titleText);
            if (headerAction != null)
            {
                titleRow.Children.Add(headerAction);
            }

            stack.Children.Add(titleRow);
            stack.Children.Add(body);
            card.Child = stack;
            return card;
        }

        private UIElement BuildDrawingSection()
        {
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            actions.Children.Add(CreateLinkButton("全选", (s, e) => SetAllDrawings(true)));
            actions.Children.Add(CreateLinkButton("全不选", (s, e) => SetAllDrawings(false)));

            _drawings = _host.GetDrawings() ?? new List<DrawingInfo>();
            var list = new StackPanel();
            if (_drawings.Count == 0)
            {
                list.Children.Add(new TextBlock
                {
                    Text = "当前文档中没有可翻译的图纸或视图。",
                    Foreground = MutedBrush,
                    FontSize = 12
                });
            }
            else
            {
                foreach (var drawing in _drawings)
                {
                    var checkBox = new CheckBox
                    {
                        Content = drawing.DisplayName,
                        Tag = drawing.Id,
                        Margin = new Thickness(0, 3, 0, 3),
                        VerticalContentAlignment = VerticalAlignment.Center,
                        ToolTip = string.IsNullOrEmpty(drawing.Kind) ? drawing.Name : drawing.Kind + "：" + drawing.Name
                    };
                    _drawingCheckBoxes.Add(checkBox);
                    list.Children.Add(checkBox);
                }
            }

            var scroll = new ScrollViewer
            {
                MaxHeight = 150,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = list
            };
            return BuildCard("1. 选择图纸 / 视图", scroll, actions);
        }

        private Button CreateLinkButton(string text, RoutedEventHandler handler)
        {
            var button = new Button
            {
                Content = text,
                Margin = new Thickness(6, 0, 0, 0),
                Padding = new Thickness(8, 2, 8, 2),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = AccentBrush,
                Cursor = Cursors.Hand,
                FontSize = 12
            };
            button.Click += handler;
            return button;
        }

        private UIElement BuildSettingsSection(TranslationSettings initial)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var row = 0;

            // 目标语言
            AddRowLabel(grid, row, "目标语言");
            _languageCombo = new ComboBox
            {
                Width = 260,
                HorizontalAlignment = HorizontalAlignment.Left,
                DisplayMemberPath = "Label"
            };
            foreach (var language in new[] { TargetLanguage.English, TargetLanguage.French, TargetLanguage.Spanish })
            {
                _languageCombo.Items.Add(new LanguageOption(language));
            }
            _languageCombo.SelectedIndex = (int)initial.Language;
            _languageCombo.SelectionChanged += (s, e) => UpdatePreview();
            AddRowControl(grid, row, _languageCombo);
            row++;

            // 放置位置
            AddRowLabel(grid, row, "放置位置");
            var placementPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _rightRadio = new RadioButton
            {
                Content = "右侧（Right）",
                GroupName = "Placement",
                Margin = new Thickness(0, 0, 24, 0),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _belowRadio = new RadioButton
            {
                Content = "下侧（Below）",
                GroupName = "Placement",
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _rightRadio.IsChecked = initial.Placement == TranslationPlacement.Right;
            _belowRadio.IsChecked = initial.Placement == TranslationPlacement.Below;
            _rightRadio.Checked += (s, e) => UpdatePreview();
            _belowRadio.Checked += (s, e) => UpdatePreview();
            placementPanel.Children.Add(_rightRadio);
            placementPanel.Children.Add(_belowRadio);
            AddRowControl(grid, row, placementPanel);
            row++;

            // 字体
            AddRowLabel(grid, row, "字体");
            _fontCombo = new ComboBox
            {
                Width = 260,
                HorizontalAlignment = HorizontalAlignment.Left,
                IsEditable = true,
                IsTextSearchEnabled = false
            };
            var fonts = new List<string>();
            var available = _host.GetAvailableFonts();
            if (available != null)
            {
                foreach (var font in available)
                {
                    if (!string.IsNullOrWhiteSpace(font) && !fonts.Contains(font, StringComparer.OrdinalIgnoreCase))
                    {
                        fonts.Add(font.Trim());
                    }
                }
            }
            if (!fonts.Any(f => string.Equals(f, "Arial", StringComparison.OrdinalIgnoreCase)))
            {
                fonts.Insert(0, "Arial");
            }
            foreach (var font in fonts)
            {
                _fontCombo.Items.Add(font);
            }
            _fontCombo.Text = string.IsNullOrWhiteSpace(initial.FontName) ? "Arial" : initial.FontName;
            _fontCombo.SelectionChanged += (s, e) => UpdatePreview();
            _fontCombo.DropDownClosed += (s, e) => UpdatePreview();
            _fontCombo.LostFocus += (s, e) => UpdatePreview();
            AddRowControl(grid, row, _fontCombo);
            row++;

            // 颜色
            AddRowLabel(grid, row, "译文颜色");
            var colorPanel = new StackPanel { Orientation = Orientation.Horizontal };
            _colorCombo = new ComboBox
            {
                Width = 210,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            foreach (var preset in ColorPreset.Defaults)
            {
                AddColorOption(preset.Name, preset.Color);
            }
            if (!_colorOptions.Any(o => o.Color.Equals(_selectedColor)))
            {
                AddColorOption("当前颜色", _selectedColor);
            }
            _colorCombo.SelectionChanged += OnColorSelectionChanged;
            SelectColorOption(_selectedColor);

            var customButton = new Button
            {
                Content = "自定义颜色…",
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(10, 3, 10, 3),
                Cursor = Cursors.Hand
            };
            customButton.Click += (s, e) => PickCustomColor();
            colorPanel.Children.Add(_colorCombo);
            colorPanel.Children.Add(customButton);
            AddRowControl(grid, row, colorPanel);
            row++;

            // 说明
            var hint = new TextBlock
            {
                Text = "译文以新建文字的方式自动放置在原文旁，不修改原文内容和样式。",
                Foreground = MutedBrush,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0)
            };
            Grid.SetColumn(hint, 1);
            Grid.SetRow(hint, row);
            grid.Children.Add(hint);

            UpdatePreview();
            return BuildCard("2. 翻译设置", grid);
        }

        private void AddColorOption(string name, TextColor color)
        {
            var option = new ColorOption(name, color);
            _colorOptions.Add(option);
            var item = new ComboBoxItem
            {
                Tag = option,
                Content = BuildColorItemContent(option)
            };
            _colorCombo.Items.Add(item);
        }

        private static UIElement BuildColorItemContent(ColorOption option)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            panel.Children.Add(new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(3),
                Background = option.Brush,
                BorderBrush = CardBorderBrush,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 8, 0)
            });
            panel.Children.Add(new TextBlock
            {
                Text = option.Label,
                VerticalAlignment = VerticalAlignment.Center
            });
            return panel;
        }

        private void OnColorSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var item = _colorCombo.SelectedItem as ComboBoxItem;
            var option = item == null ? null : item.Tag as ColorOption;
            if (option != null)
            {
                _selectedColor = option.Color;
                UpdatePreview();
            }
        }

        private void SelectColorOption(TextColor color)
        {
            for (var i = 0; i < _colorCombo.Items.Count; i++)
            {
                var item = (ComboBoxItem)_colorCombo.Items[i];
                var option = (ColorOption)item.Tag;
                if (option.Color.Equals(color))
                {
                    _colorCombo.SelectedIndex = i;
                    return;
                }
            }
        }

        private void PickCustomColor()
        {
            var picker = new ColorPickerWindow(_selectedColor) { Owner = this };
            if (picker.ShowDialog() != true)
            {
                return;
            }

            var chosen = picker.SelectedColor;
            var existing = _colorOptions.FirstOrDefault(o => o.Color.Equals(chosen));
            if (existing == null)
            {
                var option = new ColorOption("自定义", chosen);
                var item = new ComboBoxItem
                {
                    Tag = option,
                    Content = BuildColorItemContent(option)
                };
                _colorOptions.Add(option);
                _colorCombo.Items.Add(item);
                _colorCombo.SelectedItem = item;
            }
            else
            {
                SelectColorOption(chosen);
            }
        }

        private UIElement BuildPreviewSection()
        {
            var panel = new StackPanel();
            var previewBox = new Border
            {
                Background = Brushes.White,
                BorderBrush = CardBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(14, 10, 14, 10)
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new TextBlock
            {
                Text = "译文预览：",
                Foreground = MutedBrush,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            });
            _previewText = new TextBlock
            {
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(_previewText);
            previewBox.Child = row;

            _previewMeta = new TextBlock
            {
                Foreground = MutedBrush,
                FontSize = 12,
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            panel.Children.Add(previewBox);
            panel.Children.Add(_previewMeta);
            return BuildCard("3. 效果预览", panel);
        }

        private UIElement BuildFooter()
        {
            var footer = new Border
            {
                Background = SurfaceBrush,
                BorderBrush = CardBorderBrush,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(20, 12, 20, 14)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _statusText = new TextBlock
            {
                Text = "请勾选图纸并设置译文样式，然后点击“一键翻译”。",
                Foreground = MutedBrush,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            Grid.SetColumn(_statusText, 0);
            grid.Children.Add(_statusText);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var cancel = new Button
            {
                Content = "取消",
                Padding = new Thickness(18, 7, 18, 7),
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = Cursors.Hand,
                IsCancel = true
            };
            _translateButton = new Button
            {
                Content = "一键翻译",
                Padding = new Thickness(24, 7, 24, 7),
                Cursor = Cursors.Hand,
                IsDefault = true,
                FontWeight = FontWeights.SemiBold
            };
            ApplyAccentButtonStyle(_translateButton);
            _translateButton.Click += OnTranslateClicked;

            buttons.Children.Add(cancel);
            buttons.Children.Add(_translateButton);
            Grid.SetColumn(buttons, 1);
            grid.Children.Add(buttons);

            footer.Child = grid;
            return footer;
        }

        private static void ApplyAccentButtonStyle(Button button)
        {
            button.Background = AccentBrush;
            button.Foreground = Brushes.White;
            button.BorderThickness = new Thickness(0);

            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);

            var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Button.BackgroundProperty, Freeze("#0D47A1")));
            template.Triggers.Add(hoverTrigger);
            var disabledTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabledTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55));
            template.Triggers.Add(disabledTrigger);
            button.Template = template;
        }

        private static void AddRowLabel(Grid grid, int row, string text)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = new TextBlock
            {
                Text = text,
                Foreground = TextBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 6, 8, 6)
            };
            Grid.SetColumn(label, 0);
            Grid.SetRow(label, row);
            grid.Children.Add(label);
        }

        private static void AddRowControl(Grid grid, int row, UIElement control)
        {
            if (control is FrameworkElement element)
            {
                element.Margin = new Thickness(0, 5, 0, 5);
            }
            Grid.SetColumn(control, 1);
            Grid.SetRow(control, row);
            grid.Children.Add(control);
        }

        private void LoadDrawings(TranslationSettings initial)
        {
            var defaults = new HashSet<string>(_host.GetDefaultDrawingIds() ?? new string[0], StringComparer.Ordinal);
            if (_drawingCheckBoxes.Count == 0)
            {
                return;
            }

            if (defaults.Count > 0)
            {
                foreach (var checkBox in _drawingCheckBoxes)
                {
                    checkBox.IsChecked = defaults.Contains((string)checkBox.Tag);
                }

                // 默认标识未命中列表时回退为全选，避免用户打开后无可操作项。
                if (!_drawingCheckBoxes.Any(c => c.IsChecked == true))
                {
                    SetAllDrawings(true);
                }
            }
            else
            {
                // 没有默认选中项时：优先选中当前激活图纸，否则全选。
                var activeChecked = false;
                foreach (var drawing in _drawings.Where(d => d.IsActive))
                {
                    foreach (var checkBox in _drawingCheckBoxes)
                    {
                        if ((string)checkBox.Tag == drawing.Id)
                        {
                            checkBox.IsChecked = true;
                            activeChecked = true;
                        }
                    }
                }

                if (!activeChecked)
                {
                    SetAllDrawings(true);
                }
            }
        }

        private void SetAllDrawings(bool selected)
        {
            foreach (var checkBox in _drawingCheckBoxes)
            {
                checkBox.IsChecked = selected;
            }
        }

        private TargetLanguage GetSelectedLanguage()
        {
            var option = _languageCombo.SelectedItem as LanguageOption;
            return option == null ? TargetLanguage.English : option.Value;
        }

        private TranslationPlacement GetSelectedPlacement()
        {
            return _belowRadio.IsChecked == true ? TranslationPlacement.Below : TranslationPlacement.Right;
        }

        private TranslationSettings CaptureSettings()
        {
            return new TranslationSettings
            {
                Language = GetSelectedLanguage(),
                Placement = GetSelectedPlacement(),
                Color = _selectedColor,
                FontName = (_fontCombo.Text ?? string.Empty).Trim(),
                FontHeightMillimeters = 3.5,
                GapRatio = 0.35
            };
        }

        private void UpdatePreview()
        {
            if (_previewText == null || _previewMeta == null || _languageCombo == null || _fontCombo == null)
            {
                return;
            }

            var language = GetSelectedLanguage();
            var placement = GetSelectedPlacement();
            _previewText.Text = language.GetPreviewWord();
            _previewText.Foreground = new SolidColorBrush(WpfColor.FromRgb(_selectedColor.R, _selectedColor.G, _selectedColor.B));
            try
            {
                var fontName = string.IsNullOrWhiteSpace(_fontCombo.Text) ? "Arial" : _fontCombo.Text.Trim();
                _previewText.FontFamily = new FontFamily(fontName);
            }
            catch (Exception)
            {
                _previewText.FontFamily = new FontFamily("Arial");
            }

            _previewMeta.Text = "语言：" + language.GetChineseName() + "（" + language.GetNativeName() + "）　·　位置："
                                + (placement == TranslationPlacement.Right ? "原文右侧" : "原文下侧")
                                + "　·　颜色：" + _selectedColor.Hex;
        }

        private void OnTranslateClicked(object sender, RoutedEventArgs e)
        {
            var selectedIds = new List<string>();
            foreach (var checkBox in _drawingCheckBoxes)
            {
                if (checkBox.IsChecked == true)
                {
                    selectedIds.Add((string)checkBox.Tag);
                }
            }

            if (selectedIds.Count == 0)
            {
                _statusText.Text = "请至少勾选一张图纸或一个视图。";
                MessageBox.Show(this, "请至少勾选一张图纸或一个视图。", "图纸一键翻译", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var settings = CaptureSettings();
            if (string.IsNullOrWhiteSpace(settings.FontName))
            {
                _statusText.Text = "请选择或输入译文使用的字体。";
                MessageBox.Show(this, "请选择或输入译文使用的字体。", "图纸一键翻译", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var previousCursor = Mouse.OverrideCursor;
            Mouse.OverrideCursor = Cursors.Wait;
            _translateButton.IsEnabled = false;
            _statusText.Text = "正在翻译并写入图纸，请稍候…";
            UpdateLayout();

            try
            {
                var report = new TranslationService(_provider).Execute(_host, selectedIds, settings);
                Report = report;
                var summary = report.BuildSummary(_host.PlatformName, settings.Language, settings.Placement);
                _statusText.Text = "处理完成：新增译文 " + report.TranslationsCreated + " 条。";
                var icon = report.TranslationsCreated > 0 && report.FailedCount == 0
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning;
                MessageBox.Show(this, summary, "图纸一键翻译", MessageBoxButton.OK, icon);
                DialogResult = true;
            }
            catch (Exception ex)
            {
                _statusText.Text = "翻译失败：" + ex.Message;
                MessageBox.Show(this, "翻译失败：" + ex.Message, "图纸一键翻译", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                Mouse.OverrideCursor = previousCursor;
                if (_translateButton != null)
                {
                    _translateButton.IsEnabled = true;
                }
            }
        }

        private sealed class LanguageOption
        {
            public LanguageOption(TargetLanguage value)
            {
                Value = value;
            }

            public TargetLanguage Value { get; }

            public string Label
            {
                get { return Value.GetNativeName() + "（" + Value.GetChineseName() + "）"; }
            }
        }

        private sealed class ColorOption
        {
            public ColorOption(string name, TextColor color)
            {
                Name = name;
                Color = color;
                Brush = new SolidColorBrush(WpfColor.FromRgb(color.R, color.G, color.B));
                Brush.Freeze();
            }

            public string Name { get; }
            public TextColor Color { get; }
            public SolidColorBrush Brush { get; }

            public string Label
            {
                get { return Name + "  " + Color.Hex; }
            }
        }
    }
}