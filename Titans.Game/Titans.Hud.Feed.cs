using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: cockpit panel, radar readouts, cooldown rows, droop.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  // The radar's weapon-reach filter (owner, 2026-11-30;
  // corrected 2026-12-05): the longest Range in the
  // SELECTED weapon group - the weapon in hand, not the
  // longest fitted. With an LRM fitted but the lasers
  // selected, contacts beyond laser reach stay off the
  // radar. Zero when the group is empty.
  private float WeaponReach()
  {
    if (this.Groups.Count == 0)
    {
      return 0f;
    }

    float reach = 0f;
    var grp = this.Groups[Mathf.Clamp(this.WeaponSel, 0, this.Groups.Count - 1)];
    foreach (var g in grp.Guns)
    {
      reach = Mathf.Max(reach, g.Def.Range);
    }

    return reach;
  }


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
    if (this.Test || this.LabOpen || this.PlayerDead)
    {
      return;
    }

    Input.MouseMode = Input.MouseModeEnum.Captured;
  }

  // Rows for the team screen, in slot order.
  private List<(string Name, float HpFrac, bool Dead, bool Leader, int Slot)> TeamRows()
  {
    var rows = new List<(string Name, float HpFrac, bool Dead, bool Leader, int Slot)>();
    foreach (var m in this.TeamMembers())
    {
      rows.Add((m.Spec.Name, m.Spec.MaxHp > 0f ? (m.Hp + m.Shield) / (m.Spec.MaxHp + m.Spec.ShieldCapacity) : 0f, m.Dead, m.Slot == this.LeaderSlot, m.Slot));
    }

    rows.Sort((x, y) => x.Slot.CompareTo(y.Slot));
    return rows;
  }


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
        fg.BgColor = Mathf.Sin((float)this.SimT * GameTheme.Hud.DenyFlashFrequency) > 0f ? GameTheme.Hud.CdDeny : GameTheme.Hud.CdDead;
      }
      else if (destroyed)
      {
        fg.BgColor = GameTheme.Hud.CdDead;
      }
      else
      {
        // Blue unless recharging (owner, 2026-12-14): a
        // full bar is ready and reads blue (the shield
        // blue); while the cooldown refills it stays red.
        // The fill fraction is exactly 1 when ready - the
        // remaining cooldown clamps at zero.
        fg.BgColor = value >= 1f ? GameTheme.Hud.CdReady : GameTheme.Hud.CdCharging;
      }
    }
    SetHudLabelColor(lab, destroyed ? GameTheme.Hud.CdLabelDead : GameTheme.Hud.CdLabelNormal);
  }

  // Live play only (called from the live tail of the frame
  // dispatcher): when CheckMissionEnd has ended the
  // mission, put the end screen up - pause the sim, free
  // the mouse. Before 2026-11-29 nothing consumed
  // MissionDone in live play at all.
  private void ShowMissionEndIfDone()
  {
    if (!this.MissionDone || this.EndDialog == null || this.EndDialog.Visible)
    {
      return;
    }

    Input.MouseMode = Input.MouseModeEnum.Visible;
    this.GetTree().Paused = true;
    this.EndDialog.Open(this.MissionWon);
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
    if (this.CurrentTargetFrame == null)
    {
      return;
    }

    bool show = this.PanelHealth.Visible && !this.LabOpen && this.Cam != null;
    RiderWalker w = null; RiderSpec spec = null; bool dead = true;
    var tlist = this.OpposingTargets();
    if (tlist.Count > 0)
    {
      this.PickTargetIdx(tlist);
      var t = tlist[this.TargetIdx];
      w = t.W; spec = t.Spec; dead = t.Dead;
    }
    if (!show || w == null || spec == null || dead) { this.CurrentTargetFrame.Show = false; this.CurrentTargetFrame.QueueRedraw(); return; }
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
      if (this.Cam.IsPositionBehind(corner)) { this.CurrentTargetFrame.Show = false; this.CurrentTargetFrame.QueueRedraw(); return; }
      var sp = this.Cam.UnprojectPosition(corner);
      minX = Mathf.Min(minX, sp.X); maxX = Mathf.Max(maxX, sp.X);
      minY = Mathf.Min(minY, sp.Y); maxY = Mathf.Max(maxY, sp.Y);
    }
    if (maxX < -GameTheme.Target.OffscreenMargin || minX > vp.X + GameTheme.Target.OffscreenMargin || maxY < -GameTheme.Target.OffscreenMargin || minY > vp.Y
      + GameTheme.Target.OffscreenMargin)
    { this.CurrentTargetFrame.Show = false; this.CurrentTargetFrame.QueueRedraw(); return; }
    float pad = GameTheme.Target.TargetFramePad;
    this.CurrentTargetFrame.Box = new Rect2(
            Mathf.Clamp(minX - pad, GameTheme.Target.TargetFrameScreenMargin, vp.X - GameTheme.Target.TargetFrameScreenMargin), Mathf.Clamp(minY - pad,
              GameTheme.Target.TargetFrameTopMargin,
              vp.Y - GameTheme.Target.TargetFrameScreenMargin),
            Mathf.Clamp(maxX + pad, GameTheme.Target.TargetFrameScreenMargin, vp.X - GameTheme.Target.TargetFrameScreenMargin) - Mathf.Clamp(minX - pad,
              GameTheme.Target.TargetFrameScreenMargin,
              vp.X - GameTheme.Target.TargetFrameScreenMargin),
            Mathf.Clamp(maxY + pad, GameTheme.Target.TargetFrameScreenMargin, vp.Y - GameTheme.Target.TargetFrameScreenMargin) - Mathf.Clamp(minY - pad,
              GameTheme.Target.TargetFrameTopMargin,
              vp.Y - GameTheme.Target.TargetFrameScreenMargin));
    // Neutral brackets (owner, 2026-12-09): a guard that
    // is not hostile to the player is a neutral, so its
    // frame is white like the radar's neutrals, not red.
    // Bracket riders and foes are always hostile.
    this.CurrentTargetFrame.Neutral = this.AllyOf(w) is { } ga && ga.Guard && !Titans.IsGuardHostile(ga);
    this.CurrentTargetFrame.Show = true;
    this.CurrentTargetFrame.QueueRedraw();
  }

  // Orders feed (owner, 2026-11-21; orders-only area under
  // the HUD section, 2026-12-14): the lines it shows are the
  // orders the player gives the team (SHIFT+1..5, written
  // from the input handler), the companion pick those orders
  // anchor on, and the outpost repair prompt/completion -
  // the two non-order lines with no other home on the HUD.
  // Combat events and part breaks do NOT write here: that
  // feed was removed on 2026-11-20, and the weapon-loss
  // lines under the panel went the same way on 2026-12-14 -
  // losses read on the red weapon rows and the damage icon.
  private void AddFeed(string text)
  {
    this.Feed.Add((text, GameTheme.Hud.FeedLifetimeSeconds));
    while (this.Feed.Count > GameTheme.Hud.FeedMaxLines)
    {
      this.Feed.RemoveAt(0);
    }
    // Every order announces itself (owner, 2026-11-24):
    // posting a line is what makes the feed visible -
    // a reset used to hide the label for good, and no
    // live path ever showed it again, so orders after
    // an R went nowhere visible.
    if (this.FeedLabel != null)
    {
      this.FeedLabel.Visible = true;
    }
  }


}
