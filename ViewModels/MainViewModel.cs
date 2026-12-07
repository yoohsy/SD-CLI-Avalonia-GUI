using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace SdCliAvaloniaAmd.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private static readonly Regex AnsiRegex = new(@"\x1B\[[0-9;?]*[A-Za-z]", RegexOptions.Compiled);
    private static readonly Regex ProgressRegex = new(
        @"\|\s*(\d+)/(\d+)\s*-\s*([^|]*?(?:s/it|it/s)[^|]*)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly string[] ClothingWords =
    {
        "jacket", "coat", "hoodie", "shirt", "t-shirt", "tshirt", "dress", "skirt",
        "pants", "jeans", "shorts", "armor", "uniform", "suit", "sweater", "cardigan",
        "vest", "robe", "cloak", "kimono", "bikini", "swimsuit", "leggings", "tights",
        "socks", "stockings", "boots", "shoes", "sneakers", "footwear",
        "gloves", "hat", "cap", "hood", "headwear", "scarf", "belt", "pockets",
        "top", "trousers",
        "clothes", "clothing", "outfit", "apparel", "garments", "costumes",
        "куртк", "пальто", "рубашк", "футболк", "плать", "юбк", "штан", "джинс",
        "шорт", "брон", "костюм", "свитер", "жилет", "плащ", "блузк", "обув",
        "сапог", "перчат", "шляп", "кепк", "шарф", "ремень", "одежд"
    };

    private static readonly string[] EmotionWords =
    {
        "smil", "happy", "sad", "angry", "surpris", "shock", "blush", "cry", "tears",
        "neutral", "emotion", "grin", "smirk", "frown", "open mouth", "closed eyes",
        "laugh", "serious",
        "удивл", "улыб", "груст", "счаст", "смущ", "слез", "нейтрал", "эмоц"
    };

    // Эти теги убираем из позитивного промпта при надевании одежды,
    // иначе «fully naked» и «Black T-shirt» тянут картинку в разные стороны.
    private static readonly string[] NudityWords =
    {
        "nude", "naked", "nudity", "topless", "bottomless", "bare",
        "no clothes", "without clothes", "undressed",
        "nipple", "vagina", "pussy", "genital", "areola",
        "boob", "breast", "nsfw", "explicit",
        "голая", "голый", "голое", "голые", "обнаж", "без одежд", "раздет"
    };

    private readonly EngineRunner _engine = new();
    private readonly AdvancedSettings _advanced;
    private readonly ObservableCollection<string> _logLines = new();
    private readonly ObservableCollection<GenerationItem> _history = new();

    private CancellationTokenSource? _cancellation;
    private GenerationMode _mode = GenerationMode.Photo;
    private bool _isModeSelectionVisible = true;
    private string _modelPath = "";
    private string _loraPath = "";
    private string _vaePath = "";
    private string _outputDirectory = "";
    private string _prompt = "";
    private string _negativePrompt = "";
    private string _pose = "";
    private double _steps = 24;
    private double _cfg = 5.0;
    private double _width = 1024;
    private double _height = 1024;
    private double _seed = 42;
    private double _loraWeight = 0.65;
    private string _initImagePath = "";
    private double _initImageStrength = 0.75;
    private string _maskPath = "";
    private string _outfitPrompt = "casual clothes, t-shirt, jeans";
    private string _emotionPrompt = "smiling, happy";
    private bool _useLora;
    private bool _randomSeed;
    private bool _isGenerating;
    private string _status = "Готов к работе";
    private string _lastLog = "Ожидание команды...";
    private double _progressPercent;
    private string _progressText = "";
    private Bitmap? _previewImage;

    private string _videoModelPath = "";
    private string _videoTextEncoderPath = "";
    private string _videoVaePath = "";
    private string _videoInitImagePath = "";
    private string _videoEndImagePath = "";
    private string _videoClipVisionPath = "";
    private string _videoOutputDirectory = "";
    private string _videoPrompt = "";
    private string _videoNegativePrompt = "";
    private double _videoSteps = 24;
    private double _videoCfg = 5.0;
    private double _videoWidth = 768;
    private double _videoHeight = 768;
    private double _videoFrames = 49;
    private double _videoFps = 24;
    private double _videoSeed = 42;
    private bool _videoRandomSeed;

    public MainViewModel()
    {
        var settings = SettingsService.Load();
        _advanced = AdvancedSettings.Load();
        _mode = settings.Mode;
        _modelPath = settings.ModelPath;
        _loraPath = settings.LoraPath;
        _vaePath = settings.VaePath;
        _outputDirectory = settings.OutputDirectory;
        _prompt = settings.Prompt;
        _negativePrompt = settings.NegativePrompt;
        _pose = settings.Pose;
        _steps = settings.Steps;
        _cfg = settings.Cfg;
        _width = settings.Width;
        _height = settings.Height;
        _seed = settings.Seed;
        _loraWeight = settings.LoraWeight;
        _initImagePath = settings.InitImagePath;
        _initImageStrength = Math.Clamp(settings.InitImageStrength, 0.05, 1.0);
        _maskPath = settings.MaskPath;
        _outfitPrompt = settings.OutfitPrompt;
        _emotionPrompt = settings.EmotionPrompt;
        _useLora = settings.UseLora;
        _randomSeed = settings.RandomSeed;
        _videoModelPath = settings.VideoModelPath;
        _videoTextEncoderPath = settings.VideoTextEncoderPath;
        _videoVaePath = settings.VideoVaePath;
        _videoInitImagePath = settings.VideoInitImagePath;
        _videoEndImagePath = settings.VideoEndImagePath;
        _videoClipVisionPath = settings.VideoClipVisionPath;
        _videoOutputDirectory = settings.VideoOutputDirectory;
        _videoPrompt = settings.VideoPrompt;
        _videoNegativePrompt = settings.VideoNegativePrompt;
        _videoSteps = settings.VideoSteps;
        _videoCfg = settings.VideoCfg;
        _videoWidth = settings.VideoWidth;
        _videoHeight = settings.VideoHeight;
        _videoFrames = settings.VideoFrames;
        _videoFps = settings.VideoFps;
        _videoSeed = settings.VideoSeed;
        _videoRandomSeed = settings.VideoRandomSeed;

        SelectPhotoModeCommand = new RelayCommand(() => SelectMode(GenerationMode.Photo), () => !IsGenerating);
        SelectVideoModeCommand = new RelayCommand(() => SelectMode(GenerationMode.Video), () => !IsGenerating);
        ContinueCommand = new RelayCommand(() => SelectMode(Mode), () => !IsGenerating);
        BrowseModelCommand = new RelayCommand(() => _ = BrowseModelAsync());
        BrowseLoraCommand = new RelayCommand(() => _ = BrowseLoraAsync());
        BrowseVaeCommand = new RelayCommand(() => _ = BrowseVaeAsync());
        ClearVaeCommand = new RelayCommand(ClearVae, () => !string.IsNullOrWhiteSpace(VaePath));
        BrowseInitImageCommand = new RelayCommand(() => _ = BrowseInitImageAsync());
        ClearInitImageCommand = new RelayCommand(ClearInitImage, () => !string.IsNullOrWhiteSpace(InitImagePath));
        BrowseMaskCommand = new RelayCommand(() => _ = BrowseMaskAsync());
        ClearMaskCommand = new RelayCommand(ClearMask, () => !string.IsNullOrWhiteSpace(MaskPath));
        CreateBodyMaskCommand = new RelayCommand(() => CreateMask(face: false));
        CreateFaceMaskCommand = new RelayCommand(() => CreateMask(face: true));
        ApplyOutfitPresetCommand = new RelayCommand(ApplyOutfitPreset);
        ApplyEmotionPresetCommand = new RelayCommand(ApplyEmotionPreset);
        BrowseOutputCommand = new RelayCommand(() => _ = BrowseOutputAsync());
        BrowseVideoModelCommand = new RelayCommand(() => _ = BrowseVideoModelAsync());
        BrowseVideoEncoderCommand = new RelayCommand(() => _ = BrowseVideoEncoderAsync());
        BrowseVideoVaeCommand = new RelayCommand(() => _ = BrowseVideoVaeAsync());
        BrowseVideoInitImageCommand = new RelayCommand(() => _ = BrowseVideoInitImageAsync());
        BrowseVideoEndImageCommand = new RelayCommand(() => _ = BrowseVideoEndImageAsync());
        BrowseVideoClipVisionCommand = new RelayCommand(() => _ = BrowseVideoClipVisionAsync());
        BrowseVideoOutputCommand = new RelayCommand(() => _ = BrowseVideoOutputAsync());
        OpenVideoOutputCommand = new RelayCommand(OpenVideoOutput);
        GenerateCommand = new RelayCommand(() => _ = GenerateAsync(), () => CanGenerate);
        GenerateVideoCommand = new RelayCommand(() => _ = GenerateVideoAsync(), () => CanGenerateVideo);
        CancelCommand = new RelayCommand(Cancel, () => IsGenerating);
        OpenOutputCommand = new RelayCommand(OpenOutput);
        OpenHistoryCommand = new RelayCommand<GenerationItem>(OpenHistory);
        RemoveHistoryCommand = new RelayCommand<GenerationItem>(RemoveHistory);
        ClearLogCommand = new RelayCommand(() =>
        {
            _logLines.Clear();
            _lastLog = "Лог очищен";
            OnPropertyChanged(nameof(LastLog));
        });

        foreach (var path in SettingsService.LoadHistory())
            _history.Add(CreateHistoryItem(path));

        if (!_engine.EngineExists)
        {
            _status = "Не найден engine/sd-cli";
            AppendLog("Положите sd-cli и библиотеки в папку engine рядом с программой.");
        }
        else
        {
            AppendLog("Движок готов: " + _engine.EnginePath);
        }

        if (_advanced.Enabled && !_advanced.IsEmpty)
        {
            AppendLog("Внимание: активны дополнительные параметры и переопределяют основную панель.");
            AppendLog("Доп. параметры: " + _advanced.Describe());
        }

        // При запуске подчищаем накопившиеся маски прошлых запусков.
        CleanupOldMasks(MaskPath);
    }

    public ObservableCollection<string> LogLines => _logLines;
    public ObservableCollection<GenerationItem> History => _history;
    public AdvancedSettings Advanced => _advanced;

    public RelayCommand SelectPhotoModeCommand { get; }
    public RelayCommand SelectVideoModeCommand { get; }
    public RelayCommand ContinueCommand { get; }
    public RelayCommand BrowseModelCommand { get; }
    public RelayCommand BrowseLoraCommand { get; }
    public RelayCommand BrowseVaeCommand { get; }
    public RelayCommand ClearVaeCommand { get; }
    public RelayCommand BrowseInitImageCommand { get; }
    public RelayCommand ClearInitImageCommand { get; }
    public RelayCommand BrowseMaskCommand { get; }
    public RelayCommand ClearMaskCommand { get; }
    public RelayCommand CreateBodyMaskCommand { get; }
    public RelayCommand CreateFaceMaskCommand { get; }
    public RelayCommand ApplyOutfitPresetCommand { get; }
    public RelayCommand ApplyEmotionPresetCommand { get; }
    public RelayCommand BrowseOutputCommand { get; }
    public RelayCommand BrowseVideoModelCommand { get; }
    public RelayCommand BrowseVideoEncoderCommand { get; }
    public RelayCommand BrowseVideoVaeCommand { get; }
    public RelayCommand BrowseVideoInitImageCommand { get; }
    public RelayCommand BrowseVideoEndImageCommand { get; }
    public RelayCommand BrowseVideoClipVisionCommand { get; }
    public RelayCommand BrowseVideoOutputCommand { get; }
    public RelayCommand OpenVideoOutputCommand { get; }
    public RelayCommand GenerateCommand { get; }
    public RelayCommand GenerateVideoCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand OpenOutputCommand { get; }
    public RelayCommand<GenerationItem> OpenHistoryCommand { get; }
    public RelayCommand<GenerationItem> RemoveHistoryCommand { get; }
    public RelayCommand ClearLogCommand { get; }

    public string EngineText => _engine.EngineExists ? "sd-cli · подключён" : "sd-cli · не найден";
    public bool EngineReady => _engine.EngineExists;

    public GenerationMode Mode
    {
        get => _mode;
        private set
        {
            if (_mode == value)
                return;
            _mode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsPhotoMode));
            OnPropertyChanged(nameof(IsVideoMode));
            SaveSettings();
        }
    }

    public bool IsModeSelectionVisible
    {
        get => _isModeSelectionVisible;
        private set => SetFlag(ref _isModeSelectionVisible, value);
    }

    public bool IsPhotoMode => Mode == GenerationMode.Photo;
    public bool IsVideoMode => Mode == GenerationMode.Video;

    public string ModelPath { get => _modelPath; set => SetText(ref _modelPath, value); }
    public string LoraPath { get => _loraPath; set => SetText(ref _loraPath, value); }
    public string VaePath { get => _vaePath; set => SetText(ref _vaePath, value); }
    public string OutputDirectory { get => _outputDirectory; set => SetText(ref _outputDirectory, value); }
    public string Prompt { get => _prompt; set => SetText(ref _prompt, value); }
    public string NegativePrompt { get => _negativePrompt; set => SetText(ref _negativePrompt, value); }
    public string Pose { get => _pose; set => SetText(ref _pose, value); }

    public double Steps { get => _steps; set => SetNumber(ref _steps, value, 24, 1, 50); }
    public double Cfg { get => _cfg; set => SetNumber(ref _cfg, value, 5, 1, 20); }
    public double Width { get => _width; set => SetNumber(ref _width, value, 1024, 512, 2048); }
    public double Height { get => _height; set => SetNumber(ref _height, value, 1024, 512, 2048); }
    public double Seed { get => _seed; set => SetNumber(ref _seed, value, 42, 1, 1000000000); }
    public double LoraWeight { get => _loraWeight; set => SetNumber(ref _loraWeight, value, 0.65, 0.05, 1.5); }
    public string InitImagePath { get => _initImagePath; set => SetText(ref _initImagePath, value); }
    public double InitImageStrength { get => _initImageStrength; set => SetNumber(ref _initImageStrength, value, 0.75, 0.05, 1.0); }
    public string MaskPath { get => _maskPath; set => SetText(ref _maskPath, value); }
    public string OutfitPrompt { get => _outfitPrompt; set => SetText(ref _outfitPrompt, value); }
    public string EmotionPrompt { get => _emotionPrompt; set => SetText(ref _emotionPrompt, value); }

    public string VideoModelPath { get => _videoModelPath; set => SetText(ref _videoModelPath, value); }
    public string VideoTextEncoderPath { get => _videoTextEncoderPath; set => SetText(ref _videoTextEncoderPath, value); }
    public string VideoVaePath { get => _videoVaePath; set => SetText(ref _videoVaePath, value); }
    public string VideoInitImagePath { get => _videoInitImagePath; set => SetText(ref _videoInitImagePath, value); }
    public string VideoEndImagePath { get => _videoEndImagePath; set => SetText(ref _videoEndImagePath, value); }
    public string VideoClipVisionPath { get => _videoClipVisionPath; set => SetText(ref _videoClipVisionPath, value); }
    public string VideoOutputDirectory { get => _videoOutputDirectory; set => SetText(ref _videoOutputDirectory, value); }
    public string VideoPrompt { get => _videoPrompt; set => SetText(ref _videoPrompt, value); }
    public string VideoNegativePrompt { get => _videoNegativePrompt; set => SetText(ref _videoNegativePrompt, value); }

    public double VideoSteps { get => _videoSteps; set => SetNumber(ref _videoSteps, value, 24, 1, 50); }
    public double VideoCfg { get => _videoCfg; set => SetNumber(ref _videoCfg, value, 5, 1, 20); }
    public double VideoWidth { get => _videoWidth; set => SetNumber(ref _videoWidth, value, 768, 256, 2048); }
    public double VideoHeight { get => _videoHeight; set => SetNumber(ref _videoHeight, value, 768, 256, 2048); }
    public double VideoFrames { get => _videoFrames; set => SetNumber(ref _videoFrames, value, 49, 1, 300); }
    public double VideoFps { get => _videoFps; set => SetNumber(ref _videoFps, value, 24, 1, 60); }
    public double VideoSeed { get => _videoSeed; set => SetNumber(ref _videoSeed, value, 42, 1, 1000000000); }
    public bool VideoRandomSeed { get => _videoRandomSeed; set => SetFlag(ref _videoRandomSeed, value); }

    public bool UseLora { get => _useLora; set => SetFlag(ref _useLora, value); }
    public bool RandomSeed { get => _randomSeed; set => SetFlag(ref _randomSeed, value); }

    public bool IsGenerating
    {
        get => _isGenerating;
        set
        {
            if (_isGenerating == value)
                return;
            _isGenerating = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowPreviewPlaceholder));
            Refresh();
        }
    }

    public double ProgressPercent
    {
        get => _progressPercent;
        private set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (Math.Abs(_progressPercent - clamped) < 0.01)
                return;
            _progressPercent = clamped;
            OnPropertyChanged();
        }
    }

    public string ProgressText
    {
        get => _progressText;
        private set
        {
            if (string.Equals(_progressText, value, StringComparison.Ordinal))
                return;
            _progressText = value;
            OnPropertyChanged();
        }
    }

    public string Status { get => _status; set => SetText(ref _status, value); }
    public string LastLog { get => _lastLog; set => SetText(ref _lastLog, value); }

    public Bitmap? PreviewImage
    {
        get => _previewImage;
        set
        {
            if (ReferenceEquals(_previewImage, value))
                return;
            _previewImage?.Dispose();
            _previewImage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasPreview));
            OnPropertyChanged(nameof(ShowPreviewPlaceholder));
        }
    }

    public bool HasPreview => _previewImage is not null;
    public bool ShowPreviewPlaceholder => !HasPreview && !IsGenerating;

    public bool CanGenerate => !IsGenerating && EngineReady
        && !string.IsNullOrWhiteSpace(ModelPath)
        && File.Exists(ModelPath)
        && !string.IsNullOrWhiteSpace(OutputDirectory)
        && (!UseLora || !string.IsNullOrWhiteSpace(LoraPath))
        && (string.IsNullOrWhiteSpace(VaePath) || File.Exists(VaePath))
        && (string.IsNullOrWhiteSpace(InitImagePath) || File.Exists(InitImagePath))
        && (string.IsNullOrWhiteSpace(MaskPath) || File.Exists(MaskPath));

    public bool CanGenerateVideo => !IsGenerating && EngineReady
        && !string.IsNullOrWhiteSpace(VideoModelPath)
        && File.Exists(VideoModelPath)
        && !string.IsNullOrWhiteSpace(VideoOutputDirectory)
        && (string.IsNullOrWhiteSpace(VideoTextEncoderPath) || File.Exists(VideoTextEncoderPath))
        && (string.IsNullOrWhiteSpace(VideoVaePath) || File.Exists(VideoVaePath))
        && (string.IsNullOrWhiteSpace(VideoInitImagePath) || File.Exists(VideoInitImagePath))
        && (string.IsNullOrWhiteSpace(VideoEndImagePath) || File.Exists(VideoEndImagePath))
        && (string.IsNullOrWhiteSpace(VideoClipVisionPath) || File.Exists(VideoClipVisionPath));

    public event PropertyChangedEventHandler? PropertyChanged;

    public void SetModelPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;
        ModelPath = path;
        Status = "Модель: " + Path.GetFileName(path);
        SaveSettings();
    }

    public void SetLoraPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;
        LoraPath = path;
        UseLora = true;
        Status = "LoRA: " + Path.GetFileName(path);
        SaveSettings();
    }

    public void SetVaePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;
        VaePath = path;
        Status = "VAE: " + Path.GetFileName(path);
        SaveSettings();
    }

    private void ClearVae()
    {
        VaePath = "";
        Status = "VAE убран — используется встроенный";
        SaveSettings();
    }

    public void SetInitImagePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        if (!string.Equals(InitImagePath, path, StringComparison.OrdinalIgnoreCase))
        {
            // Маска привязана к конкретному спрайту — старую убираем.
            var oldMask = MaskPath;
            MaskPath = "";
            DeleteAutoMaskFile(oldMask);
            DeleteAllAutoMasks();
        }

        InitImagePath = path;
        Status = "Исходник: " + Path.GetFileName(path);
        SaveSettings();
    }

    private void ClearInitImage()
    {
        var oldMask = MaskPath;
        MaskPath = "";
        DeleteAutoMaskFile(oldMask);
        DeleteAllAutoMasks();
        InitImagePath = "";
        Status = "Исходник и маска убраны";
        SaveSettings();
    }

    private async Task BrowseMaskAsync()
    {
        var path = await PickFile(
            "Выберите маску (белое — область изменений)",
            MaskPath,
            ".png", ".jpg", ".jpeg", ".webp", ".bmp");
        if (path is not null)
        {
            MaskPath = path;
            Status = "Маска: " + Path.GetFileName(path);
            SaveSettings();
        }
    }

    private void ClearMask()
    {
        var oldMask = MaskPath;
        MaskPath = "";
        // «×» должен именно убирать маску, а не оставлять мусор в папке.
        DeleteAutoMaskFile(oldMask);
        CleanupOldMasks();
        Status = "Маска убрана";
        SaveSettings();
    }

    /// <summary>
    /// Убирает старые автоматические маски, чтобы папка не заполнялась
    /// файлами mask_body_* / mask_face_*. Текущая маска и одна последняя
    /// каждого типа остаются, остальное удаляется.
    /// </summary>
    private void CleanupOldMasks(string? keepPath = null, int keepPerType = 1)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(OutputDirectory) || !Directory.Exists(OutputDirectory))
                return;

            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var candidate in new[] { keepPath, MaskPath })
            {
                if (!string.IsNullOrWhiteSpace(candidate))
                    keep.Add(Path.GetFullPath(candidate));
            }

            foreach (var pattern in new[] { "mask_body_*.png", "mask_face_*.png" })
            {
                var files = Directory.GetFiles(OutputDirectory, pattern)
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .ToList();

                var kept = 0;
                foreach (var file in files)
                {
                    var full = Path.GetFullPath(file);

                    // Старые маски с датой в имени удаляем, как только
                    // появилась новая маска с хэшем. Текущую не трогаем.
                    var isLegacyName = Regex.IsMatch(
                        Path.GetFileName(file),
                        @"^mask_(body|face)_\d{8}_\d{6}\.png$",
                        RegexOptions.IgnoreCase);
                    if (isLegacyName && !keep.Contains(full))
                    {
                        TryDelete(file);
                        continue;
                    }

                    if (keep.Contains(full) || kept < keepPerType)
                    {
                        kept++;
                        continue;
                    }

                    TryDelete(file);
                }
            }
        }
        catch
        {
            // Уборка старых масок не должна мешать работе.
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Файл может быть открыт в редакторе — пропускаем.
        }
    }

    /// <summary>Удаляет файл, если это автоматическая маска из папки вывода.</summary>
    private void DeleteAutoMaskFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) ||
            string.IsNullOrWhiteSpace(OutputDirectory) ||
            !Directory.Exists(OutputDirectory))
            return;

        try
        {
            var name = Path.GetFileName(path);
            var isAutoMask = name.StartsWith("mask_body_", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("mask_face_", StringComparison.OrdinalIgnoreCase);
            if (!isAutoMask)
                return;

            var folder = Path.GetFullPath(OutputDirectory)
                .TrimEnd(Path.DirectorySeparatorChar);
            var fileFolder = Path.GetDirectoryName(Path.GetFullPath(path))?
                .TrimEnd(Path.DirectorySeparatorChar);
            if (!string.Equals(folder, fileFolder, StringComparison.OrdinalIgnoreCase))
                return;

            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Файл может быть открыт в редакторе — не мешаем работе.
        }
    }

    /// <summary>
    /// Полная очистка автоматических масок. Вызывается при смене исходника:
    /// маска от старого спрайта всё равно не подходит к новому.
    /// </summary>
    private void DeleteAllAutoMasks()
    {
        if (string.IsNullOrWhiteSpace(OutputDirectory) || !Directory.Exists(OutputDirectory))
            return;

        foreach (var pattern in new[] { "mask_body_*.png", "mask_face_*.png" })
        {
            foreach (var file in Directory.GetFiles(OutputDirectory, pattern))
                DeleteAutoMaskFile(file);
        }
    }

    private void CreateMask(bool face)
    {
        if (string.IsNullOrWhiteSpace(InitImagePath) || !File.Exists(InitImagePath))
        {
            Status = "Сначала выберите базовый спрайт в «Исходник (img2img)»";
            AppendLog("Маска: не выбран исходный спрайт.");
            return;
        }

        try
        {
            using var source = SKBitmap.Decode(InitImagePath);
            if (source is null || source.Width <= 0 || source.Height <= 0)
            {
                Status = "Не удалось прочитать изображение спрайта";
                AppendLog("Маска: не удалось декодировать " + Path.GetFileName(InitImagePath));
                return;
            }

            var width = source.Width;
            var height = source.Height;
            var pixels = source.Pixels;

            Directory.CreateDirectory(OutputDirectory);
            var suffix = face ? "face" : "body";

            // Имя маски привязано к содержимому исходника и версии алгоритма.
            // Повторное нажатие «Маска тела/лица» перезаписывает тот же файл,
            // а не создаёт бесконечную ленту mask_YYYYMMDD_HHMMSS.png.
            var imageHash = Convert.ToHexString(
                SHA256.HashData(File.ReadAllBytes(InitImagePath)));
            var key = Encoding.UTF8.GetBytes(
                "mask-v3|" + suffix + "|" + imageHash);
            var signature = Convert.ToHexString(SHA256.HashData(key))
                .ToLowerInvariant()[..16];
            var path = Path.Combine(
                OutputDirectory, "mask_" + suffix + "_" + signature + ".png");

            // 1. Отделяем фигуру персонажа от фона.
            //    Это даёт силуэт целиком: капюшон, рукава, штаны и обувь.
            var background = EstimateBackgroundColor(pixels, width, height);
            var foreground = BuildCharacterSilhouette(pixels, width, height, background);
            var bounds = ForegroundBounds(foreground, width, height);

            // 2. Область лица не трогаем при смене одежды и, наоборот, выделяем
            //    при смене эмоции. Ширину овала берём по голове, а не по всему
            //    размаху рук, поэтому широко раскинутые руки его не растягивают.
            var faceArea = FaceEllipse(foreground, width, height, bounds);

            var values = new byte[width * height];
            if (face)
            {
                FillEllipse(values, width, height, faceArea);
            }
            else
            {
                var total = width * height;
                for (var i = 0; i < total; i++)
                    values[i] = foreground[i] ? (byte)255 : (byte)0;

                // Маска тела закрывает всю фигуру, но лицо оставляем нетронутым.
                ClearEllipse(values, width, height, faceArea);
            }

            // 3. Мягкий край в 2 пикселя — меньше заметных швов на стыке.
            BlurMask(values, width, height);

            using var maskBitmap = new SKBitmap(new SKImageInfo(
                width, height, SKColorType.Bgra8888, SKAlphaType.Opaque));
            var maskPixels = new SKColor[values.Length];
            for (var i = 0; i < values.Length; i++)
                maskPixels[i] = values[i] >= 128 ? SKColors.White : SKColors.Black;
            maskBitmap.Pixels = maskPixels;

            using var maskImage = SKImage.FromBitmap(maskBitmap);
            using var encoded = maskImage.Encode(SKEncodedImageFormat.Png, 100);
            using (var stream = File.Create(path))
                encoded.SaveTo(stream);

            MaskPath = path;
            CleanupOldMasks(path);
            Status = face ? "Маска лица создана" : "Маска тела создана (вся фигура)";
            AppendLog("Маска " + (face ? "лица" : "тела") + ": " + path);
            AppendLog(face
                ? "Белое — область лица. Лишнее можно стереть чёрной кистью."
                : "Белое — вся фигура (одежда, обувь, капюшон), лицо защищено. Лишнее можно стереть чёрной кистью.");
            AppendLog("Файл маски можно открыть в любом графическом редакторе и поправить вручную.");
            SaveSettings();
        }
        catch (Exception ex)
        {
            Status = "Не удалось создать маску";
            AppendLog("Маска: " + ex.Message);
        }
    }

    /// <summary>
    /// Самый частый цвет по периметру изображения. Для спрайтов на однотонном
    /// фоне этого достаточно, чтобы отделить фон от персонажа.
    /// </summary>
    private static SKColor EstimateBackgroundColor(SKColor[] pixels, int width, int height)
    {
        const int bucketCount = 1 << 15; // 5 бит на канал
        var counts = new int[bucketCount];
        var sumR = new long[bucketCount];
        var sumG = new long[bucketCount];
        var sumB = new long[bucketCount];

        void Add(int x, int y)
        {
            var c = pixels[y * width + x];
            if (c.Alpha < 16)
                return;

            var key = ((c.Red >> 3) << 10) | ((c.Green >> 3) << 5) | (c.Blue >> 3);
            counts[key]++;
            sumR[key] += c.Red;
            sumG[key] += c.Green;
            sumB[key] += c.Blue;
        }

        for (var x = 0; x < width; x++)
        {
            Add(x, 0);
            Add(x, height - 1);
        }

        for (var y = 0; y < height; y++)
        {
            Add(0, y);
            Add(width - 1, y);
        }

        var best = 0;
        for (var i = 1; i < bucketCount; i++)
        {
            if (counts[i] > counts[best])
                best = i;
        }

        if (counts[best] == 0)
            return SKColors.White;

        return new SKColor(
            (byte)(sumR[best] / counts[best]),
            (byte)(sumG[best] / counts[best]),
            (byte)(sumB[best] / counts[best]));
    }

    private static bool IsBackgroundColor(SKColor color, SKColor background)
    {
        if (color.Alpha < 16)
            return true;
        if (background.Alpha < 16)
            return false;

        var distance =
            Math.Abs(color.Red - background.Red) +
            Math.Abs(color.Green - background.Green) +
            Math.Abs(color.Blue - background.Blue);

        return distance <= 60;
    }

    /// <summary>
    /// Возвращает маску силуэта персонажа. Алгоритм:
    /// 1) помечает пиксели, похожие на фон;
    /// 2) заливает фон от краёв картинки (всё связанное с рамкой — это фон);
    /// 3) оставляет самый большой связный объект — персонажа;
    /// 4) заливает внутренние дырки (белые шнурки, подошвы, блики).
    /// Такой подход не требует нейросети и не зависит от того, тёмная одежда или светлая.
    /// </summary>
    private static bool[] BuildCharacterSilhouette(
        SKColor[] pixels, int width, int height, SKColor background)
    {
        var total = width * height;
        var backgroundLike = new bool[total];
        for (var i = 0; i < total; i++)
            backgroundLike[i] = IsBackgroundColor(pixels[i], background);

        var outerBackground = new bool[total];
        var queue = new int[total];
        var head = 0;
        var tail = 0;

        void EnqueueBackground(int index)
        {
            if (outerBackground[index] || !backgroundLike[index])
                return;
            outerBackground[index] = true;
            queue[tail++] = index;
        }

        for (var x = 0; x < width; x++)
        {
            EnqueueBackground(x);
            EnqueueBackground((height - 1) * width + x);
        }

        for (var y = 0; y < height; y++)
        {
            EnqueueBackground(y * width);
            EnqueueBackground(y * width + width - 1);
        }

        while (head < tail)
        {
            var index = queue[head++];
            var x = index % width;
            var y = index / width;

            if (x > 0)
                EnqueueBackground(index - 1);
            if (x + 1 < width)
                EnqueueBackground(index + 1);
            if (y > 0)
                EnqueueBackground(index - width);
            if (y + 1 < height)
                EnqueueBackground(index + width);
        }

        // Самый большой связный объект — сам персонаж.
        // Мелкие островки (пузыри мыслей, подписи, мусор) отбрасываются.
        var labels = new int[total];
        var bestLabel = 0;
        var bestSize = 0;
        var nextLabel = 0;

        void EnqueueForeground(int next)
        {
            if (outerBackground[next] || labels[next] != 0)
                return;
            labels[next] = nextLabel;
            queue[tail++] = next;
        }

        for (var start = 0; start < total; start++)
        {
            if (outerBackground[start] || labels[start] != 0)
                continue;

            nextLabel++;
            head = 0;
            tail = 0;
            labels[start] = nextLabel;
            queue[tail++] = start;
            var size = 0;

            while (head < tail)
            {
                var index = queue[head++];
                size++;
                var x = index % width;
                var y = index / width;

                if (x > 0)
                    EnqueueForeground(index - 1);
                if (x + 1 < width)
                    EnqueueForeground(index + 1);
                if (y > 0)
                    EnqueueForeground(index - width);
                if (y + 1 < height)
                    EnqueueForeground(index + width);
            }

            if (size > bestSize)
            {
                bestSize = size;
                bestLabel = nextLabel;
            }
        }

        var foreground = new bool[total];
        if (bestLabel == 0)
            return foreground;

        for (var i = 0; i < total; i++)
            foreground[i] = labels[i] == bestLabel;

        // Заливаем внутренние дырки: белые шнурки, светлая подошва,
        // блики внутри одежды и т.п. Они не связаны с внешним фоном.
        var outside = new bool[total];
        head = 0;
        tail = 0;

        void EnqueueOutside(int index)
        {
            if (foreground[index] || outside[index])
                return;
            outside[index] = true;
            queue[tail++] = index;
        }

        for (var x = 0; x < width; x++)
        {
            EnqueueOutside(x);
            EnqueueOutside((height - 1) * width + x);
        }

        for (var y = 0; y < height; y++)
        {
            EnqueueOutside(y * width);
            EnqueueOutside(y * width + width - 1);
        }

        while (head < tail)
        {
            var index = queue[head++];
            var x = index % width;
            var y = index / width;

            if (x > 0)
                EnqueueOutside(index - 1);
            if (x + 1 < width)
                EnqueueOutside(index + 1);
            if (y > 0)
                EnqueueOutside(index - width);
            if (y + 1 < height)
                EnqueueOutside(index + width);
        }

        // Заливаем только небольшие дырки. Крупные полости (например,
        // просвет между ногами или рукой и туловищем) — это фон, их не трогаем.
        var maxHoleSize = Math.Max(64, total / 300);
        for (var start = 0; start < total; start++)
        {
            if (foreground[start] || outside[start])
                continue;

            head = 0;
            tail = 0;
            outside[start] = true;
            queue[tail++] = start;

            while (head < tail)
            {
                var index = queue[head++];
                var x = index % width;
                var y = index / width;

                if (x > 0)
                    EnqueueHole(index - 1);
                if (x + 1 < width)
                    EnqueueHole(index + 1);
                if (y > 0)
                    EnqueueHole(index - width);
                if (y + 1 < height)
                    EnqueueHole(index + width);
            }

            if (tail <= maxHoleSize)
            {
                for (var i = 0; i < tail; i++)
                    foreground[queue[i]] = true;
            }
        }

        return foreground;

        void EnqueueHole(int next)
        {
            if (foreground[next] || outside[next])
                return;
            outside[next] = true;
            queue[tail++] = next;
        }
    }

    private static SKRectI ForegroundBounds(bool[] mask, int width, int height)
    {
        var minX = width;
        var minY = height;
        var maxX = -1;
        var maxY = -1;

        for (var y = 0; y < height; y++)
        {
            var row = y * width;
            for (var x = 0; x < width; x++)
            {
                if (!mask[row + x])
                    continue;

                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }

        if (maxX < minX || maxY < minY)
            return new SKRectI(0, 0, width, height);

        return new SKRectI(minX, minY, maxX + 1, maxY + 1);
    }

    /// <summary>
    /// Овал лица внутри силуэта. Ширина головы измеряется по верхним 18%
    /// персонажа, поэтому овал не зависит от ширины плеч и раскинутых рук.
    /// </summary>
    private static SKRectI FaceEllipse(
        bool[] foreground, int width, int height, SKRectI characterBounds)
    {
        if (characterBounds.Width <= 0 || characterBounds.Height <= 0)
            return characterBounds;

        var headLimit = Math.Min(
            height, characterBounds.Top + (int)(characterBounds.Height * 0.18));

        var minX = width;
        var maxX = -1;
        for (var y = Math.Max(0, characterBounds.Top); y < headLimit; y++)
        {
            var row = y * width;
            for (var x = Math.Max(0, characterBounds.Left); x < characterBounds.Right; x++)
            {
                if (!foreground[row + x])
                    continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
            }
        }

        var headWidth = maxX >= minX ? maxX - minX + 1 : characterBounds.Width * 0.45;
        var cx = maxX >= minX
            ? (minX + maxX) / 2.0
            : characterBounds.Left + characterBounds.Width / 2.0;
        var cy = characterBounds.Top + characterBounds.Height * 0.12;
        var rx = Math.Max(6.0, headWidth * 0.24);
        var ry = Math.Max(6.0, characterBounds.Height * 0.07);

        return new SKRectI(
            (int)(cx - rx),
            (int)(cy - ry),
            (int)(cx + rx),
            (int)(cy + ry));
    }

    private static void FillEllipse(byte[] values, int width, int height, SKRectI area)
        => PaintEllipse(values, width, height, area, 255);

    private static void ClearEllipse(byte[] values, int width, int height, SKRectI area)
        => PaintEllipse(values, width, height, area, 0);

    private static void PaintEllipse(byte[] values, int width, int height, SKRectI area, byte value)
    {
        var left = Math.Max(0, area.Left);
        var top = Math.Max(0, area.Top);
        var right = Math.Min(width, area.Right);
        var bottom = Math.Min(height, area.Bottom);
        if (right <= left || bottom <= top)
            return;

        var cx = (area.Left + area.Right) / 2.0;
        var cy = (area.Top + area.Bottom) / 2.0;
        var rx = Math.Max(1.0, (area.Right - area.Left) / 2.0);
        var ry = Math.Max(1.0, (area.Bottom - area.Top) / 2.0);

        for (var y = top; y < bottom; y++)
        {
            var dy = (y + 0.5 - cy) / ry;
            var dy2 = dy * dy;
            if (dy2 > 1.0)
                continue;

            var row = y * width;
            for (var x = left; x < right; x++)
            {
                var dx = (x + 0.5 - cx) / rx;
                if (dx * dx + dy2 <= 1.0)
                    values[row + x] = value;
            }
        }
    }

    /// <summary>Два прохода box-blur дают мягкий край примерно в 2 пикселя.</summary>
    private static void BlurMask(byte[] values, int width, int height)
    {
        var temp = new byte[values.Length];

        for (var y = 0; y < height; y++)
        {
            var row = y * width;
            for (var x = 0; x < width; x++)
            {
                var sum = 0;
                var count = 0;

                for (var dx = -1; dx <= 1; dx++)
                {
                    var nx = x + dx;
                    if (nx < 0 || nx >= width)
                        continue;
                    sum += values[row + nx];
                    count++;
                }

                temp[row + x] = (byte)(sum / count);
            }
        }

        for (var y = 0; y < height; y++)
        {
            var row = y * width;
            for (var x = 0; x < width; x++)
            {
                var sum = 0;
                var count = 0;

                for (var dy = -1; dy <= 1; dy++)
                {
                    var ny = y + dy;
                    if (ny < 0 || ny >= height)
                        continue;
                    sum += temp[ny * width + x];
                    count++;
                }

                values[row + x] = (byte)(sum / count);
            }
        }
    }

    private void ApplyOutfitPreset()
    {
        if (!EnsureBaseSprite() || !EnsureMask(face: false))
            return;

        // Важно: из позитивного промпта убираем и старую одежду, и теги наготы.
        // Новую одежду ставим В НАЧАЛО: длинный базовый промпт иначе съедает
        // лимит токенов CLIP, и теги одежды в конце просто не учитываются.
        Prompt = MergeTags(
            "wearing " + OutfitPrompt + ", same face, same pose, same art style",
            RemoveTags(RemoveTags(Prompt, ClothingWords), NudityWords));

        // Из негативного промпта убираем слова одежды: «clothing, T-shirt,
        // jeans…» в негативе запрещают модели нарисовать новую одежду.
        // «different clothes/outfit» тоже убираем — CLIP видит в них просто
        // «одежду» и гасит её. Остаются только запреты на другое лицо и позу.
        NegativePrompt = MergeTags(
            RemoveTags(NegativePrompt, ClothingWords),
            "different face, different pose");

        // 0.75 — компромисс: одежда уже меняется, но поза, силуэт, ноги и
        // обувь остаются от исходника. При 0.9 модель перерисовывает тело
        // целиком: ноги слипаются, кроссовки пропадают, руки сходятся.
        // Если нужно заменить одежду сильнее — strength можно поднять
        // вручную до 0.8–0.85, понимая, что поза начнёт «плыть».
        InitImageStrength = 0.75;
        Cfg = 6.0;
        RandomSeed = false;
        Seed = 42;

        Status = "Пресет «Смена одежды»: strength 0.75 · CFG 6.0 · seed 42";
        AppendLog("Пресет «Смена одежды». Маска: " + Path.GetFileName(MaskPath));
        SaveSettings();
    }

    private void ApplyEmotionPreset()
    {
        if (!EnsureBaseSprite() || !EnsureMask(face: true))
            return;

        Prompt = MergeTags(
            RemoveTags(Prompt, EmotionWords),
            EmotionPrompt + ", same face, same pose, same style, same clothes");
        NegativePrompt = MergeTags(
            NegativePrompt,
            "different face, different emotion, different pose");

        InitImageStrength = 0.4;
        Cfg = 5.0;
        RandomSeed = false;
        Seed = 42;

        Status = "Пресет «Смена эмоции»: strength 0.4 · CFG 5.0 · seed 42";
        AppendLog("Пресет «Смена эмоции». Маска: " + Path.GetFileName(MaskPath));
        SaveSettings();
    }

    private bool EnsureBaseSprite()
    {
        if (!string.IsNullOrWhiteSpace(InitImagePath) && File.Exists(InitImagePath))
            return true;

        Status = "Сначала выберите базовый спрайт в «Исходник (img2img)»";
        AppendLog("Пресет: не выбран исходный спрайт.");
        return false;
    }

    private bool EnsureMask(bool face)
    {
        var name = Path.GetFileName(MaskPath).ToLowerInvariant();
        var looksFace = name.Contains("face") || name.Contains("лицо");
        var looksBody = name.Contains("body") || name.Contains("тело");
        var needNew = string.IsNullOrWhiteSpace(MaskPath)
            || !File.Exists(MaskPath)
            || (face && looksBody)
            || (!face && looksFace)
            || LooksLikeLegacyRectangleMask(MaskPath);

        if (needNew)
            CreateMask(face);

        return !string.IsNullOrWhiteSpace(MaskPath) && File.Exists(MaskPath);
    }

    /// <summary>
    /// Старая версия маски рисовала сплошной прямоугольник. Такую маску
    /// узнаём по почти 100% заполнению её же прямоугольной рамки и пересоздаём.
    /// Новая маска-силуэт и овал лица этому условию не соответствуют.
    /// </summary>
    private static bool LooksLikeLegacyRectangleMask(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return false;

        try
        {
            using var bitmap = SKBitmap.Decode(path);
            if (bitmap is null || bitmap.Width <= 0 || bitmap.Height <= 0)
                return false;

            var pixels = bitmap.Pixels;
            var width = bitmap.Width;
            var height = bitmap.Height;

            var minX = width;
            var minY = height;
            var maxX = -1;
            var maxY = -1;
            long white = 0;

            for (var y = 0; y < height; y++)
            {
                var row = y * width;
                for (var x = 0; x < width; x++)
                {
                    var c = pixels[row + x];
                    var luma = (c.Red * 299 + c.Green * 587 + c.Blue * 114) / 1000;
                    if (luma < 128)
                        continue;

                    white++;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }

            if (white == 0 || maxX < minX || maxY < minY)
                return false;

            var boxArea = (long)(maxX - minX + 1) * (maxY - minY + 1);
            return boxArea > 0 && white >= boxArea * 0.92;
        }
        catch
        {
            return false;
        }
    }

    private static string RemoveTags(string prompt, string[] words)
    {
        var kept = new List<string>();
        foreach (var raw in (prompt ?? "").Split(','))
        {
            var tag = raw.Trim();
            if (tag.Length == 0)
                continue;

            var lower = tag.ToLowerInvariant();
            if (words.Any(word => lower.Contains(word, StringComparison.Ordinal)))
                continue;

            kept.Add(tag);
        }

        return string.Join(", ", kept);
    }

    private static string MergeTags(string basePrompt, string extra)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in ((basePrompt ?? "") + ", " + (extra ?? "")).Split(','))
        {
            var tag = raw.Trim();
            if (tag.Length > 0 && seen.Add(tag))
                result.Add(tag);
        }

        return string.Join(", ", result);
    }

    public void SetOutputDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            return;
        OutputDirectory = path;
        Status = "Папка: " + path;
        SaveSettings();
    }

    public void SetVideoModelPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;
        VideoModelPath = path;
        Status = "Видеомодель: " + Path.GetFileName(path);
        SaveSettings();
    }

    public void SetVideoTextEncoderPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;
        VideoTextEncoderPath = path;
        Status = "Текст енкодер: " + Path.GetFileName(path);
        SaveSettings();
    }

    public void SetVideoVaePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;
        VideoVaePath = path;
        Status = "VAE: " + Path.GetFileName(path);
        SaveSettings();
    }

    public void SetVideoOutputDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            return;
        VideoOutputDirectory = path;
        Status = "Папка видео: " + path;
        SaveSettings();
    }

    public void SetVideoInitImagePath(string path)
        => SetOptionalVideoFile(path, value => VideoInitImagePath = value, "Начальный кадр");

    public void SetVideoEndImagePath(string path)
        => SetOptionalVideoFile(path, value => VideoEndImagePath = value, "Конечный кадр");

    public void SetVideoClipVisionPath(string path)
        => SetOptionalVideoFile(path, value => VideoClipVisionPath = value, "Clip Vision");

    private void SetOptionalVideoFile(string path, Action<string> apply, string label)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;
        apply(path);
        Status = label + ": " + Path.GetFileName(path);
        SaveSettings();
    }

    private void SelectMode(GenerationMode mode)
    {
        if (IsGenerating)
            return;

        Mode = mode;
        IsModeSelectionVisible = false;
        PreviewImage = null;
        Status = mode == GenerationMode.Photo ? "Режим: генерация фото" : "Режим: генерация видео";
        AppendLog(Status);
    }

    private async Task BrowseModelAsync()
    {
        var path = await PickFile("Выберите модель", ModelPath, ".gguf", ".safetensors");
        if (path is not null)
            SetModelPath(path);
    }

    private async Task BrowseLoraAsync()
    {
        var path = await PickFile("Выберите LoRA", LoraPath, ".safetensors", ".gguf");
        if (path is not null)
            SetLoraPath(path);
    }

    private async Task BrowseVaeAsync()
    {
        var path = await PickFile("Выберите VAE", VaePath, ".safetensors", ".gguf");
        if (path is not null)
            SetVaePath(path);
    }

    private async Task BrowseInitImageAsync()
    {
        var path = await PickFile("Выберите исходное изображение", InitImagePath, ".png", ".jpg", ".jpeg", ".webp", ".bmp");
        if (path is not null)
            SetInitImagePath(path);
    }

    private async Task BrowseOutputAsync()
    {
        var path = await PickFolder("Папка сохранения", OutputDirectory);
        if (path is not null)
            SetOutputDirectory(path);
    }

    private async Task BrowseVideoModelAsync()
    {
        var path = await PickFile("Выберите видеомодель", VideoModelPath, ".gguf", ".safetensors");
        if (path is not null)
            SetVideoModelPath(path);
    }

    private async Task BrowseVideoEncoderAsync()
    {
        var path = await PickFile("Выберите текст енкодер", VideoTextEncoderPath, ".gguf", ".safetensors");
        if (path is not null)
            SetVideoTextEncoderPath(path);
    }

    private async Task BrowseVideoVaeAsync()
    {
        var path = await PickFile("Выберите VAE", VideoVaePath, ".gguf", ".safetensors");
        if (path is not null)
            SetVideoVaePath(path);
    }

    private async Task BrowseVideoOutputAsync()
    {
        var path = await PickFolder("Папка сохранения видео", VideoOutputDirectory);
        if (path is not null)
            SetVideoOutputDirectory(path);
    }

    private async Task BrowseVideoInitImageAsync()
    {
        var path = await PickFile("Выберите начальный кадр", VideoInitImagePath, ".png", ".jpg", ".jpeg", ".webp", ".bmp");
        if (path is not null)
            SetVideoInitImagePath(path);
    }

    private async Task BrowseVideoEndImageAsync()
    {
        var path = await PickFile("Выберите конечный кадр", VideoEndImagePath, ".png", ".jpg", ".jpeg", ".webp", ".bmp");
        if (path is not null)
            SetVideoEndImagePath(path);
    }

    private async Task BrowseVideoClipVisionAsync()
    {
        var path = await PickFile("Выберите Clip Vision", VideoClipVisionPath, ".gguf", ".safetensors");
        if (path is not null)
            SetVideoClipVisionPath(path);
    }

    private static Task<string?> PickFile(string title, string currentPath, params string[] extensions)
        => DialogService.Current is { } dialogs
            ? dialogs.PickFileAsync(title, currentPath, extensions)
            : Task.FromResult<string?>(null);

    private static Task<string?> PickFolder(string title, string currentPath)
        => DialogService.Current is { } dialogs
            ? dialogs.PickFolderAsync(title, currentPath)
            : Task.FromResult<string?>(null);

    private static int ResolveSeed(bool random, double configured)
        => random ? Random.Shared.Next(1, int.MaxValue) : (int)configured;

    private async Task GenerateAsync()
    {
        if (!CanGenerate)
            return;

        if (!File.Exists(ModelPath))
        {
            Status = "Файл модели не найден";
            AppendLog("Модель не найдена: " + ModelPath);
            return;
        }

        if (UseLora && !File.Exists(LoraPath))
        {
            Status = "Файл LoRA не найден";
            AppendLog("LoRA не найдена: " + LoraPath);
            return;
        }

        if (!string.IsNullOrWhiteSpace(VaePath) && !File.Exists(VaePath))
        {
            Status = "Файл VAE не найден";
            AppendLog("VAE не найден: " + VaePath);
            return;
        }

        if (!string.IsNullOrWhiteSpace(InitImagePath) && !File.Exists(InitImagePath))
        {
            Status = "Файл исходника не найден";
            AppendLog("Исходник не найден: " + InitImagePath);
            return;
        }

        if (!string.IsNullOrWhiteSpace(MaskPath) && string.IsNullOrWhiteSpace(InitImagePath))
        {
            Status = "Маска работает только вместе с исходником (img2img)";
            AppendLog("Для маски нужен исходный спрайт.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(MaskPath) && !File.Exists(MaskPath))
        {
            Status = "Файл маски не найден";
            AppendLog("Маска не найдена: " + MaskPath);
            return;
        }

        var finalPrompt = JoinPrompt(Prompt, Pose);
        var loraName = Path.GetFileNameWithoutExtension(LoraPath);
        if (UseLora)
            finalPrompt += " <lora:" + loraName + ":" + LoraWeight.ToString("0.00", CultureInfo.InvariantCulture) + ">";

        var seed = ResolveSeed(RandomSeed, Seed);
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        var outputPath = Path.Combine(OutputDirectory, "gen_" + stamp + "_s" + seed.ToString(CultureInfo.InvariantCulture) + ".png");
        var extraArgs = _advanced.BuildArguments();
        var request = new GenerationRequest(
            ModelPath,
            finalPrompt,
            NegativePrompt,
            Width,
            Height,
            Steps,
            Cfg,
            seed,
            UseLora,
            LoraPath,
            LoraWeight,
            InitImagePath,
            InitImageStrength,
            VaePath,
            outputPath,
            MaskPath,
            extraArgs);

        IsGenerating = true;
        Status = "Генерация...";
        ProgressPercent = 0;
        ProgressText = "Подготовка модели...";
        AppendLog("Запуск: " + Path.GetFileName(outputPath));
        AppendLog("Лог движка: " + EngineRunner.RunLogPath);
        if (extraArgs.Count > 0)
            AppendLog("Доп. параметры: " + _advanced.Describe());
        AppendLog("Промпт: " + finalPrompt);
        AppendLog("Сид: " + seed.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(VaePath))
            AppendLog("VAE: " + Path.GetFileName(VaePath));
        if (!string.IsNullOrWhiteSpace(InitImagePath))
            AppendLog("Исходник: " + Path.GetFileName(InitImagePath) + " · сила " + InitImageStrength.ToString("0.00", CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(MaskPath))
            AppendLog("Маска: " + Path.GetFileName(MaskPath));

        _cancellation?.Dispose();
        _cancellation = new CancellationTokenSource();
        var progress = new Progress<string>(AppendLog);

        var result = await _engine.RunAsync(request, progress, _cancellation.Token);
        result = await RetryOnCpuAsync(result, request, progress);

        if (result.Success)
        {
            var item = CreateHistoryItem(result.OutputPath, finalPrompt);
            _history.Insert(0, item);
            while (_history.Count > 30)
            {
                var removed = _history[^1];
                _history.RemoveAt(_history.Count - 1);
                removed.Thumbnail?.Dispose();
            }
            SaveHistory();
            PreviewImage = LoadPreview(result.OutputPath);
            ProgressPercent = 100;
            ProgressText = "Готово";
            Status = "Готово · " + Path.GetFileName(result.OutputPath);
            CleanupOldMasks(MaskPath);
        }
        else
        {
            ProgressText = result.Message;
            Status = result.Message;
        }

        AppendLog(result.Message);
        IsGenerating = false;
    }

    private async Task<EngineResult> RetryOnCpuAsync(
        EngineResult result,
        GenerationRequest request,
        IProgress<string> progress)
    {
        if (result.Success || !result.OutOfMemory || _cancellation is null || _cancellation.IsCancellationRequested)
            return result;

        AppendLog("Не хватило видеопамяти — повторяю генерацию на CPU (медленнее).");
        Status = "Повтор на CPU...";
        ProgressPercent = 0;
        ProgressText = "Повтор на CPU — это может занять дольше...";
        return await _engine.RunAsync(request, progress, _cancellation.Token, cpuOnly: true);
    }

    private async Task<EngineResult> RetryVideoOnCpuAsync(
        EngineResult result,
        VideoGenerationRequest request,
        IProgress<string> progress)
    {
        if (result.Success || !result.OutOfMemory || _cancellation is null || _cancellation.IsCancellationRequested)
            return result;

        AppendLog("Не хватило видеопамяти — повторяю генерацию видео на CPU (медленнее).");
        Status = "Повтор видео на CPU...";
        ProgressPercent = 0;
        ProgressText = "Повтор на CPU — это может занять дольше...";
        return await _engine.RunVideoAsync(request, progress, _cancellation.Token, cpuOnly: true);
    }

    private async Task GenerateVideoAsync()
    {
        if (!CanGenerateVideo)
            return;

        if (!File.Exists(VideoModelPath))
        {
            Status = "Файл видеомодели не найден";
            AppendLog("Видеомодель не найдена: " + VideoModelPath);
            return;
        }

        if (!string.IsNullOrWhiteSpace(VideoTextEncoderPath) && !File.Exists(VideoTextEncoderPath))
        {
            Status = "Файл текст енкодера не найден";
            AppendLog("Текст енкодер не найден: " + VideoTextEncoderPath);
            return;
        }

        if (!string.IsNullOrWhiteSpace(VideoVaePath) && !File.Exists(VideoVaePath))
        {
            Status = "Файл VAE не найден";
            AppendLog("VAE не найден: " + VideoVaePath);
            return;
        }

        if (!string.IsNullOrWhiteSpace(VideoInitImagePath) && !File.Exists(VideoInitImagePath))
        {
            Status = "Начальный кадр не найден";
            AppendLog("Начальный кадр не найден: " + VideoInitImagePath);
            return;
        }

        if (!string.IsNullOrWhiteSpace(VideoEndImagePath) && !File.Exists(VideoEndImagePath))
        {
            Status = "Конечный кадр не найден";
            AppendLog("Конечный кадр не найден: " + VideoEndImagePath);
            return;
        }

        if (!string.IsNullOrWhiteSpace(VideoClipVisionPath) && !File.Exists(VideoClipVisionPath))
        {
            Status = "Файл Clip Vision не найден";
            AppendLog("Clip Vision не найден: " + VideoClipVisionPath);
            return;
        }

        var finalPrompt = VideoPrompt.Trim();
        var seed = ResolveSeed(VideoRandomSeed, VideoSeed);
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        var seedSuffix = "_s" + seed.ToString(CultureInfo.InvariantCulture);
        var outputPath = Path.Combine(VideoOutputDirectory, "vid_" + stamp + seedSuffix + ".webm");
        var previewPath = Path.Combine(VideoOutputDirectory, "vid_" + stamp + seedSuffix + "_preview.png");
        var extraArgs = _advanced.BuildArguments();
        var request = new VideoGenerationRequest(
            VideoModelPath,
            VideoTextEncoderPath,
            VideoVaePath,
            VideoInitImagePath,
            VideoEndImagePath,
            VideoClipVisionPath,
            finalPrompt,
            VideoNegativePrompt,
            VideoWidth,
            VideoHeight,
            VideoSteps,
            VideoCfg,
            seed,
            (int)VideoFrames,
            (int)VideoFps,
            outputPath,
            previewPath,
            extraArgs);

        IsGenerating = true;
        Status = "Генерация видео...";
        ProgressPercent = 0;
        ProgressText = "Подготовка модели...";
        AppendLog("Запуск видео: " + Path.GetFileName(outputPath));
        AppendLog("Лог движка: " + EngineRunner.RunLogPath);
        if (extraArgs.Count > 0)
            AppendLog("Доп. параметры: " + _advanced.Describe());
        AppendLog("Промпт: " + finalPrompt);
        AppendLog("Сид: " + seed.ToString(CultureInfo.InvariantCulture));

        _cancellation?.Dispose();
        _cancellation = new CancellationTokenSource();
        var progress = new Progress<string>(AppendLog);

        var result = await _engine.RunVideoAsync(request, progress, _cancellation.Token);
        result = await RetryVideoOnCpuAsync(result, request, progress);

        if (result.Success)
        {
            var item = CreateHistoryItem(result.OutputPath, finalPrompt);
            _history.Insert(0, item);
            while (_history.Count > 30)
            {
                var removed = _history[^1];
                _history.RemoveAt(_history.Count - 1);
                removed.Thumbnail?.Dispose();
            }
            SaveHistory();
            PreviewImage = LoadPreview(previewPath);
            ProgressPercent = 100;
            ProgressText = "Готово";
            Status = "Готово · " + Path.GetFileName(result.OutputPath);
        }
        else
        {
            ProgressText = result.Message;
            Status = result.Message;
        }

        AppendLog(result.Message);
        IsGenerating = false;
    }

    private void Cancel()
    {
        _cancellation?.Cancel();
        _engine.Cancel();
        Status = "Отмена...";
    }

    private void OpenOutput() => OpenFolder(OutputDirectory);

    private void OpenVideoOutput() => OpenFolder(VideoOutputDirectory);

    private void OpenFolder(string folder)
    {
        var target = string.IsNullOrWhiteSpace(folder) ? AppContext.BaseDirectory : folder;
        try
        {
            DesktopService.OpenPath(target);
        }
        catch (Exception ex)
        {
            AppendLog("Не удалось открыть папку: " + ex.Message);
        }
    }

    private void OpenHistory(GenerationItem? item)
    {
        if (item is null || !File.Exists(item.Path))
            return;
        try
        {
            DesktopService.OpenPath(item.Path);
        }
        catch (Exception ex)
        {
            AppendLog("Не удалось открыть файл: " + ex.Message);
        }
    }

    private void RemoveHistory(GenerationItem? item)
    {
        if (item is null)
            return;
        _history.Remove(item);
        item.Thumbnail?.Dispose();
        SaveHistory();
    }

    private static GenerationItem CreateHistoryItem(string path, string prompt = "")
    {
        var item = new GenerationItem { Path = path, Prompt = prompt };
        var name = Path.GetFileNameWithoutExtension(path);
        var isVideo = IsVideoFile(path);
        item.IsVideo = isVideo;
        if (name.Length > 11 && (name.StartsWith("gen_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("vid_", StringComparison.OrdinalIgnoreCase)))
        {
            var stamp = name[4..];
            var seedIndex = stamp.IndexOf("_s", StringComparison.Ordinal);
            if (seedIndex > 0)
                stamp = stamp[..seedIndex];
            if (DateTime.TryParseExact(stamp, "yyyyMMdd_HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                item.CreatedAt = parsed;
        }
        var thumbnailSource = isVideo ? VideoPreviewPath(path) : path;
        if (File.Exists(thumbnailSource))
        {
            try { item.Thumbnail = GenerationItem.CreateThumbnail(thumbnailSource); } catch { }
        }
        return item;
    }

    private static bool IsVideoFile(string path)
    {
        var extension = Path.GetExtension(path);
        return extension.Equals(".webm", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".avi", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".webp", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase);
    }

    private static string VideoPreviewPath(string path)
        => Path.ChangeExtension(path, null) + "_preview.png";

    private static Bitmap? LoadPreview(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return new Bitmap(stream);
        }
        catch
        {
            return null;
        }
    }

    private static string JoinPrompt(string first, string second)
    {
        var a = first.Trim();
        var b = second.Trim();
        if (a.Length == 0)
            return b;
        if (b.Length == 0)
            return a;
        return a + ", " + b;
    }

    private void AppendLog(string line)
    {
        // Движок перерисовывает прогресс через "\r": каждая часть — отдельная строка.
        var raw = AnsiRegex.Replace(line ?? "", "");
        foreach (var chunk in raw.Split('\r'))
        {
            var text = chunk.Trim();
            if (text.Length == 0)
                continue;

            if (TryUpdateProgress(text))
                continue;

            // Прогресс-бары движка не засоряют журнал.
            if (text.StartsWith("|", StringComparison.Ordinal))
                continue;

            AppendLogLine(text);
        }
    }

    private bool TryUpdateProgress(string text)
    {
        var matches = ProgressRegex.Matches(text);
        if (matches.Count == 0)
            return false;

        var match = matches[matches.Count - 1];
        if (!int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var current)
            || !int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var total)
            || total <= 0)
            return false;

        var info = match.Groups[3].Value.Trim();
        if (info.Length > 80)
            info = info[..80] + "…";

        ProgressPercent = current * 100.0 / total;
        ProgressText = "Шаг " + current.ToString(CultureInfo.InvariantCulture)
            + "/" + total.ToString(CultureInfo.InvariantCulture)
            + (info.Length > 0 ? " · " + info : "");
        return true;
    }

    private void AppendLogLine(string text)
    {
        if (text.Length > 400)
            text = text[..400] + "…";

        var formatted = "[" + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "] " + text;
        _logLines.Add(formatted);
        while (_logLines.Count > 200)
            _logLines.RemoveAt(0);
        LastLog = text;
    }

    public void Persist() => SaveSettings();

    public void Shutdown()
    {
        if (IsGenerating)
            Cancel();
        SaveSettings();
    }

    private void SaveHistory() => SettingsService.SaveHistory(_history.Select(h => h.Path));

    private void SaveSettings() => SettingsService.Save(new AppSettings
    {
        Mode = Mode,
        ModelPath = ModelPath,
        LoraPath = LoraPath,
        VaePath = VaePath,
        OutputDirectory = OutputDirectory,
        Prompt = Prompt,
        NegativePrompt = NegativePrompt,
        Pose = Pose,
        Steps = Steps,
        Cfg = Cfg,
        Width = Width,
        Height = Height,
        Seed = Seed,
        LoraWeight = LoraWeight,
        InitImagePath = InitImagePath,
        InitImageStrength = InitImageStrength,
        MaskPath = MaskPath,
        OutfitPrompt = OutfitPrompt,
        EmotionPrompt = EmotionPrompt,
        UseLora = UseLora,
        RandomSeed = RandomSeed,
        VideoModelPath = VideoModelPath,
        VideoTextEncoderPath = VideoTextEncoderPath,
        VideoVaePath = VideoVaePath,
        VideoInitImagePath = VideoInitImagePath,
        VideoEndImagePath = VideoEndImagePath,
        VideoClipVisionPath = VideoClipVisionPath,
        VideoOutputDirectory = VideoOutputDirectory,
        VideoPrompt = VideoPrompt,
        VideoNegativePrompt = VideoNegativePrompt,
        VideoSteps = VideoSteps,
        VideoCfg = VideoCfg,
        VideoWidth = VideoWidth,
        VideoHeight = VideoHeight,
        VideoFrames = VideoFrames,
        VideoFps = VideoFps,
        VideoSeed = VideoSeed,
        VideoRandomSeed = VideoRandomSeed
    });

    private void SetText(ref string field, string value, [CallerMemberName] string? name = null)
    {
        if (string.Equals(field, value, StringComparison.Ordinal))
            return;
        field = value;
        OnPropertyChanged(name);
        Refresh();
    }

    private void SetNumber(ref double field, double value, double fallback, double min, double max, [CallerMemberName] string? name = null)
    {
        if (double.IsNaN(value))
            value = fallback;
        value = Math.Min(max, Math.Max(min, value));
        if (Math.Abs(field - value) < 0.0001)
            return;
        field = value;
        OnPropertyChanged(name);
        Refresh();
    }

    private void SetFlag(ref bool field, bool value, [CallerMemberName] string? name = null)
    {
        if (field == value)
            return;
        field = value;
        OnPropertyChanged(name);
        Refresh();
    }

    private void Refresh()
    {
        ClearInitImageCommand.RaiseCanExecuteChanged();
        ClearMaskCommand.RaiseCanExecuteChanged();
        ClearVaeCommand.RaiseCanExecuteChanged();
        GenerateCommand.RaiseCanExecuteChanged();
        GenerateVideoCommand.RaiseCanExecuteChanged();
        SelectPhotoModeCommand.RaiseCanExecuteChanged();
        SelectVideoModeCommand.RaiseCanExecuteChanged();
        ContinueCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(CanGenerate));
        OnPropertyChanged(nameof(CanGenerateVideo));
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
