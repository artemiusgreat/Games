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
  public const float TrackWidth = 2f;
  public const float TickHalfHeight = 5f;
  public const float GlowWidth = 7f;
  public const float GlowAlpha = 0.22f;
  public const float CoreWidth = 2.5f;
  public const float SegmentFraction = 0.34f;
  public const float SweepSpeed = 1.9f;
  public static readonly Color TrackColor = new(0.45f, 0.52f, 0.60f, 0.35f);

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
    var track = TrackColor;
    this.DrawLine(new Vector2(0, midY), new Vector2(w, midY), track, TrackWidth, true);
    this.DrawLine(new Vector2(0, midY - TickHalfHeight), new Vector2(0, midY + TickHalfHeight), track, TrackWidth, true);
    this.DrawLine(new Vector2(w, midY - TickHalfHeight), new Vector2(w, midY + TickHalfHeight), track, TrackWidth, true);
    // Ping-pong phase with eased ends (smoothstep of a sine).
    float ph = (Mathf.Sin((float)this.T * SweepSpeed) + 1f) * 0.5f;
    ph = ph * ph * (3f - 2f * ph);
    float segW = w * SegmentFraction;
    float x = ph * (w - segW);
    var gold = GameTheme.FlowUi.Gold;
    this.DrawLine(new Vector2(x, midY), new Vector2(x + segW, midY), new Color(gold, GlowAlpha), GlowWidth, true);
    this.DrawLine(new Vector2(x, midY), new Vector2(x + segW, midY), gold, CoreWidth, true);
  }
}
