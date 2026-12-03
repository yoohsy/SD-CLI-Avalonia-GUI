using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SdCliAvaloniaAmd;

public interface IDialogService
{
    Task<string?> PickFileAsync(string title, string currentPath, params string[] extensions);
    Task<string?> PickFolderAsync(string title, string currentPath);
}

public sealed class DialogService : IDialogService
{
    private readonly TopLevel _topLevel;

    public DialogService(TopLevel topLevel) => _topLevel = topLevel;

    public static IDialogService? Current { get; set; }

    public async Task<string?> PickFileAsync(string title, string currentPath, params string[] extensions)
    {
        var patterns = extensions.Select(ext => "*" + ext).ToList();
        var fileTypes = new List<FilePickerFileType>
        {
            new("Поддерживаемые файлы") { Patterns = patterns },
            FilePickerFileTypes.All
        };

        var options = new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = fileTypes
        };

        var start = await TryGetStartFolder(currentPath);
        if (start is not null)
            options.SuggestedStartLocation = start;

        var files = await _topLevel.StorageProvider.OpenFilePickerAsync(options);
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> PickFolderAsync(string title, string currentPath)
    {
        var options = new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false
        };

        var start = await TryGetStartFolder(currentPath);
        if (start is not null)
            options.SuggestedStartLocation = start;

        var folders = await _topLevel.StorageProvider.OpenFolderPickerAsync(options);
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    private async Task<IStorageFolder?> TryGetStartFolder(string currentPath)
    {
        var folder = currentPath;
        if (!string.IsNullOrWhiteSpace(folder) && File.Exists(folder))
            folder = Path.GetDirectoryName(folder) ?? "";

        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            return null;

        try
        {
            return await _topLevel.StorageProvider.TryGetFolderFromPathAsync(folder);
        }
        catch
        {
            return null;
        }
    }
}
