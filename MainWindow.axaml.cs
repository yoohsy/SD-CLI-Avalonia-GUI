using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using SdCliAvaloniaAmd.ViewModels;

namespace SdCliAvaloniaAmd;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = new MainViewModel();
        DataContext = _viewModel;
        DialogService.Current = new DialogService(this);

        Closing += (_, _) => _viewModel.Shutdown();
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Visual source &&
            (source is Button || source.FindAncestorOfType<Button>() is not null))
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        BeginMoveDrag(e);
    }

    private void Minimize_Click(object? sender, RoutedEventArgs e)
        => WindowState = WindowState.Minimized;

    private void Maximize_Click(object? sender, RoutedEventArgs e)
        => ToggleMaximize();

    private void Close_Click(object? sender, RoutedEventArgs e)
        => Close();

    private void ToggleMaximize()
        => WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;

    private void ResizeHandle_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control control || control.Tag is not string tag)
            return;

        WindowEdge? edge = tag switch
        {
            "North" => WindowEdge.North,
            "South" => WindowEdge.South,
            "West" => WindowEdge.West,
            "East" => WindowEdge.East,
            "NorthWest" => WindowEdge.NorthWest,
            "NorthEast" => WindowEdge.NorthEast,
            "SouthWest" => WindowEdge.SouthWest,
            "SouthEast" => WindowEdge.SouthEast,
            _ => null
        };

        if (edge is not null)
            BeginResizeDrag(edge.Value, e);
    }

    private void DropTarget_DragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Formats.Contains(DataFormat.File)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void ModelDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetModelPath);

    private void LoraDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetLoraPath);

    private void VaeDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetVaePath);

    private void InitImageDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetInitImagePath);

    private void OutputDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetOutputDirectory);

    private void VideoModelDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetVideoModelPath);

    private void VideoEncoderDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetVideoTextEncoderPath);

    private void VideoVaeDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetVideoVaePath);

    private void VideoInitImageDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetVideoInitImagePath);

    private void VideoEndImageDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetVideoEndImagePath);

    private void VideoClipVisionDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetVideoClipVisionPath);

    private void VideoOutputDrop(object? sender, DragEventArgs e)
        => HandleDrop(e, _viewModel.SetVideoOutputDirectory);

    private static void HandleDrop(DragEventArgs e, Action<string> apply)
    {
        var path = FirstLocalPath(e);
        if (path is not null)
            apply(path);
        e.Handled = true;
    }

    private static string? FirstLocalPath(DragEventArgs e)
    {
        return (e.DataTransfer.TryGetFiles() ?? Array.Empty<IStorageItem>())
            .Select(file => file.TryGetLocalPath())
            .FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));
    }

    private void HistoryList_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as ListBox)?.SelectedItem is GenerationItem item)
            _viewModel.OpenHistoryCommand.Execute(item);
    }

    private async void Advanced_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            var window = new AdvancedWindow(_viewModel.Advanced);
            await window.ShowDialog(this);
        }
        catch (Exception ex)
        {
            // Окно параметров не должно ронять основное приложение, но ошибку
            // нужно сохранить, иначе проблему невозможно диагностировать.
            try
            {
                Directory.CreateDirectory(SettingsService.SettingsFolder);
                File.AppendAllText(
                    Path.Combine(SettingsService.SettingsFolder, "crash.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] AdvancedWindow: {ex}\n\n");
            }
            catch
            {
                // Логирование не должно ронять приложение.
            }
        }
    }
}
