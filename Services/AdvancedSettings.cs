using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace SdCliAvaloniaAmd;

public enum SdCliOptionKind
{
    Flag,
    Text,
    Integer,
    Float,
    Enum
}

public sealed record SdCliOption(
    string Group,
    string Name,
    string? Short,
    SdCliOptionKind Kind,
    IReadOnlyList<string>? Choices,
    string Description,
    bool Repeatable);

/// <summary>
/// Дополнительные параметры sd-cli, которых нет в основной панели.
/// Хранятся отдельно в ~/.config/sd-cli/advanced.json и добавляются в конец
/// командной строки движка (последнее значение побеждает).
/// </summary>
public sealed class AdvancedSettings
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    /// <summary>
    /// Главный выключатель. Если false, все переопределения игнорируются
    /// и генерируются только значения из основной панели.
    /// </summary>
    public bool Enabled { get; set; } = true;

    public string RawArgs { get; set; } = "";

    public static string FilePath => Path.Combine(SettingsService.SettingsFolder, "advanced.json");

    public IReadOnlyDictionary<string, string> Values => _values;

    public bool IsEmpty => _values.Count == 0 && string.IsNullOrWhiteSpace(RawArgs);

    public int Count => _values.Count;

    public string? Get(string name)
        => _values.TryGetValue(name, out var value) ? value : null;

    public void Set(string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            _values.Remove(name);
        else
            _values[name] = value.Trim();
    }

    public void Clear()
    {
        _values.Clear();
        RawArgs = "";
    }

    public void CopyFrom(AdvancedSettings other)
    {
        _values.Clear();
        foreach (var pair in other._values)
            _values[pair.Key] = pair.Value;
        RawArgs = other.RawArgs;
        Enabled = other.Enabled;
    }

    public static AdvancedSettings Load()
    {
        var result = new AdvancedSettings();
        try
        {
            if (!File.Exists(FilePath))
                return result;

            var state = JsonSerializer.Deserialize<State>(File.ReadAllText(FilePath));
            if (state is null)
                return result;

            foreach (var pair in state.Values)
            {
                if (!string.IsNullOrWhiteSpace(pair.Key) && !string.IsNullOrWhiteSpace(pair.Value))
                    result._values[pair.Key] = pair.Value;
            }

            result.RawArgs = state.Raw ?? "";
            result.Enabled = state.Enabled;
        }
        catch
        {
            // Повреждённый файл не должен мешать запуску.
        }

        return result;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsService.SettingsFolder);
            var state = new State
            {
                Values = new Dictionary<string, string>(_values, StringComparer.Ordinal),
                Raw = RawArgs ?? "",
                Enabled = Enabled
            };
            File.WriteAllText(
                FilePath,
                JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Сохранение не должно ронять приложение.
        }
    }

    /// <summary>Готовый список токенов для ProcessStartInfo.ArgumentList.</summary>
    public List<string> BuildArguments()
    {
        var args = new List<string>();
        if (!Enabled)
            return args;

        foreach (var option in SdCliCatalog.All)
        {
            if (!_values.TryGetValue(option.Name, out var raw) || string.IsNullOrWhiteSpace(raw))
                continue;

            if (option.Kind == SdCliOptionKind.Flag)
            {
                if (raw != "0")
                    args.Add("--" + option.Name);
                continue;
            }

            var pieces = option.Repeatable
                ? raw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : new[] { raw.Trim() };

            foreach (var piece in pieces)
            {
                if (piece.Length == 0)
                    continue;
                args.Add("--" + option.Name);
                args.Add(piece);
            }
        }

        args.AddRange(SplitRawArguments(RawArgs));
        return args;
    }

    public string Describe()
    {
        var args = BuildArguments();
        if (args.Count == 0)
            return "";

        var text = string.Join(" ", args.Select(Quote));
        return text.Length <= 320 ? text : text[..317] + "...";
    }

    private static string Quote(string value)
    {
        if (value.Length > 0 && value.IndexOfAny(new[] { ' ', '\t', '"' }) < 0)
            return value;
        return "\"" + value.Replace("\"", "\\\"") + "\"";
    }

    public static bool IsValidNumber(SdCliOptionKind kind, string text, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(text))
            return true;

        if (kind == SdCliOptionKind.Integer)
        {
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                return true;
            error = "ожидается целое число";
            return false;
        }

        if (kind == SdCliOptionKind.Float)
        {
            if (double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                return true;
            error = "ожидается число";
            return false;
        }

        return true;
    }

    /// <summary>Разбивает строку на аргументы с поддержкой кавычек.</summary>
    public static List<string> SplitRawArguments(string text)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
            return result;

        var current = new StringBuilder();
        var quote = '\0';
        var escaped = false;

        foreach (var ch in text)
        {
            if (escaped)
            {
                current.Append(ch);
                escaped = false;
                continue;
            }

            if (ch == '\\' && quote != '\'')
            {
                escaped = true;
                continue;
            }

            if (quote != '\0')
            {
                if (ch == quote)
                    quote = '\0';
                else
                    current.Append(ch);
                continue;
            }

            if (ch == '"' || ch == '\'')
            {
                quote = ch;
                continue;
            }

            if (char.IsWhiteSpace(ch))
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }

            current.Append(ch);
        }

        if (current.Length > 0)
            result.Add(current.ToString());

        return result;
    }

    private sealed class State
    {
        public Dictionary<string, string> Values { get; set; } = new(StringComparer.Ordinal);
        public string Raw { get; set; } = "";
        public bool Enabled { get; set; } = true;
    }
}
