using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace SdCliAvaloniaAmd;

public partial class AdvancedWindow : Window
{
    private static readonly IBrush RowBg = new SolidColorBrush(Color.Parse("#141418"));
    private static readonly IBrush RowBorder = new SolidColorBrush(Color.Parse("#2B2B33"));
    private static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#777783"));
    private static readonly IBrush Accent = new SolidColorBrush(Color.Parse("#FF5A5A"));

    private static readonly HashSet<string> FolderOptions = new(StringComparer.Ordinal)
    {
        "embd-dir", "lora-model-dir", "hires-upscalers-dir", "pm-id-images-dir",
        "ref-video", "control-video"
    };

    private static readonly HashSet<string> PathOptions = new(StringComparer.Ordinal)
    {
        "model", "diffusion-model", "high-noise-diffusion-model", "uncond-diffusion-model",
        "clip_l", "clip_g", "clip_vision", "t5xxl", "llm", "tokenizer", "llm_vision",
        "vae", "audio-vae", "audio-encoder", "taesd", "tae", "control-net", "ip-adapter",
        "motion-module", "embeddings-connectors", "tensor-type-rules", "photo-maker",
        "pulid-weights", "upscale-model", "ad-model", "audio", "init-img", "end-img",
        "mask", "control-image", "ip-adapter-image", "pm-id-embed-path",
        "pulid-id-embedding", "ref-image", "ref-video-audio", "ref-audio",
        "prompt-file", "negative-prompt-file", "imat-in", "imat-out", "image"
    };

    private readonly AdvancedSettings _source;
    private readonly AdvancedSettings _edit = new();
    private readonly List<OptionRow> _rows = new();
    private bool _ready;

    public AdvancedWindow()
    {
        InitializeComponent();
        _source = new AdvancedSettings();
        _edit.CopyFrom(_source);
        _ = BuildAsync();
    }

    public AdvancedWindow(AdvancedSettings source)
    {
        InitializeComponent();
        _source = source;
        _edit.CopyFrom(source);
        _ = BuildAsync();
    }

    private Task BuildAsync()
    {
        if (_ready)
            return Task.CompletedTask;
        _ready = true;

        var groups = SdCliCatalog.All
            .Select(option => option.Group)
            .Distinct()
            .ToList();
        groups.Insert(0, "Все параметры");
        GroupBox.ItemsSource = groups;
        GroupBox.SelectedIndex = 0;

        foreach (var option in SdCliCatalog.All)
            _rows.Add(BuildRow(option));

        foreach (var row in _rows)
            OptionsPanel.Children.Add(row.Container);

        BuildPresets();

        RawBox.Text = _edit.RawArgs;
        SubtitleText.Text = $"Все {SdCliCatalog.All.Count} параметров движка с русскими подсказками. " +
                            "Значения добавляются в конец команды и переопределяют основные настройки.";

        ApplyToggle.IsChecked = _edit.Enabled;
        ApplyToggle.IsCheckedChanged += (_, _) => UpdateEditingState();
        UpdateEditingState();

        Filter();
        return Task.CompletedTask;
    }

    private OptionRow BuildRow(SdCliOption option)
    {
        var ru = SdCliRussian.For(option);
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("330,*,Auto"),
            VerticalAlignment = VerticalAlignment.Center
        };

        var title = new TextBlock
        {
            Text = "--" + option.Name,
            FontFamily = new FontFamily("monospace"),
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brushes.White,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var subtitle = new TextBlock
        {
            Text = "",
            FontSize = 9,
            Foreground = Muted
        };

        var what = new TextBlock
        {
            Text = ru.What,
            FontSize = 10,
            Foreground = Muted,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 310,
            Margin = new Thickness(0, 3, 0, 0)
        };

        var input = new TextBlock
        {
            Text = "Ввод: " + ru.Input,
            FontSize = 9,
            Foreground = new SolidColorBrush(Color.Parse("#B4B4BF")),
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 310,
            Margin = new Thickness(0, 2, 0, 0)
        };

        var left = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(title);
        if (option.Short is not null || option.Repeatable)
        {
            subtitle.Text = (option.Short is null ? "" : "-" + option.Short)
                + (option.Short is not null && option.Repeatable ? " · " : "")
                + (option.Repeatable ? "можно несколько" : "");
            left.Children.Add(subtitle);
        }
        left.Children.Add(what);
        left.Children.Add(input);

        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        var value = _edit.Get(option.Name) ?? "";
        Control editor;
        Func<string?> read;
        Action<string?> write;

        switch (option.Kind)
        {
            case SdCliOptionKind.Flag:
            {
                var check = new CheckBox
                {
                    IsChecked = value == "1",
                    Content = "включить",
                    VerticalAlignment = VerticalAlignment.Center,
                    FontSize = 11
                };
                Grid.SetColumn(check, 1);
                grid.Children.Add(check);
                editor = check;
                read = () => check.IsChecked == true ? "1" : "";
                write = next => check.IsChecked = next == "1";
                break;
            }
            case SdCliOptionKind.Enum:
            {
                var items = new List<string> { "— по умолчанию —" };
                if (option.Choices is not null)
                    items.AddRange(option.Choices);

                var combo = new ComboBox
                {
                    ItemsSource = items,
                    SelectedIndex = Math.Max(0, value.Length == 0 ? 0 : items.IndexOf(value)),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    MinWidth = 210,
                    Height = 30
                };
                Grid.SetColumn(combo, 1);
                grid.Children.Add(combo);
                editor = combo;
                read = () => combo.SelectedIndex <= 0 || option.Choices is null
                    ? ""
                    : option.Choices[combo.SelectedIndex - 1];
                write = next =>
                {
                    var idx = string.IsNullOrWhiteSpace(next) || option.Choices is null
                        ? 0
                        : option.Choices.ToList().IndexOf(next) + 1;
                    combo.SelectedIndex = idx < 0 ? 0 : idx;
                };
                break;
            }
            case SdCliOptionKind.Integer:
            case SdCliOptionKind.Float:
            case SdCliOptionKind.Text:
            default:
            {
                var text = new TextBox
                {
                    Text = value,
                    Height = option.Repeatable ? 56 : 30,
                    AcceptsReturn = option.Repeatable,
                    TextWrapping = option.Repeatable ? TextWrapping.Wrap : TextWrapping.NoWrap,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    PlaceholderText = option.Repeatable
                        ? "несколько значений — по одному в строке"
                        : "значение"
                };

                if (IsPathOption(option.Name))
                {
                    var wrap = new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                        HorizontalAlignment = HorizontalAlignment.Stretch
                    };
                    Grid.SetColumn(text, 0);
                    wrap.Children.Add(text);

                    var browse = new Button
                    {
                        Content = "…",
                        Classes = { "ghost" },
                        Width = 34,
                        Height = 30,
                        Padding = new Thickness(0),
                        Margin = new Thickness(6, 0, 0, 0),
                        Tag = text
                    };
                    ToolTip.SetTip(browse, FolderOptions.Contains(option.Name) ? "Выбрать папку" : "Выбрать файл");
                    browse.Click += Browse_Click;
                    Grid.SetColumn(browse, 1);
                    wrap.Children.Add(browse);

                    Grid.SetColumn(wrap, 1);
                    grid.Children.Add(wrap);
                }
                else
                {
                    Grid.SetColumn(text, 1);
                    grid.Children.Add(text);
                }

                editor = text;
                read = () => text.Text ?? "";
                write = next => text.Text = next ?? "";
                break;
            }
        }

        var reset = new Button
        {
            Content = "↺",
            Classes = { "ghost" },
            Width = 30,
            Height = 26,
            Padding = new Thickness(0),
            Margin = new Thickness(8, 0, 0, 0),
            FontSize = 13
        };
        ToolTip.SetTip(reset, "Сбросить параметр");
        Grid.SetColumn(reset, 2);
        grid.Children.Add(reset);

        var container = new Border
        {
            Background = RowBg,
            BorderBrush = RowBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8),
            Margin = new Thickness(0, 0, 0, 5),
            Child = grid
        };

        var row = new OptionRow(option, container, read, write, editor);
        reset.Click += (_, _) =>
        {
            row.Write(null);
            ErrorText.Text = "";
        };

        ToolTip.SetTip(container, BuildTooltip(option, ru));
        return row;
    }

    private static string BuildTooltip(SdCliOption option, SdCliDescription ru)
    {
        var text = ru.What + "\nВвод: " + ru.Input;
        if (option.Choices is { Count: > 0 })
            text += "\n\nДопустимо: " + string.Join(", ", option.Choices);
        text += "\n\nОригинал (EN): " + option.Description;
        return text;
    }

    private void BuildPresets()
    {
        AddPreset("Черновик · 8 шагов, 512×512", new Dictionary<string, string>
        {
            ["steps"] = "8",
            ["width"] = "512",
            ["height"] = "512",
            ["cfg-scale"] = "4.5"
        });

        AddPreset("Hires fix ×2", new Dictionary<string, string>
        {
            ["hires"] = "1",
            ["hires-scale"] = "2.0",
            ["hires-steps"] = "12",
            ["hires-denoising-strength"] = "0.55"
        });

        AddPreset("CPU (медленно, стабильно)", new Dictionary<string, string>
        {
            ["backend"] = "cpu"
        });

        AddPreset("Offload в RAM", new Dictionary<string, string>
        {
            ["offload-to-cpu"] = "1"
        });

        AddPreset("Tiled VAE", new Dictionary<string, string>
        {
            ["vae-tiling"] = "1"
        });
    }

    private void AddPreset(string title, Dictionary<string, string> values)
    {
        var button = new Button
        {
            Content = title,
            Classes = { "ghost" },
            FontSize = 10,
            Padding = new Thickness(10, 5),
            Margin = new Thickness(0, 0, 6, 0)
        };
        button.Click += (_, _) => ApplyPreset(title, values);
        PresetPanel.Children.Add(button);
    }

    private void ApplyPreset(string title, Dictionary<string, string> values)
    {
        // Пресет имеет смысл только когда переопределения включены.
        ApplyToggle.IsChecked = true;

        foreach (var pair in values)
        {
            var row = _rows.FirstOrDefault(item => item.Option.Name == pair.Key);
            row?.Write(pair.Value);
        }

        ErrorText.Foreground = Muted;
        ErrorText.Text = "Пресет «" + title + "» применён. Нажмите «СОХРАНИТЬ».";
    }

    private static bool IsPathOption(string name)
        => PathOptions.Contains(name) || FolderOptions.Contains(name);

    private async void Browse_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not TextBox text)
            return;

        var option = _rows.FirstOrDefault(row => row.Editor == text)?.Option;
        var isFolder = option is not null && FolderOptions.Contains(option.Name);

        try
        {
            if (isFolder)
            {
                var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = "Выберите папку",
                    AllowMultiple = false
                });
                var path = folders.FirstOrDefault()?.TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(path))
                    text.Text = path;
            }
            else
            {
                var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Выберите файл",
                    AllowMultiple = false,
                    FileTypeFilter = new[]
                    {
                        new FilePickerFileType("Все файлы") { Patterns = new[] { "*" } }
                    }
                });
                var path = files.FirstOrDefault()?.TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(path))
                    text.Text = path;
            }
        }
        catch
        {
            // Диалог выбора файла не критичен для работы окна.
        }
    }

    private void Filter_Changed(object? sender, RoutedEventArgs e)
    {
        if (!_ready)
            return;
        Filter();
    }

    private void Filter()
    {
        if (!_ready)
            return;

        var query = (SearchBox.Text ?? "").Trim().ToLowerInvariant();
        var group = GroupBox.SelectedItem as string;
        var visible = 0;

        foreach (var row in _rows)
        {
            var groupMatches = string.IsNullOrEmpty(group)
                || group == "Все параметры"
                || row.Option.Group == group;
            var searchMatches = query.Length == 0 || row.Haystack.Contains(query);
            var show = groupMatches && searchMatches;
            row.Container.IsVisible = show;
            if (show)
                visible++;
        }

        CountText.Text = visible + " из " + _rows.Count;
    }

    private void UpdateEditingState()
    {
        var enabled = ApplyToggle.IsChecked != false;
        OptionsPanel.IsEnabled = enabled;
        RawBox.IsEnabled = enabled;

        if (!_ready)
            return;

        ErrorText.Foreground = Muted;
        ErrorText.Text = enabled
            ? ""
            : "Дополнительные параметры отключены: используются только значения основной панели.";
    }

    private void Reset_Click(object? sender, RoutedEventArgs e)
    {
        _edit.Clear();
        foreach (var row in _rows)
            row.Write(null);
        RawBox.Text = "";

        // Сброс применяем сразу, чтобы значения не «застревали» в advanced.json
        // после закрытия окна кнопкой «ОТМЕНА».
        _edit.Enabled = ApplyToggle.IsChecked != false;
        _source.CopyFrom(_edit);
        _source.Save();

        ErrorText.Foreground = Muted;
        ErrorText.Text = "Все дополнительные параметры очищены и применены. " +
                         "Основная панель снова задаёт разрешение, шаги и CFG.";
        Filter();
    }

    private void Save_Click(object? sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";
        _edit.Enabled = ApplyToggle.IsChecked != false;

        foreach (var row in _rows)
        {
            var text = (row.Read() ?? "").Trim();

            if (row.Option.Kind is SdCliOptionKind.Integer or SdCliOptionKind.Float)
            {
                if (!AdvancedSettings.IsValidNumber(row.Option.Kind, text, out var error))
                {
                    ErrorText.Foreground = Accent;
                    ErrorText.Text = "--" + row.Option.Name + ": " + error;
                    row.Container.BringIntoView();
                    row.Editor.Focus();
                    return;
                }

                text = text.Replace(',', '.');
            }

            _edit.Set(row.Option.Name, text);
        }

        _edit.RawArgs = RawBox.Text ?? "";
        _source.CopyFrom(_edit);
        _source.Save();
        Close();
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e) => Close();

    private void Window_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && (e.KeyModifiers & KeyModifiers.Control) != 0)
        {
            e.Handled = true;
            Save_Click(sender, e);
        }
    }

    private sealed class OptionRow
    {
        public OptionRow(
            SdCliOption option,
            Border container,
            Func<string?> read,
            Action<string?> write,
            Control editor)
        {
            Option = option;
            Container = container;
            Read = read;
            Write = write;
            Editor = editor;
            Haystack = (option.Name + " " + option.Description + " " + option.Group
                + (option.Choices is null ? "" : " " + string.Join(" ", option.Choices)))
                .ToLowerInvariant();
        }

        public SdCliOption Option { get; }
        public Border Container { get; }
        public Func<string?> Read { get; }
        public Action<string?> Write { get; }
        public Control Editor { get; }
        public string Haystack { get; }
    }
}
