using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BimTranslate.Core.Models;

namespace BimTranslate.UI
{
    /// <summary>纯 WPF 自定义颜色选择窗口（RGB 滑块 + 十六进制输入），不依赖 WinForms。</summary>
    public sealed class ColorPickerWindow : Window
    {
        private readonly Slider _redSlider;
        private readonly Slider _greenSlider;
        private readonly Slider _blueSlider;
        private readonly TextBox _redBox;
        private readonly TextBox _greenBox;
        private readonly TextBox _blueBox;
        private readonly TextBox _hexBox;
        private readonly Border _preview;
        private readonly TextBlock _hexLabel;
        private bool _syncing;

        public ColorPickerWindow(TextColor initial)
        {
            SelectedColor = initial;
            Title = "自定义译文颜色";
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xFA));
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI, Arial");
            FontSize = 13;

            var root = new StackPanel { Margin = new Thickness(20, 16, 20, 16), Width = 360 };

            root.Children.Add(new TextBlock
            {
                Text = "拖动滑块或输入 0–255 的 RGB 数值，右侧实时预览。",
                Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 12),
                TextWrapping = TextWrapping.Wrap
            });

            _redSlider = CreateSlider();
            _greenSlider = CreateSlider();
            _blueSlider = CreateSlider();
            _redBox = CreateNumberBox();
            _greenBox = CreateNumberBox();
            _blueBox = CreateNumberBox();

            root.Children.Add(CreateRow("红色", _redSlider, _redBox));
            root.Children.Add(CreateRow("绿色", _greenSlider, _greenBox));
            root.Children.Add(CreateRow("蓝色", _blueSlider, _blueBox));

            var hexRow = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            var hexLabelText = new TextBlock
            {
                Text = "颜色值",
                Width = 52,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromRgb(0x1F, 0x29, 0x37))
            };
            DockPanel.SetDock(hexLabelText, Dock.Left);
            hexRow.Children.Add(hexLabelText);
            _hexBox = new TextBox
            {
                Width = 110,
                Height = 26,
                VerticalContentAlignment = VerticalAlignment.Center,
                Text = initial.Hex
            };
            DockPanel.SetDock(_hexBox, Dock.Right);
            hexRow.Children.Add(_hexBox);
            root.Children.Add(hexRow);

            var previewRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 14, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            previewRow.Children.Add(new TextBlock
            {
                Text = "预览",
                Width = 52,
                VerticalAlignment = VerticalAlignment.Center
            });
            _preview = new Border
            {
                Width = 190,
                Height = 44,
                CornerRadius = new CornerRadius(4),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xD7, 0xDE, 0xE8)),
                BorderThickness = new Thickness(1)
            };
            previewRow.Children.Add(_preview);
            _hexLabel = new TextBlock
            {
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x1F, 0x29, 0x37))
            };
            previewRow.Children.Add(_hexLabel);
            root.Children.Add(previewRow);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0)
            };
            var cancel = new Button
            {
                Content = "取消",
                Width = 78,
                Height = 30,
                Margin = new Thickness(0, 0, 10, 0),
                IsCancel = true
            };
            var ok = new Button
            {
                Content = "确定",
                Width = 78,
                Height = 30,
                IsDefault = true,
                Background = new SolidColorBrush(Color.FromRgb(0x15, 0x65, 0xC0)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0)
            };
            ok.Click += OnOkClicked;
            buttons.Children.Add(cancel);
            buttons.Children.Add(ok);
            root.Children.Add(buttons);

            Content = root;

            _redSlider.Value = initial.R;
            _greenSlider.Value = initial.G;
            _blueSlider.Value = initial.B;
            _redBox.Text = initial.R.ToString(CultureInfo.InvariantCulture);
            _greenBox.Text = initial.G.ToString(CultureInfo.InvariantCulture);
            _blueBox.Text = initial.B.ToString(CultureInfo.InvariantCulture);
            _hexBox.Text = initial.Hex;

            _redSlider.ValueChanged += OnSliderChanged;
            _greenSlider.ValueChanged += OnSliderChanged;
            _blueSlider.ValueChanged += OnSliderChanged;
            _redBox.LostFocus += OnBoxChanged;
            _greenBox.LostFocus += OnBoxChanged;
            _blueBox.LostFocus += OnBoxChanged;
            _redBox.KeyDown += OnBoxKeyDown;
            _greenBox.KeyDown += OnBoxKeyDown;
            _blueBox.KeyDown += OnBoxKeyDown;
            _hexBox.LostFocus += OnHexChanged;
            _hexBox.KeyDown += OnHexKeyDown;

            UpdatePreview();
        }

        public TextColor SelectedColor { get; private set; }

        private static Slider CreateSlider()
        {
            return new Slider
            {
                Minimum = 0,
                Maximum = 255,
                Width = 220,
                VerticalAlignment = VerticalAlignment.Center,
                SmallChange = 1,
                LargeChange = 10,
                IsSnapToTickEnabled = true,
                TickFrequency = 1
            };
        }

        private static TextBox CreateNumberBox()
        {
            return new TextBox
            {
                Width = 50,
                Height = 26,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                MaxLength = 3
            };
        }

        private static UIElement CreateRow(string label, Slider slider, TextBox box)
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 5, 0, 5),
                VerticalAlignment = VerticalAlignment.Center
            };
            panel.Children.Add(new TextBlock
            {
                Text = label,
                Width = 52,
                VerticalAlignment = VerticalAlignment.Center
            });
            panel.Children.Add(slider);
            panel.Children.Add(box);
            return panel;
        }

        private void OnSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_syncing)
            {
                return;
            }

            _syncing = true;
            try
            {
                var r = (byte)Math.Round(_redSlider.Value);
                var g = (byte)Math.Round(_greenSlider.Value);
                var b = (byte)Math.Round(_blueSlider.Value);
                _redBox.Text = r.ToString(CultureInfo.InvariantCulture);
                _greenBox.Text = g.ToString(CultureInfo.InvariantCulture);
                _blueBox.Text = b.ToString(CultureInfo.InvariantCulture);
                _hexBox.Text = new TextColor(r, g, b).Hex;
                UpdatePreview();
            }
            finally
            {
                _syncing = false;
            }
        }

        private void OnBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                OnBoxChanged(sender, e);
                e.Handled = true;
            }
        }

        private void OnBoxChanged(object sender, RoutedEventArgs e)
        {
            if (_syncing)
            {
                return;
            }

            int r;
            int g;
            int b;
            if (!TryParseByte(_redBox.Text, out r) || !TryParseByte(_greenBox.Text, out g) || !TryParseByte(_blueBox.Text, out b))
            {
                return;
            }

            _syncing = true;
            try
            {
                _redSlider.Value = r;
                _greenSlider.Value = g;
                _blueSlider.Value = b;
                _hexBox.Text = new TextColor((byte)r, (byte)g, (byte)b).Hex;
                UpdatePreview();
            }
            finally
            {
                _syncing = false;
            }
        }

        private void OnHexKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                OnHexChanged(sender, e);
                e.Handled = true;
            }
        }

        private void OnHexChanged(object sender, RoutedEventArgs e)
        {
            if (_syncing)
            {
                return;
            }

            try
            {
                var color = TextColor.Parse(_hexBox.Text);
                _syncing = true;
                _redSlider.Value = color.R;
                _greenSlider.Value = color.G;
                _blueSlider.Value = color.B;
                _redBox.Text = color.R.ToString(CultureInfo.InvariantCulture);
                _greenBox.Text = color.G.ToString(CultureInfo.InvariantCulture);
                _blueBox.Text = color.B.ToString(CultureInfo.InvariantCulture);
                _hexBox.Text = color.Hex;
                _syncing = false;
                UpdatePreview();
            }
            catch (FormatException)
            {
                _syncing = false;
                UpdatePreview();
            }
        }

        private static bool TryParseByte(string text, out int value)
        {
            return int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                   && value >= 0 && value <= 255;
        }

        private void UpdatePreview()
        {
            var color = new TextColor(
                (byte)Math.Round(_redSlider.Value),
                (byte)Math.Round(_greenSlider.Value),
                (byte)Math.Round(_blueSlider.Value));
            _preview.Background = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
            _hexLabel.Text = color.Hex;
            SelectedColor = color;
        }

        private void OnOkClicked(object sender, RoutedEventArgs e)
        {
            int r;
            int g;
            int b;
            if (TryParseByte(_redBox.Text, out r) && TryParseByte(_greenBox.Text, out g) && TryParseByte(_blueBox.Text, out b))
            {
                SelectedColor = new TextColor((byte)r, (byte)g, (byte)b);
            }
            else
            {
                SelectedColor = new TextColor(
                    (byte)Math.Round(_redSlider.Value),
                    (byte)Math.Round(_greenSlider.Value),
                    (byte)Math.Round(_blueSlider.Value));
            }

            DialogResult = true;
        }
    }
}