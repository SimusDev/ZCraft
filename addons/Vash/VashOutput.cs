using System;
using System.Collections.Generic;
using System.Text;
using Godot;

namespace Vash;

public static class VashOutput
{
    private const int MaxLines = 2000;

    private static readonly List<string> _lines = new(MaxLines);
    private static readonly object _lock = new();
    public static event Action<string> MessageAdded;

    public static bool EchoGodot = true;
    public static bool EchoMode = true;

    public static int LineCount
    {
        get { lock (_lock) return _lines.Count; }
    }

    public static void Print(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        foreach (var line in text.Split('\n'))
            PushLine(line);
        if (EchoGodot) GD.PrintRich("[Vash] " + text);
        MessageAdded?.Invoke(text);
    }

    public static void Println(string text) => Print((text ?? "") + "\n");

    private static void PushLine(string line)
    {
        lock (_lock)
        {
            _lines.Add(line);
            if (_lines.Count > MaxLines)
                _lines.RemoveRange(0, _lines.Count - MaxLines);
        }
    }

    public static string GetLine(int idx)
    {
        lock (_lock)
        {
            if (_lines.Count == 0) return null;
            int i = idx < 0 ? _lines.Count + idx : idx;
            if (i < 0 || i >= _lines.Count) return null;
            return _lines[i];
        }
    }

    public static string GetLineOrEmpty(int idx) => GetLine(idx) ?? string.Empty;

    public static IReadOnlyList<string> GetLines(int from, int count)
    {
        lock (_lock)
        {
            if (from < 0) from = Math.Max(0, _lines.Count + from);
            if (from >= _lines.Count || count <= 0) return Array.Empty<string>();
            int take = Math.Min(count, _lines.Count - from);
            return _lines.GetRange(from, take);
        }
    }

    public static string Text
    {
        get
        {
            lock (_lock)
            {
                var sb = new StringBuilder();
                foreach (var l in _lines) sb.Append(l).Append('\n');
                return sb.ToString();
            }
        }
    }

    public static void Clear()
    {
        lock (_lock) _lines.Clear();
        MessageAdded?.Invoke(null);
    }
}