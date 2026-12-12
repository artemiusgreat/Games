using Godot;
using System;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Pre-game RiderLab (owner's ask, after the MW4/MW5 labs in his
// screenshots): drag weapons from the catalog onto the rider's
// hardpoints. Slot type and slot weight capacity rule what fits - a
// light rider cannot carry a heavy rider's gun. Click-to-select +
// click-to-assign works alongside drag-and-drop. The screen owns no
// game state: it edits the shared LoadoutState and reports START.
public partial class RiderLab : Control
{
  private sealed partial class PaperdollArea : Control
  {

    private int MaxSideCount()
    {
      int l = 0, r = 0;
      foreach (var (id, _) in this.Panels)
      {
        if (this.Live.ContainsKey(id))
        {
          int sd = this.Side.TryGetValue(id, out var side) ? side : LeftSide;
          if (sd == LeftSide)
          {
            l++;
          }
          else if (sd == RightSide)
          {
            r++;
          }
        }
      }

      // The centre stack spills past a short area by
      // design, so it does not shrink every panel to
      // one row: panel height follows the side stacks.
      int maxSide = Mathf.Max(1, Mathf.Max(l, r));
      return maxSide;
    }

    private void RelaxPanelOverlaps(List<(PartId Id, Control Panel)> placed)
    {
      for (int pass = 0; pass < GameTheme.RiderLab.PaperdollAreaSeparationPasses; pass++)
      {
        bool moved = false;
        for (int i = 0; i < placed.Count; i++)
        {
          for (int j = i + 1; j < placed.Count; j++)
          {
            var a = placed[i].Panel; var b = placed[j].Panel;
            float ox = Mathf.Min(a.Position.X + a.Size.X, b.Position.X + b.Size.X)
                     - Mathf.Max(a.Position.X, b.Position.X) + GameTheme.RiderLab.PaperdollAreaPairSeparationPadding;
            if (ox <= 0f)
            {
              continue;
            }

            float oy = Mathf.Min(a.Position.Y + a.Size.Y, b.Position.Y + b.Size.Y)
                                     - Mathf.Max(a.Position.Y, b.Position.Y) + GameTheme.RiderLab.PaperdollAreaPairSeparationPadding;
            if (oy <= 0f)
            {
              continue;
            }

            moved = true;
            // A centreline panel is immovable here: it was
            // placed dead centre on purpose, so the other
            // panel takes the whole separation push.
            bool aCenter = this.Side.TryGetValue(placed[i].Id, out var aSide) && aSide == CenterSide;
            bool bCenter = this.Side.TryGetValue(placed[j].Id, out var bSide) && bSide == CenterSide;
            float aShare = 0.5f;
            if (aCenter && !bCenter)
            {
              aShare = 0f;
            }
            else if (bCenter && !aCenter)
            {
              aShare = 1f;
            }
            float bShare = 1f - aShare;
            if (ox < oy)
            {
              float aPush = ox * aShare;
              float bPush = ox * bShare;
              if (a.Position.X + a.Size.X * 0.5f <= b.Position.X + b.Size.X * 0.5f)
              {
                a.Position = new Vector2(Mathf.Max(a.Position.X - aPush, -GameTheme.RiderLab.PaperdollAreaHorizontalOvershoot), a.Position.Y);
                b.Position = new Vector2(Mathf.Min(b.Position.X + bPush, this.Size.X - b.Size.X + GameTheme.RiderLab.PaperdollAreaHorizontalOvershoot),
                  b.Position.Y);
              }
              else
              {
                a.Position = new Vector2(Mathf.Min(a.Position.X + aPush, this.Size.X - a.Size.X + GameTheme.RiderLab.PaperdollAreaHorizontalOvershoot),
                  a.Position.Y);
                b.Position = new Vector2(Mathf.Max(b.Position.X - bPush, -GameTheme.RiderLab.PaperdollAreaHorizontalOvershoot), b.Position.Y);
              }
            }
            else
            {
              float aPush = oy * aShare;
              float bPush = oy * bShare;
              if (a.Position.Y + a.Size.Y * 0.5f <= b.Position.Y + b.Size.Y * 0.5f)
              {
                a.Position = new Vector2(a.Position.X, Mathf.Max(a.Position.Y - aPush, -GameTheme.RiderLab.PaperdollAreaVerticalOvershoot));
                b.Position = new Vector2(b.Position.X, Mathf.Min(b.Position.Y + bPush, this.Size.Y - b.Size.Y
                  + GameTheme.RiderLab.PaperdollAreaVerticalOvershoot));
              }
              else
              {
                a.Position = new Vector2(a.Position.X, Mathf.Min(a.Position.Y + aPush, this.Size.Y - a.Size.Y
                  + GameTheme.RiderLab.PaperdollAreaVerticalOvershoot));
                b.Position = new Vector2(b.Position.X, Mathf.Max(b.Position.Y - bPush, -GameTheme.RiderLab.PaperdollAreaVerticalOvershoot));
              }
            }
          }
        }

        if (!moved)
        {
          break;
        }
      }
    }

    private void PlaceCenterStack(List<(PartId Id, Control Panel)> group, float panelH, float stackGap, float total)
    {
      // The centreline stack is centred in the area
      // on both axes: X on the area's midline, the
      // stack as a whole on its vertical midline, so
      // a lone middle panel (Enyo's Ballistic) sits
      // dead centre and several (Hector's chest
      // cluster) straddle it evenly.
      // Unclamped: a centre stack taller than the short
      // area (Hector's three chest mounts) straddles it,
      // spilling into the window's spare height rather
      // than piling at its top.
      float centerStartY = (this.Size.Y - total) * 0.5f;
      for (int i = 0; i < group.Count; i++)
      {
        var pp = group[i].Panel;
        pp.Position = new Vector2(
            Mathf.Max(0f, (this.Size.X - pp.Size.X) * 0.5f),
            centerStartY + i * (panelH + stackGap));
      }


    }

    // Side panels whose X range reaches under the
    // centred stack cannot share its row band (Enyo:
    // the missile panels covered the centred Ballistic
    // panel's header). Those sides split around it:
    // panels anchored above the centre stack's top
    // stack upward from its top, the rest downward
    // from its bottom, each a full stack gap clear.
    // The rows spill past the short area's top/bottom
    // into the window's spare height - the area does
    // not clip, and the alternative is overlap.
    private bool TryPlaceSideAroundCenter(
      List<(PartId Id, Control Panel)> group, Dictionary<Control, float> yOf,
      float panelH, float centerTop, float centerBottom)
    {
      float centerLeft = (this.Size.X - group[0].Panel.Size.X) * 0.5f;
      bool overlaps = false;
      foreach (var (_, panel) in group)
      {
        float left = panel.Position.X;
        float right = panel.Position.X + panel.Size.X;
        float cRight = this.Size.X - centerLeft;
        if (left < cRight && right > this.Size.X - cRight)
        {
          overlaps = true;
        }
      }

      if (!overlaps)
      {
        return false;
      }

      float gap = GameTheme.RiderLab.PaperdollAreaStackGap;
      int split = 0;
      while (split < group.Count && yOf[group[split].Panel] <= centerTop)
      {
        split++;
      }

      for (int i = 0; i < group.Count; i++)
      {
        var panel = group[i].Panel;
        float y = i < split
          ? centerTop - gap - (split - i) * panelH - (split - i - 1) * gap
          : centerBottom + gap + (i - split) * (panelH + gap);
        panel.Position = new Vector2(panel.Position.X, y);
      }

      return true;
    }

    private void StackPlacedPanels(float panelH, float stackGap)
    {
      // Stacking (round 30): per dot-side, in dot-height
      // order, panels form one contiguous stack (gap from
      // StackGapNow) anchored at the first dot's height.
      // X stays where radial placement put it; this step
      // owns only Y. Centreline panels form their own
      // centred stack (PlaceCenterStack).
      var placed = new List<(PartId Id, Control Panel)>();
      foreach (var (id, panel) in this.Panels)
      {
        if (this.Live.ContainsKey(id))
        {
          placed.Add((id, panel));
        }
      }

      var yOf = new Dictionary<Control, float>();
      foreach (var (pid, p) in placed)
      {
        yOf[p] = this.AnchorY.TryGetValue(pid, out var ay) ? ay : p.Position.Y + p.Size.Y * 0.5f;
      }

      var groups = new Dictionary<int, List<(PartId Id, Control Panel)>>();
      float centerTop = 0f;
      float centerBottom = 0f;
      bool hasCenter = false;
      foreach (var side in new[] { CenterSide, LeftSide, RightSide })
      {
        var group = new List<(PartId Id, Control Panel)>();
        foreach (var (pid, p) in placed)
        {
          int fallbackSide = p.Position.X + p.Size.X * 0.5f < this.Size.X * 0.5f ? 0 : 1;
          int panelSide = this.Side.TryGetValue(pid, out var sd) ? sd : fallbackSide;
          if (panelSide == side)
          {
            group.Add((pid, p));
          }
        }

        group.Sort((a, b) => yOf[a.Panel].CompareTo(yOf[b.Panel]));
        groups[side] = group;
        if (group.Count == 0)
        {
          continue;
        }

        float total = group.Count * panelH + (group.Count - 1) * stackGap;
        if (side == CenterSide)
        {
          this.PlaceCenterStack(group, panelH, stackGap, total);
          centerTop = group[0].Panel.Position.Y;
          centerBottom = group[group.Count - 1].Panel.Position.Y + panelH;
          hasCenter = true;
          continue;
        }

        if (hasCenter && this.TryPlaceSideAroundCenter(group, yOf, panelH, centerTop, centerBottom))
        {
          continue;
        }

        float startY = Mathf.Clamp(yOf[group[0].Panel] - panelH * 0.5f, 0f, Mathf.Max(0f, this.Size.Y - total));
        this.PlaceStack(group, panelH, startY, stackGap);
      }
      // Level-pair spread: same-level side panels can
      // overlap in X in a narrow area; push the pair
      // apart half each way (spilling past the area's
      // sides beats covering each other's text).
      // Final pairwise separation (owner, 2026-11-18):
      // the per-side stacks and the level-pair spread
      // leave one case open - panels on OPPOSITE sides
      // at DIFFERENT stack levels whose radial X put
      // them on a collision course mid-frame (Hector's
      // chest gun and chest energy panels, anchors a
      // few cm apart on the model, overlapping as the
      // rider orbits). A few relaxation passes over
      // every live pair, pushing along the axis of
      // least penetration, close that case without
      // disturbing the stacks when nothing collides.
      this.RelaxPanelOverlaps(placed);
      if (groups.TryGetValue(LeftSide, out var gL) && groups.TryGetValue(RightSide, out var gR))
      {
        int levels = Mathf.Min(gL.Count, gR.Count);
        for (int i = 0; i < levels; i++)
        {
          var a = gL[i].Panel; var b = gR[i].Panel;
          float aC = a.Position.X + a.Size.X * 0.5f;
          float bC = b.Position.X + b.Size.X * 0.5f;
          if (bC < aC)
          {
            (a, b) = (b, a);
          }

          float need = (a.Size.X + b.Size.X) * 0.5f + GameTheme.RiderLab.PaperdollAreaLevelPairGap; // + a clear 12px gap: merely touching reads as overlapping
          float dist = (b.Position.X + b.Size.X * 0.5f) - (a.Position.X + a.Size.X * 0.5f);
          if (dist >= need)
          {
            continue;
          }

          float push = (need - dist) * 0.5f;
          a.Position = new Vector2(Mathf.Max(a.Position.X - push, -GameTheme.RiderLab.PaperdollAreaHorizontalOvershoot), a.Position.Y);
          b.Position = new Vector2(Mathf.Min(b.Position.X + push, this.Size.X - b.Size.X + GameTheme.RiderLab.PaperdollAreaHorizontalOvershoot), b.Position.Y);
        }
      }
      // The level-pair spread above moves panels in X
      // considering only its own pair: a push can shove
      // a panel into a third panel at another stack
      // level (Hector's chest cluster, owner's
      // screenshot 2026-12-07). The pairwise separation
      // is documented as the final word, so it runs
      // once more after the spread.
      this.RelaxPanelOverlaps(placed);
    }


  }
}
