using System;
using System.IO;
using Avalonia.Media.Imaging;

namespace SdCliAvaloniaAmd;

public sealed class GenerationItem
{
    public string Path { get; set; } = "";
    public string Prompt { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public Bitmap? Thumbnail { get; set; }
    public bool IsVideo { get; set; }

    public string Title => (IsVideo ? "vid_" : "gen_") + CreatedAt.ToString("HHmmss");
    public string TimeText => CreatedAt.ToString("dd.MM  HH:mm");

    public static Bitmap? CreateThumbnail(string path, int decodeWidth = 110)
    {
        using var stream = File.OpenRead(path);
        return Bitmap.DecodeToWidth(stream, decodeWidth);
    }
}
