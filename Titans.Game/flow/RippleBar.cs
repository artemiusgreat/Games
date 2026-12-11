using Godot;
using Titans.Definitions;

namespace Titans;

// Shared look + procedural art for the front-end flow screens.
// Palette: deep navy panels, steel borders, champagne-gold headers -
// the storefront of the game, matching the RiderLab console.

// The loading indicator (owner, 2026-11-13): a track line
// with end ticks and a bright gold segment that sweeps
// left to right and back on a timer - a ripple, no text.
// Redraws only while actually on screen.
public partial class RippleBar : Control
{

  private double T;

  public RippleBar()
  {
    this.MouseFilter = MouseFilterEnum.Ignore;
  }

  public override void _Process(double delta)
  {
    if (!this.IsVisibleInTree())
    {
      return;
    }

    this.T += delta;
    this.QueueRedraw();
  }

  public override void _Draw()
  {
    float w = this.Size.X, midY = this.Size.Y * 0.5f;
    var track = GameTheme.RippleBar.TrackColor;
    this.DrawLine(new Vector2(0, midY), new Vector2(w, midY), track, GameTheme.RippleBar.TrackWidth, true);
    this.DrawLine(new Vector2(0, midY - GameTheme.RippleBar.TickHalfHeight), new Vector2(0, midY + GameTheme.RippleBar.TickHalfHeight), track,
      GameTheme.RippleBar.TrackWidth, true);
    this.DrawLine(new Vector2(w, midY - GameTheme.RippleBar.TickHalfHeight), new Vector2(w, midY + GameTheme.RippleBar.TickHalfHeight), track,
      GameTheme.RippleBar.TrackWidth, true);
    // Ping-pong phase with eased ends (smoothstep of a sine).
    float ph = (Mathf.Sin((float)this.T * GameTheme.RippleBar.SweepSpeed) + 1f) * 0.5f;
    ph = ph * ph * (3f - 2f * ph);
    float segW = w * GameTheme.RippleBar.SegmentFraction;
    float x = ph * (w - segW);
    var gold = GameTheme.FlowUi.Gold;
    this.DrawLine(new Vector2(x, midY), new Vector2(x + segW, midY), new Color(gold, GameTheme.RippleBar.GlowAlpha), GameTheme.RippleBar.GlowWidth, true);
    this.DrawLine(new Vector2(x, midY), new Vector2(x + segW, midY), gold, GameTheme.RippleBar.CoreWidth, true);
  }
}
