using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: cockpit panel, radar readouts, cooldown rows, droop.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{


  // The pause dialogs (Esc leave, F1 team) release the
  // mouse while they are up; when one closes back into a
  // live duel the capture must return on its own (owner,
  // 2026-11-18: after picking a leader on the F1 screen
  // the mouse stayed free until he clicked the game). The
  // click that closes a dialog lands while the tree is
  // still paused, so play input's click-to-capture branch
  // never sees it - the Hidden handlers restore it here.
  // Leaving the match sets the mode itself afterwards.
  private void RecaptureMouse()
  {
    if (this._test || this._labOpen || this._playerDead)
    {
      return;
    }

    Input.MouseMode = Input.MouseModeEnum.Captured;
  }

  // Rows for the team screen, in slot order.
  private System.Collections.Generic.List<(string Name, float HpFrac, bool Dead, bool Leader, int Slot)> TeamRows()
  {
    var rows = new System.Collections.Generic.List<(string Name, float HpFrac, bool Dead, bool Leader, int Slot)>();
    foreach (var m in this.TeamMembers())
    {
      rows.Add((m.Spec.Name, m.Spec.MaxHp > 0f ? m.Hp / m.Spec.MaxHp : 0f, m.Dead, m.Slot == this._leaderSlot, m.Slot));
    }

    rows.Sort((x, y) => x.Slot.CompareTo(y.Slot));
    return rows;
  }

  private static readonly Color CdNormal = new Color(0.95f, 0.8f, 0.3f);
  private static readonly Color CdDead = new Color(0.45f, 0.12f, 0.1f);
  private static readonly Color CdDeny = new Color(1f, 0.16f, 0.1f);
  private static readonly Color CdLabelNormal = new Color(0.9f, 0.9f, 0.9f, 0.9f);
  private static readonly Color CdLabelDead = new Color(1f, 0.4f, 0.32f);

  // One cooldown row's state: value, destroyed color, denied flash.
  private void UpdateCdRow(ProgressBar bar, Label lab, float value,
      bool destroyed, float denyT)
  {
    bar.Value = destroyed ? 0f : value;
    var fg = bar.GetThemeStylebox("fill") as StyleBoxFlat;
    if (fg != null)
    {
      if (denyT > 0f)
      {
        fg.BgColor = Mathf.Sin((float)this._simT * DenyFlashFrequency) > 0f ? CdDeny : CdDead;
      }
      else if (destroyed)
      {
        fg.BgColor = CdDead;
      }
      else
      {
        fg.BgColor = CdNormal;
      }
    }
    lab.AddThemeColorOverride("font_color", destroyed ? CdLabelDead : CdLabelNormal);
  }

  // Live play only (called from the live tail of the frame
  // dispatcher): when CheckMissionEnd has ended the
  // mission, put the end screen up - pause the sim, free
  // the mouse. Before 2026-11-29 nothing consumed
  // _missionDone in live play at all.
  private void ShowMissionEndIfDone()
  {
    if (!this._missionDone || this._endDialog == null || this._endDialog.Visible)
    {
      return;
    }

    Input.MouseMode = Input.MouseModeEnum.Visible;
    this.GetTree().Paused = true;
    this._endDialog.Open(this._missionWon);
  }

  private void OnLeaveConfirmed()
  {
    this.GetTree().Paused = false;
    Input.MouseMode = Input.MouseModeEnum.Visible;
    if (FlowMain.FromFlow)
    {
      FlowMain.StartScreen = FlowMain.FlowScreen.None; // back to the front door
      this.GetTree().ChangeSceneToFile(Paths.FlowScene);
    }
    else
    {
      this.GetTree().Quit();
    }
  }

  // Project the active target's capsule to a screen box for
  // the TargetFrame overlay. Hidden when there is no living
  // active target, when it is behind the camera, or when the
  // HUD is down (lab open / panels hidden). The marker is
  // NOT range-gated: finding the selected enemy across the
  // map is its whole point.
  private void UpdateTargetFrame()
  {
    if (this._targetFrame == null)
    {
      return;
    }

    bool show = this._panelHealth.Visible && !this._labOpen && this._cam != null;
    RiderWalker w = null; RiderSpec spec = null; bool dead = true;
    var tlist = this.OpposingTargets();
    if (tlist.Count > 0)
    {
      this.PickTargetIdx(tlist);
      var t = tlist[this._targetIdx];
      w = t.W; spec = t.Spec; dead = t.Dead;
    }
    if (!show || w == null || spec == null || dead) { this._targetFrame.Show = false; this._targetFrame.QueueRedraw(); return; }
    var org = w.RootPos;
    float r = spec.Radius, hgt = spec.Height;
    var vp = this.GetViewport().GetVisibleRect().Size;
    float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
    for (int i = 0; i < 8; i++)
    {
      var corner = new Vector3(
          org.X + ((i & 1) == 0 ? -r : r),
          org.Y + ((i & 4) == 0 ? 0f : hgt),
          org.Z + ((i & 2) == 0 ? -r : r));
      if (this._cam.IsPositionBehind(corner)) { this._targetFrame.Show = false; this._targetFrame.QueueRedraw(); return; }
      var sp = this._cam.UnprojectPosition(corner);
      minX = Mathf.Min(minX, sp.X); maxX = Mathf.Max(maxX, sp.X);
      minY = Mathf.Min(minY, sp.Y); maxY = Mathf.Max(maxY, sp.Y);
    }
    const float OffscreenMargin = 40f;
    if (maxX < -OffscreenMargin || minX > vp.X + OffscreenMargin || maxY < -OffscreenMargin || minY > vp.Y + OffscreenMargin)
    { this._targetFrame.Show = false; this._targetFrame.QueueRedraw(); return; }
    float pad = TargetFramePad;
    this._targetFrame.Box = new Rect2(
            Mathf.Clamp(minX - pad, TargetFrameScreenMargin, vp.X - TargetFrameScreenMargin), Mathf.Clamp(minY - pad, TargetFrameTopMargin,
              vp.Y - TargetFrameScreenMargin),
            Mathf.Clamp(maxX + pad, TargetFrameScreenMargin, vp.X - TargetFrameScreenMargin) - Mathf.Clamp(minX - pad, TargetFrameScreenMargin,
              vp.X - TargetFrameScreenMargin),
            Mathf.Clamp(maxY + pad, TargetFrameScreenMargin, vp.Y - TargetFrameScreenMargin) - Mathf.Clamp(minY - pad, TargetFrameTopMargin,
              vp.Y - TargetFrameScreenMargin));
    this._targetFrame.Show = true;
    this._targetFrame.QueueRedraw();
  }

  // Team-command feed (owner, 2026-11-21): the only lines it
  // ever shows are the orders the player gives the team
  // (SHIFT+1..5, written from the input handler). Combat events,
  // part breaks and leader changes do NOT write here - that
  // feed was removed on 2026-11-20 and stays removed.
  private void AddFeed(string text)
  {
    this._feed.Add((text, FeedLifetimeSeconds));
    while (this._feed.Count > FeedMaxLines)
    {
      this._feed.RemoveAt(0);
    }
    // Every order announces itself (owner, 2026-11-24):
    // posting a line is what makes the feed visible -
    // a reset used to hide the label for good, and no
    // live path ever showed it again, so orders after
    // an R went nowhere visible.
    if (this._feedLabel != null)
    {
      this._feedLabel.Visible = true;
    }
  }


}
