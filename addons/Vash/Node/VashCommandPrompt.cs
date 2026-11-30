using Godot;
using System;

namespace Vash.Node;

[GlobalClass]
public partial class VashCommandPrompt : LineEdit
{
    [Signal] public delegate void CommandSubmittedEventHandler(string command);

    private readonly System.Collections.Generic.List<string> _history = [];
    private int _historyIndex = -1;

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.All;
        TextSubmitted += OnTextSubmitted;
    }

    private void OnTextSubmitted(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            Clear();
            return;
        }

        if (_history.Count == 0 || _history[^1] != text)
            _history.Add(text);
        _historyIndex = _history.Count;

        Clear();

        if (!VashParser.Execute(text))
        {
            EmitSignal(SignalName.CommandSubmitted, $"[color=red]Syntax error: unmatched quote or trailing backslash.[/color]");
        }

        CallDeferred(Control.MethodName.GrabFocus);
    }

    
    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true } key)
        {
            if (key.Keycode == Key.Up && _history.Count > 0)
            {
                _historyIndex = Math.Max(0, _historyIndex - 1);
                Text = _history[_historyIndex];
                CaretColumn = Text.Length;
                AcceptEvent();
            }
            else if (key.Keycode == Key.Down && _history.Count > 0)
            {
                _historyIndex = Math.Min(_history.Count, _historyIndex + 1);
                Text = _historyIndex < _history.Count ? _history[_historyIndex] : "";
                CaretColumn = Text.Length;
                AcceptEvent();
            }
            else if (key.Keycode == Key.Escape)
            {
                Clear();
                AcceptEvent();
            }
        }
    }
}