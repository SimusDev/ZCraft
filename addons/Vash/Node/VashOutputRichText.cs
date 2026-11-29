using Godot;

namespace Vash.Node;

[GlobalClass]
public partial class VashOutputRichText : RichTextLabel
{
    [Export] public bool AutoScroll { get; set; } = true;

    public override void _Ready()
    {
        BbcodeEnabled = true;
        ScrollActive = true;
        ScrollFollowing = true;
        FitContent = false;
        SelectionEnabled = true;

        VashOutput.MessageAdded += OnMessageAdded;
    }

    public override void _ExitTree()
    {
        VashOutput.MessageAdded -= OnMessageAdded;
    }

    private void OnMessageAdded(string message)
    {
        if (message == null)
        {
            Clear();
            return;
        }

        AppendText(message);

        if (AutoScroll && !ScrollFollowing)
            ScrollToLine(GetLineCount());
    }
}