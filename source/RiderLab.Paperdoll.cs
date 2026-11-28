using Godot;
using System;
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

  // MW4-style paperdoll (owner): the hardpoint panels float at
  // rider-schematic positions - missile pods up at the shoulders,
  // arms out at the sides - with connector lines to a center
  // node, over the orbiting rider behind the lab. Panels are
  // positioned by slot id whenever the area resizes.
  private sealed partial class PaperdollArea : Control
  {
    private readonly System.Collections.Generic.Dictionary<PartId, Control> _panels = new();
    private readonly System.Collections.Generic.Dictionary<PartId, Vector2> _live = new();
    // Each live panel's side and stacking order come from its
    // DOT (anchor vs the body center, and the dot's height) -
    // never from the placed panel's own center (owner, round
    // 29: on a window resize a wide panel whose dot sits near
    // the body's midline had its center cross the middle, the
    // overlap sweep then grouped it with the WRONG side's
    // stack and dragged it down it - the right missile
    // panel ended up flipped under the energy panel).
    private readonly System.Collections.Generic.Dictionary<PartId, int> _side = new();
    private readonly System.Collections.Generic.Dictionary<PartId, float> _anchorY = new();
    // Viewport position of a slot's part on the rider (owner):
    // set by the duel; null entries fall back to the fractions.
    public System.Func<PartId, Vector2?> Projector;
    public System.Func<Vector2?> CenterProj;

    private static readonly Color ConnectorLineColor = new(0.5f, 0.58f, 0.66f, 0.5f);
    private static readonly Color AnchorDotColor = new(0.95f, 0.8f, 0.45f, 0.9f);
    private static readonly Vector2 FallbackBodyCenter = new(0.47f, 0.42f);
    private static readonly Vector2 FallbackOutwardDirection = new(0.3f, -0.2f);
    private static readonly Vector2 FallbackPanelCenter = new(0.5f, 0.5f);
    // Panel centers for slots with no live anchor (the
    // fractional layout's other half, beside Anchors).
    private static readonly System.Collections.Generic.Dictionary<PartId, Vector2> FallbackCenters = new()
    {
      [PartId.PodL] = new Vector2(0.24f, 0.11f),
      [PartId.PodR] = new Vector2(0.76f, 0.11f),
      [PartId.ArmL] = new Vector2(0.15f, 0.60f),
      [PartId.ArmR] = new Vector2(0.85f, 0.60f),
      [PartId.Torso] = new Vector2(0.5f, 0.30f),
      [PartId.Gun] = new Vector2(0.5f, 0.88f),
    };

    private const float StackGap = 8f;
    private const float MinLivePanelAreaHeight = 60f;
    private const float TwoRowPanelHeight = 141f;
    private const float OneRowPanelHeight = 89f;
    private const float PaperdollRowPitch = 48f;
    private const float PaperdollRowGap = 4f;
    private const float MinScrollHeight = 20f;
    private const float OneRowPanelOverhead = 41f; // a one-row panel's non-scroll height (head + chrome): the scroll gets the rest
    private const float MinPanelWidth = 200f;
    private const float PanelWidthMargin = 6f;
    private const float NearCenterDistance = 14f;
    private const float PanelOutwardClearance = 14f;
    private const float DirectionComponentEpsilon = 0.02f;
    private const float FallbackDirectionLengthSquared = 0.001f;
    private const int SeparationPasses = 8;
    private const float PairSeparationPadding = 6f;
    private const float HorizontalOvershoot = 60f;
    private const float VerticalOvershoot = 20f;
    private const float LevelPairGap = 12f;
    private const float DrawMinWidth = 10f;
    private const float ConnectorLineWidth = 2f;
    private const float AnchorDotRadius = 3.5f;
    private const float RectEdgeEpsilon = 0.001f;

    public Vector2? LiveAnchor(PartId id) =>
        this._live.TryGetValue(id, out var v) ? v + this.GetGlobalPosition() : null;

    public int LiveCount => this._live.Count;
    public void AddPanel(PartId slotId, Control panel) { this._panels[slotId] = panel; this.AddChild(panel); }
    public override void _Ready() { Resized += this.Layout; }
    // Fractional dot positions, used only when a slot has
    // no live projected anchor (off-screen / missing part).
    private static readonly System.Collections.Generic.Dictionary<PartId, Vector2> Anchors = new()
    {
      [PartId.PodL] = new Vector2(0.30f, 0.27f),
      [PartId.PodR] = new Vector2(0.64f, 0.27f),
      [PartId.ArmL] = new Vector2(0.16f, 0.47f),
      [PartId.ArmR] = new Vector2(0.76f, 0.45f),
      [PartId.Torso] = new Vector2(0.47f, 0.38f),
      [PartId.Gun] = new Vector2(0.44f, 0.55f),
    };

    private int MaxSideCount()
    {
      int l = 0, r = 0;
      foreach (var (id, _) in this._panels)
      {
        if (this._live.ContainsKey(id))
        {
          if ((this._side.TryGetValue(id, out var sd) ? sd : 0) == 0)
          {
            l++;
          }
          else
          {
            r++;
          }
        }
      }

      int maxSide = Mathf.Max(1, Mathf.Max(l, r));
      return maxSide;
    }

    private void RelaxPanelOverlaps(System.Collections.Generic.List<(PartId Id, Control Panel)> placed)
    {
      var livePanels = new System.Collections.Generic.List<Control>();
      foreach (var (_, p) in placed)
      {
        livePanels.Add(p);
      }

      for (int pass = 0; pass < SeparationPasses; pass++)
      {
        bool moved = false;
        for (int i = 0; i < livePanels.Count; i++)
        {
          for (int j = i + 1; j < livePanels.Count; j++)
          {
            var a = livePanels[i]; var b = livePanels[j];
            float ox = Mathf.Min(a.Position.X + a.Size.X, b.Position.X + b.Size.X)
                     - Mathf.Max(a.Position.X, b.Position.X) + PairSeparationPadding;
            if (ox <= 0f)
            {
              continue;
            }

            float oy = Mathf.Min(a.Position.Y + a.Size.Y, b.Position.Y + b.Size.Y)
                                     - Mathf.Max(a.Position.Y, b.Position.Y) + PairSeparationPadding;
            if (oy <= 0f)
            {
              continue;
            }

            moved = true;
            if (ox < oy)
            {
              float push = ox * 0.5f;
              if (a.Position.X + a.Size.X * 0.5f <= b.Position.X + b.Size.X * 0.5f)
              {
                a.Position = new Vector2(Mathf.Max(a.Position.X - push, -HorizontalOvershoot), a.Position.Y);
                b.Position = new Vector2(Mathf.Min(b.Position.X + push, this.Size.X - b.Size.X + HorizontalOvershoot), b.Position.Y);
              }
              else
              {
                a.Position = new Vector2(Mathf.Min(a.Position.X + push, this.Size.X - a.Size.X + HorizontalOvershoot), a.Position.Y);
                b.Position = new Vector2(Mathf.Max(b.Position.X - push, -HorizontalOvershoot), b.Position.Y);
              }
            }
            else
            {
              float push = oy * 0.5f;
              if (a.Position.Y + a.Size.Y * 0.5f <= b.Position.Y + b.Size.Y * 0.5f)
              {
                a.Position = new Vector2(a.Position.X, Mathf.Max(a.Position.Y - push, -VerticalOvershoot));
                b.Position = new Vector2(b.Position.X, Mathf.Min(b.Position.Y + push, this.Size.Y - b.Size.Y + VerticalOvershoot));
              }
              else
              {
                a.Position = new Vector2(a.Position.X, Mathf.Min(a.Position.Y + push, this.Size.Y - a.Size.Y + VerticalOvershoot));
                b.Position = new Vector2(b.Position.X, Mathf.Max(b.Position.Y - push, -VerticalOvershoot));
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

    public void Layout()
    {
      // Live anchors first: panel placement follows them.
      this._live.Clear();
      this._side.Clear();
      this._anchorY.Clear();
      if (this.Projector != null)
      {
        foreach (var id in this._panels.Keys)
        {
          var vp = this.Projector(id);
          if (vp.HasValue)
          {
            this._live[id] = vp.Value - this.GetGlobalPosition();
          }
        }
      }

      // Panels WITHOUT a live anchor keep the fractional
      // layout (fallback for off-screen or missing parts).
      foreach (var (id, panel) in this._panels)
      {
        if (this._live.ContainsKey(id))
        {
          continue;
        }

        if (!FallbackCenters.TryGetValue(id, out var c))
        {
          c = FallbackPanelCenter;
        }

        var want = c * this.Size - panel.Size * 0.5f;
        panel.Position = new Vector2(
            Mathf.Clamp(want.X, 0f, Mathf.Max(0f, this.Size.X - panel.Size.X)),
            Mathf.Clamp(want.Y, 0f, Mathf.Max(0f, this.Size.Y - panel.Size.Y)));
      }

      // Panels WITH a live anchor sit ALONG THE BODY
      // (owner, 2026-10-31): each panel is placed outward
      // from the rider's center through its own dot, so it
      // hugs the silhouette near the part it names - pods
      // up by the shoulders, arms out at arm height, the
      // waist gun below - instead of the two ruler-straight
      // columns the flip fix used. The direction comes from
      // the measured anchors themselves (the torso anchor
      // is the center when present, else the centroid), so
      // a panel always lands on its dot's own side; a short
      // relaxation pass then separates any overlaps
      // vertically. Lines stay short and uncrossed.
      if (this._live.Count > 0)
      {
        // The body's center first: panel sides and the
        // stacking order are read off the dots relative
        // to it (round 29), and the fixed panel height
        // below needs the side counts.
        Vector2 center;
        var bc = this.CenterProj?.Invoke();
        if (bc.HasValue)
        {
          center = bc.Value - this.GetGlobalPosition();
        }
        else if (this._live.TryGetValue(PartId.Torso, out var tc))
        {
          center = tc;
        }
        else
        {
          center = Vector2.Zero;
          foreach (var v in this._live.Values)
          {
            center += v;
          }

          center /= this._live.Count;
        }
        foreach (var (id, _) in this._panels)
        {
          if (this._live.TryGetValue(id, out var an0))
          {
            this._side[id] = an0.X >= center.X ? 1 : 0;
            this._anchorY[id] = an0.Y;
          }
        }
        // Fixed panel height (owner, round 30): every
        // live panel gets the SAME height - the header
        // plus a scroll viewport of two weapon rows,
        // dropping to one row when a side's stack would
        // not otherwise fit the area. Width still pins
        // to content (unpinned Sizes drift well past
        // their minimums - 227-321px tall against
        // 133-180 minimums measured in round 28 - and
        // the packing math goes phantom). Layout runs
        // every frame, so the pin holds.
      int maxSide = this.MaxSideCount();
        float avail = Mathf.Max(MinLivePanelAreaHeight, (this.Size.Y - (maxSide - 1) * StackGap) / maxSide);
        int rowsVisible = avail >= TwoRowPanelHeight ? 2 : 1;
        float scrollH = rowsVisible * PaperdollRowPitch + (rowsVisible - 1) * PaperdollRowGap; // a fitted row = the 40px tile + the row panel's margins
        float panelH = rowsVisible == 2 ? TwoRowPanelHeight : Mathf.Min(OneRowPanelHeight, avail);
        if (rowsVisible == 1 && panelH < OneRowPanelHeight)
        {
          scrollH = Mathf.Max(MinScrollHeight, panelH - OneRowPanelOverhead);
        }

        foreach (var (id, panel) in this._panels)
        {
          if (this._live.ContainsKey(id))
          {
            float capW = Mathf.Max(MinPanelWidth, this.Size.X * 0.5f - PanelWidthMargin);
            float needW = panel.GetCombinedMinimumSize().X;
            if (panel is SlotPanel spn)
            {
              needW = Mathf.Max(needW, spn.NeedW);
            }

            panel.Size = new Vector2(Mathf.Min(needW, capW), panelH);
            if (panel is SlotPanel sp && sp.Scroll != null)
            {
              sp.Scroll.CustomMinimumSize = new Vector2(0f, scrollH);
            }
          }
        }

        foreach (var (id, panel) in this._panels)
        {
          if (!this._live.TryGetValue(id, out var an))
          {
            continue;
          }

          var dir = an - center;
          if (dir.Length() < NearCenterDistance)
          {
            // The dot sits (almost) at the center -
            // the chest: push it out along its
            // fractional fallback direction instead.
            dir = Anchors.TryGetValue(id, out var fr)
                ? fr - FallbackBodyCenter
                : FallbackOutwardDirection;
            if (dir.LengthSquared() < FallbackDirectionLengthSquared)
            {
              dir = FallbackOutwardDirection;
            }
          }
          dir = dir.Normalized();
          float tx = Mathf.Abs(dir.X) > DirectionComponentEpsilon
              ? (panel.Size.X * 0.5f + PanelOutwardClearance) / Mathf.Abs(dir.X) : float.MaxValue;
          float ty = Mathf.Abs(dir.Y) > DirectionComponentEpsilon
              ? (panel.Size.Y * 0.5f + PanelOutwardClearance) / Mathf.Abs(dir.Y) : float.MaxValue;
          var c = an + dir * Mathf.Min(tx, ty);
          c = new Vector2(
              Mathf.Clamp(c.X, panel.Size.X * 0.5f, Mathf.Max(panel.Size.X * 0.5f, this.Size.X - panel.Size.X * 0.5f)),
              Mathf.Clamp(c.Y, panel.Size.Y * 0.5f, Mathf.Max(panel.Size.Y * 0.5f, this.Size.Y - panel.Size.Y * 0.5f)));
          panel.Position = c - panel.Size * 0.5f;
        }
        // Stacking (round 30): per dot-side, in
        // dot-height order, the panels form one
        // contiguous stack with an 8px gap, anchored at
        // the first dot's height and clamped to fit the
        // area. Heights are fixed (above) and the
        // stack's total fits by construction, so overlap
        // is impossible at any window size - the sweeps
        // this replaces could only separate panels when
        // their content heights happened to fit, and
        // Hector's five tall panels did not (owner's
        // screenshot: the missile panel drawn over the
        // energy panel's third row). X stays wherever
        // the radial placement put it: panels keep
        // hugging their own side of the silhouette;
        // this step owns only Y.
        var placed = new System.Collections.Generic.List<(PartId Id, Control Panel)>();
        foreach (var (id, panel) in this._panels)
        {
          if (this._live.ContainsKey(id))
          {
            placed.Add((id, panel));
          }
        }

        var yOf = new System.Collections.Generic.Dictionary<Control, float>();
        foreach (var (pid, p) in placed)
        {
          yOf[p] = this._anchorY.TryGetValue(pid, out var ay) ? ay : p.Position.Y + p.Size.Y * 0.5f;
        }

        var groups = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<(PartId Id, Control Panel)>>();
        foreach (var side in new[] { 0, 1 })
        {
          var group = new System.Collections.Generic.List<(PartId Id, Control Panel)>();
          foreach (var (pid, p) in placed)
          {
            int fallbackSide = p.Position.X + p.Size.X * 0.5f < this.Size.X * 0.5f ? 0 : 1;
            int panelSide = this._side.TryGetValue(pid, out var sd) ? sd : fallbackSide;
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

          float total = group.Count * panelH + (group.Count - 1) * StackGap;
          float startY = Mathf.Clamp(yOf[group[0].Panel] - panelH * 0.5f, 0f, Mathf.Max(0f, this.Size.Y - total));
          for (int i = 0; i < group.Count; i++)
          {
            var pp = group[i].Panel;
            pp.Position = new Vector2(pp.Position.X, startY + i * (panelH + StackGap));
          }
        }
        // Level-pair spread: at the same stack level the
        // two sides' panels can still overlap in X when
        // the area is narrower than the two panels side
        // by side (215 + 215 in a 376px area) - the
        // radial placement already gives the geometric
        // minimum overlap, but the graze lands on the
        // panels' content. Push the pair apart by the
        // overlap, half each way; the panels may spill a
        // little past the area's sides (it does not clip
        // its children) rather than cover each other's
        // text. Wide windows never trigger this (the
        // pairs sit farther apart than their widths).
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
        if (groups.TryGetValue(0, out var gL) && groups.TryGetValue(1, out var gR))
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

            float need = (a.Size.X + b.Size.X) * 0.5f + LevelPairGap; // + a clear 12px gap: merely touching reads as overlapping
            float dist = (b.Position.X + b.Size.X * 0.5f) - (a.Position.X + a.Size.X * 0.5f);
            if (dist >= need)
            {
              continue;
            }

            float push = (need - dist) * 0.5f;
            a.Position = new Vector2(Mathf.Max(a.Position.X - push, -HorizontalOvershoot), a.Position.Y);
            b.Position = new Vector2(Mathf.Min(b.Position.X + push, this.Size.X - b.Size.X + HorizontalOvershoot), b.Position.Y);
          }
        }
      }
      this.QueueRedraw();
    }

    public override void _Draw()
    {
      if (this.Size.X < DrawMinWidth)
      {
        return;
      }

      var line = ConnectorLineColor;
      var dot = AnchorDotColor;
      foreach (var (id, panel) in this._panels)
      {
        Vector2 anchor;
        if (this._live.TryGetValue(id, out var lv))
        {
          anchor = lv;
        }
        else if (Anchors.TryGetValue(id, out var af))
        {
          anchor = af * this.Size;
        }
        else
        {
          continue;
        }
        // The line runs from the panel's EDGE (not its
        // center, not a shared hub) to the slot's own
        // place on the rider (owner).
        var rect = new Rect2(panel.Position, panel.Size);
        var c = rect.GetCenter();
        var dir = anchor - c;
        float t = 1f;
        if (Mathf.Abs(dir.X) > RectEdgeEpsilon)
        {
          t = Mathf.Min(t, (rect.Size.X * 0.5f) / Mathf.Abs(dir.X));
        }

        if (Mathf.Abs(dir.Y) > RectEdgeEpsilon)
        {
          t = Mathf.Min(t, (rect.Size.Y * 0.5f) / Mathf.Abs(dir.Y));
        }

        this.DrawLine(c + dir * t, anchor, line, ConnectorLineWidth);
        this.DrawCircle(anchor, AnchorDotRadius, dot);
      }
    }
  }


}