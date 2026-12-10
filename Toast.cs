using Godot;
using MegaCrit.Sts2.Core.Nodes;
using Sts2Ui;

namespace Sts2LogShare;

/// <summary>
/// A short framed message at the top of the screen, about full logs, in the shared look (src/Shared/Ui.cs).
/// Same layout as Ui.Toast, but one reused message that a newer one replaces, hidden by <see cref="Tick"/>.
/// </summary>
internal static class Toast
{
    private static CanvasLayer? _layer;
    private static Label? _label;
    private static double _hideAt;

    internal static void Show(string text, double seconds = 6)
    {
        if (!ModMenuPage.ShowMessages) return;
        try
        {
            var host = NGame.Instance;
            if (host is null) return;
            if (_layer is null || !GodotObject.IsInstanceValid(_layer))
            {
                _layer = new CanvasLayer { Layer = 120, Name = "Sts2LogShareToast" };
                // The theme carries the game's font for the language, Chinese included.
                var place = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = Ui.Theme };
                place.SetAnchorsPreset(Control.LayoutPreset.TopWide);
                place.OffsetTop = 96;
                var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(480, 0) };
                _label = Ui.Text(text);
                _label.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
                _label.AutowrapMode = TextServer.AutowrapMode.Off;
                panel.AddChild(_label);
                place.AddChild(panel);
                _layer.AddChild(place);
                host.AddChild(_layer);
            }
            _label!.Text = text;
            _layer.Visible = true;
            _hideAt = Time.GetTicksMsec() / 1000.0 + seconds;
        }
        catch (Exception ex) { Main.Logger.Warn($"Could not show a message: {ex.Message}"); }
    }

    internal static void Tick(double now)
    {
        if (_layer is not null && GodotObject.IsInstanceValid(_layer) && _layer.Visible && now >= _hideAt)
            _layer.Visible = false;
    }
}
