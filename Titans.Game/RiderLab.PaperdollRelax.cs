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

    // Vertical breathing room, fit first (owner,
    // 2026-12-12): the desired gap is wide enough to
    // see on the owner's short lab area and grows with
    // spare height above the spread reference. Panel
    // height shrinks from two rows toward one before
    // the gap gives up its minimum, and the tallest
    // stack - centre included - always fits the area
    // height exactly or better.
    private float FitPanelHeight(int tallest, out float stackGap)
    {
      float twoRow = GameTheme.RiderLab.PaperdollAreaTwoRowPanelHeight;
      if (tallest <= 1)
      {
        stackGap = 0f;
        return Mathf.Min(twoRow, this.Size.Y);
      }

      float reference = GameTheme.RiderLab.PaperdollAreaSpreadReferenceHeight;
      float t = Mathf.Clamp((this.Size.Y - reference) / reference, 0f, 1f);
      float desiredGap = GameTheme.RiderLab.PaperdollAreaStackGap
        + GameTheme.RiderLab.PaperdollAreaStackGapSpread * t;
      float panelH = (this.Size.Y - (tallest - 1) * desiredGap) / tallest;
      if (panelH >= GameTheme.RiderLab.PaperdollAreaOneRowPanelHeight)
      {
        stackGap = desiredGap;
        return Mathf.Min(twoRow, panelH);
      }

      float oneRow = GameTheme.RiderLab.PaperdollAreaOneRowPanelHeight;
      float gapFit = (this.Size.Y - tallest * oneRow) / (tallest - 1);
      float minGap = GameTheme.RiderLab.PaperdollAreaMinStackGap;
      if (gapFit >= minGap)
      {
        stackGap = Mathf.Min(desiredGap, gapFit);
        return oneRow;
      }

      stackGap = minGap;
      panelH = (this.Size.Y - (tallest - 1) * stackGap) / tallest;
      float minPanel = GameTheme.RiderLab.PaperdollAreaMinLivePanelAreaHeight;
      if (panelH >= minPanel)
      {
        return panelH;
      }

      panelH = minPanel;
      stackGap = Mathf.Clamp((this.Size.Y - tallest * panelH) / (tallest - 1), 0f, minGap);
      if (tallest * panelH + (tallest - 1) * stackGap > this.Size.Y)
      {
        stackGap = 0f;
        panelH = this.Size.Y / tallest;
      }

      return panelH;
    }

    // Column widths (owner, 2026-12-12): with a centre
    // stack present the three columns share the area
    // without overlapping, so side panels can sit
    // beside the centred panels instead of spilling
    // above and below them. Without a centre stack the
    // two side columns split the area.
    private float PanelWidthCap(int leftCount, int rightCount, int centerCount)
    {
      float gap = GameTheme.RiderLab.PaperdollAreaLevelPairGap;
      float cap;
      if (centerCount > 0 && (leftCount > 0 || rightCount > 0))
      {
        cap = (this.Size.X - 2f * gap) / 3f;
      }
      else if (centerCount > 0)
      {
        cap = this.Size.X;
      }
      else
      {
        cap = (this.Size.X - gap) * 0.5f;
      }

      return Mathf.Max(0f, cap);
    }

    // A panel's X stays in its own column: centre
    // panels on the area midline, side panels clear of
    // the centre column (or of the midline when there
    // is no centre stack), everything inside the area.
    private float ClampPanelX(Control panel, PartId id)
    {
      float gap = GameTheme.RiderLab.PaperdollAreaLevelPairGap;
      int side = this.Side.TryGetValue(id, out var sd) ? sd : LeftSide;
      float lo = 0f;
      float hi = Mathf.Max(0f, this.Size.X - panel.Size.X);
      if (side == CenterSide)
      {
        return Mathf.Clamp((this.Size.X - panel.Size.X) * 0.5f, lo, hi);
      }

      if (this.CenterPanelWidth > 0f)
      {
        float centerLeft = (this.Size.X - this.CenterPanelWidth) * 0.5f;
        float centerRight = centerLeft + this.CenterPanelWidth;
        if (side == LeftSide)
        {
          hi = Mathf.Min(hi, centerLeft - gap - panel.Size.X);
        }
        else
        {
          lo = Mathf.Max(lo, centerRight + gap);
        }
      }
      else if (side == LeftSide)
      {
        hi = Mathf.Min(hi, this.Size.X * 0.5f - gap * 0.5f - panel.Size.X);
      }
      else
      {
        lo = Mathf.Max(lo, this.Size.X * 0.5f + gap * 0.5f);
      }

      return Mathf.Clamp(panel.Position.X, lo, Mathf.Max(lo, hi));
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
                a.Position = new Vector2(a.Position.X - aPush, a.Position.Y);
                b.Position = new Vector2(b.Position.X + bPush, b.Position.Y);
              }
              else
              {
                a.Position = new Vector2(a.Position.X + aPush, a.Position.Y);
                b.Position = new Vector2(b.Position.X - bPush, b.Position.Y);
              }
            }
            else
            {
              float aPush = oy * aShare;
              float bPush = oy * bShare;
              if (a.Position.Y + a.Size.Y * 0.5f <= b.Position.Y + b.Size.Y * 0.5f)
              {
                a.Position = new Vector2(a.Position.X, Mathf.Max(a.Position.Y - aPush, 0f));
                b.Position = new Vector2(b.Position.X, Mathf.Min(b.Position.Y + bPush, Mathf.Max(0f, this.Size.Y - b.Size.Y)));
              }
              else
              {
                a.Position = new Vector2(a.Position.X, Mathf.Min(a.Position.Y + aPush, Mathf.Max(0f, this.Size.Y - a.Size.Y)));
                b.Position = new Vector2(b.Position.X, Mathf.Max(b.Position.Y - bPush, 0f));
              }
            }
            a.Position = new Vector2(this.ClampPanelX(a, placed[i].Id), a.Position.Y);
            b.Position = new Vector2(this.ClampPanelX(b, placed[j].Id), b.Position.Y);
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
      // The sizing step fits the tallest stack to the
      // area, so centring never spills (owner,
      // 2026-12-12: Hector's three chest mounts ran
      // over the description text and past the bottom).
      float centerStartY = Mathf.Clamp((this.Size.Y - total) * 0.5f, 0f, Mathf.Max(0f, this.Size.Y - total));
      for (int i = 0; i < group.Count; i++)
      {
        var pp = group[i].Panel;
        pp.Position = new Vector2(
            Mathf.Max(0f, (this.Size.X - pp.Size.X) * 0.5f),
            centerStartY + i * (panelH + stackGap));
      }


    }

    private void StackPlacedPanels(float panelH, float stackGap)
    {
      // Stacking (round 30): per dot-side, in dot-height
      // order, panels form one contiguous stack (gap from
      // FitPanelHeight) anchored at the first dot's height.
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
          continue;
        }

        float startY = Mathf.Clamp(yOf[group[0].Panel] - panelH * 0.5f, 0f, Mathf.Max(0f, this.Size.Y - total));
        this.PlaceStack(group, panelH, startY, stackGap);
      }
      // Level-pair spread: same-level side panels can
      // overlap in X in a narrow area; push the pair
      // apart half each way, inside their columns.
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
          var left = gL[i]; var right = gR[i];
          var a = left.Panel; var b = right.Panel;
          float aC = a.Position.X + a.Size.X * 0.5f;
          float bC = b.Position.X + b.Size.X * 0.5f;
          if (bC < aC)
          {
            (left, right) = (right, left);
            (a, b) = (b, a);
          }

          float need = (a.Size.X + b.Size.X) * 0.5f + GameTheme.RiderLab.PaperdollAreaLevelPairGap; // + a clear 12px gap: merely touching reads as overlapping
          float dist = (b.Position.X + b.Size.X * 0.5f) - (a.Position.X + a.Size.X * 0.5f);
          if (dist >= need)
          {
            continue;
          }

          float push = (need - dist) * 0.5f;
          a.Position = new Vector2(a.Position.X - push, a.Position.Y);
          b.Position = new Vector2(b.Position.X + push, b.Position.Y);
          a.Position = new Vector2(this.ClampPanelX(a, left.Id), a.Position.Y);
          b.Position = new Vector2(this.ClampPanelX(b, right.Id), b.Position.Y);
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
