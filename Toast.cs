using Godot;
using MegaCrit.Sts2.Core.Nodes;
using Sts2Loc;

namespace Sts2LogShare;

/// <summary>A short line of text at the top of the screen, about full logs.</summary>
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
                _label = new Label
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    AnchorLeft = 0f, AnchorRight = 1f, OffsetTop = 24f, OffsetBottom = 80f,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                _label.AddThemeFontSizeOverride("font_size", 28);
                _label.AddThemeColorOverride("font_outline_color", Colors.Black);
                _label.AddThemeConstantOverride("outline_size", 8);
                L.Font(_label);   // the default theme font has no Chinese glyphs
                _layer.AddChild(_label);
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
