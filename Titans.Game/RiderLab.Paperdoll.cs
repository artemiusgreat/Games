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

  // MW4-style paperdoll (owner): the hardpoint panels float at
  // rider-schematic positions - missile pods up at the shoulders,
  // arms out at the sides - with connector lines to a center
  // node, over the orbiting rider behind the lab. Panels are
  // positioned by slot id whenever the area resizes.
  private sealed partial class PaperdollArea : Control
  {
    private readonly Dictionary<PartId, Control> Panels = new();
    private readonly Dictionary<PartId, Vector2> Live = new();
    // Each live panel's side and stacking order come from its
    // DOT (anchor vs the body center, and the dot's height) -
    // never from the placed panel's own center (owner, round
    // 29: on a window resize a wide panel whose dot sits near
    // the body's midline had its center cross the middle, the
    // overlap sweep then grouped it with the WRONG side's
    // stack and dragged it down it - the right missile
    // panel ended up flipped under the energy panel).
    private readonly Dictionary<PartId, int> Side = new();
    private readonly Dictionary<PartId, float> AnchorY = new();
    // Viewport position of a slot's part on the rider (owner):
    // set by the duel; null entries fall back to the fractions.
    public Func<PartId, Vector2?> Projector;
    public Func<Vector2?> CenterProj;

    private static readonly Vector2 FallbackBodyCenter = new(0.47f, 0.42f);
    private static readonly Vector2 FallbackOutwardDirection = new(0.3f, -0.2f);
    private static readonly Vector2 FallbackPanelCenter = new(0.5f, 0.5f);
    // Panel centers for slots with no live anchor (the
    // fractional layout's other half, beside Anchors).
    private static readonly Dictionary<PartId, Vector2> FallbackCenters = new()
    {
      [PartId.PodL] = new Vector2(0.24f, 0.11f),
      [PartId.PodR] = new Vector2(0.76f, 0.11f),
      [PartId.ArmL] = new Vector2(0.15f, 0.60f),
      [PartId.ArmR] = new Vector2(0.85f, 0.60f),
      [PartId.Torso] = new Vector2(0.5f, 0.30f),
      [PartId.Gun] = new Vector2(0.5f, 0.88f),
    };


    public Vector2? LiveAnchor(PartId id) =>
        this.Live.TryGetValue(id, out var v) ? v + this.GetGlobalPosition() : null;

    public int LiveCount => this.Live.Count;
    public void AddPanel(PartId slotId, Control panel) { this.Panels[slotId] = panel; this.AddChild(panel); }
    public override void _Ready() { Resized += this.Layout; }
    // Fractional dot positions, used only when a slot has
    // no live projected anchor (off-screen / missing part).
    private static readonly Dictionary<PartId, Vector2> Anchors = new()
    {
      [PartId.PodL] = new Vector2(0.30f, 0.27f),
      [PartId.PodR] = new Vector2(0.64f, 0.27f),
      [PartId.ArmL] = new Vector2(0.16f, 0.47f),
      [PartId.ArmR] = new Vector2(0.76f, 0.45f),
      [PartId.Torso] = new Vector2(0.47f, 0.38f),
      [PartId.Gun] = new Vector2(0.44f, 0.55f),
    };



    public void Layout()
    {
      // Live anchors first: panel placement follows them.
      this.Live.Clear();
      this.Side.Clear();
      this.AnchorY.Clear();
      if (this.Projector != null)
      {
        foreach (var id in this.Panels.Keys)
        {
          var vp = this.Projector(id);
          if (vp.HasValue)
          {
            this.Live[id] = vp.Value - this.GetGlobalPosition();
          }
        }
      }

      // Panels WITHOUT a live anchor keep the fractional
      // layout (fallback for off-screen or missing parts).
      foreach (var (id, panel) in this.Panels)
      {
        if (this.Live.ContainsKey(id))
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
      this.PlaceAlongBody();
      this.QueueRedraw();
    }

    private void PlaceAlongBody()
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
      else if (this.Live.TryGetValue(PartId.Torso, out var tc))
      {
        center = tc;
      }
      else
      {
        center = Vector2.Zero;
        foreach (var v in this.Live.Values)
        {
          center += v;
        }

        center /= this.Live.Count;
      }
      foreach (var (id, _) in this.Panels)
      {
        if (this.Live.TryGetValue(id, out var an0))
        {
          this.Side[id] = an0.X >= center.X ? 1 : 0;
          this.AnchorY[id] = an0.Y;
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
      float stackGap = this.StackGapNow(maxSide);
      float avail = Mathf.Max(GameTheme.RiderLab.PaperdollAreaMinLivePanelAreaHeight,
        (this.Size.Y - (maxSide - 1) * stackGap) / maxSide);
      int rowsVisible = avail >= GameTheme.RiderLab.PaperdollAreaTwoRowPanelHeight ? 2 : 1;
      float scrollH = rowsVisible * GameTheme.RiderLab.PaperdollAreaPaperdollRowPitch
        + (rowsVisible - 1) * GameTheme.RiderLab.PaperdollAreaPaperdollRowGap; // a fitted row = the 40px tile + the row panel's margins
      float panelH = rowsVisible == 2 ? GameTheme.RiderLab.PaperdollAreaTwoRowPanelHeight : Mathf.Min(GameTheme.RiderLab.PaperdollAreaOneRowPanelHeight, avail);
      if (rowsVisible == 1 && panelH < GameTheme.RiderLab.PaperdollAreaOneRowPanelHeight)
      {
        scrollH = Mathf.Max(GameTheme.RiderLab.PaperdollAreaMinScrollHeight, panelH - GameTheme.RiderLab.PaperdollAreaOneRowPanelOverhead);
      }

      foreach (var (id, panel) in this.Panels)
      {
        if (this.Live.ContainsKey(id))
        {
          float capW = Mathf.Max(GameTheme.RiderLab.PaperdollAreaMinPanelWidth, this.Size.X * 0.5f - GameTheme.RiderLab.PaperdollAreaPanelWidthMargin);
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

      foreach (var (id, panel) in this.Panels)
      {
        if (!this.Live.TryGetValue(id, out var an))
        {
          continue;
        }

        var dir = an - center;
        if (dir.Length() < GameTheme.RiderLab.PaperdollAreaNearCenterDistance)
        {
          // The dot sits (almost) at the center -
          // the chest: push it out along its
          // fractional fallback direction instead.
          dir = Anchors.TryGetValue(id, out var fr)
              ? fr - FallbackBodyCenter
              : FallbackOutwardDirection;
          if (dir.LengthSquared() < GameTheme.RiderLab.PaperdollAreaFallbackDirectionLengthSquared)
          {
            dir = FallbackOutwardDirection;
          }
        }
        dir = dir.Normalized();
        float tx = Mathf.Abs(dir.X) > GameTheme.RiderLab.PaperdollAreaDirectionComponentEpsilon
            ? (panel.Size.X * 0.5f + GameTheme.RiderLab.PaperdollAreaPanelOutwardClearance) / Mathf.Abs(dir.X) : float.MaxValue;
        float ty = Mathf.Abs(dir.Y) > GameTheme.RiderLab.PaperdollAreaDirectionComponentEpsilon
            ? (panel.Size.Y * 0.5f + GameTheme.RiderLab.PaperdollAreaPanelOutwardClearance) / Mathf.Abs(dir.Y) : float.MaxValue;
        var c = an + dir * Mathf.Min(tx, ty);
        c = new Vector2(
            Mathf.Clamp(c.X, panel.Size.X * 0.5f, Mathf.Max(panel.Size.X * 0.5f, this.Size.X - panel.Size.X * 0.5f)),
            Mathf.Clamp(c.Y, panel.Size.Y * 0.5f, Mathf.Max(panel.Size.Y * 0.5f, this.Size.Y - panel.Size.Y * 0.5f)));
        c.X = this.SpreadCenterX(c.X, panel, id);
        panel.Position = c - panel.Size * 0.5f;
      }
      this.StackPlacedPanels(panelH, stackGap);
    }

    // Big-screen spread (owner, 2026-12-11): on a large
    // display the silhouette-hugging panels cluster at
    // screen centre with empty space around. Above the
    // reference area size each panel eases outward
    // toward its side's edge (and, in the stack step,
    // toward even vertical spacing) by a factor that
    // grows with the spare room, capped by spread_max.
    // At or below the reference size the factor is 0
    // and the layout is exactly the old one.
    private static float SpreadFactor(float size, float reference) =>
      Mathf.Clamp((size - reference) / reference, 0f, 1f) * GameTheme.RiderLab.PaperdollAreaSpreadMax;

    // Vertical breathing room (owner, 2026-12-12): the
    // plain stack gap is already wide enough to see on
    // the owner's lab area, which sits well below the
    // spread reference height, and it grows further with
    // spare height above that reference. The desired gap
    // is capped to the room actually available: first by
    // the two-row panel height, so extra air never costs
    // a visible weapon row, then by the minimum panel
    // height on short areas, so the stack shrinks its
    // gaps gracefully instead of running off the area.
    private float StackGapNow(int maxSide)
    {
      if (maxSide <= 1)
      {
        return 0f;
      }

      float reference = GameTheme.RiderLab.PaperdollAreaSpreadReferenceHeight;
      float t = Mathf.Clamp((this.Size.Y - reference) / reference, 0f, 1f);
      float desired = GameTheme.RiderLab.PaperdollAreaStackGap
        + GameTheme.RiderLab.PaperdollAreaStackGapSpread * t;
      float twoRowFit = (this.Size.Y - maxSide * GameTheme.RiderLab.PaperdollAreaTwoRowPanelHeight) / (maxSide - 1);
      if (twoRowFit >= 0f)
      {
        return Mathf.Min(desired, twoRowFit);
      }

      float minimumFit = (this.Size.Y - maxSide * GameTheme.RiderLab.PaperdollAreaMinLivePanelAreaHeight) / (maxSide - 1);
      return Mathf.Clamp(desired, 0f, Mathf.Max(0f, minimumFit));
    }

    // One side's stack Y positions: the contiguous stack,
    // blended toward even vertical spacing on tall areas
    // (owner, 2026-12-11 - equal gaps top, between and
    // bottom). Both layouts keep panels a full
    // panel-height apart, so the blend cannot overlap;
    // it only runs when the even gap is at least the
    // stack gap.
    private void PlaceStack(List<(PartId Id, Control Panel)> group, float panelH, float startY, float stackGap)
    {
      float evenGap = (this.Size.Y - group.Count * panelH) / (group.Count + 1);
      float spreadY = evenGap >= stackGap
        ? SpreadFactor(this.Size.Y, GameTheme.RiderLab.PaperdollAreaSpreadReferenceHeight) : 0f;
      for (int i = 0; i < group.Count; i++)
      {
        var pp = group[i].Panel;
        float stackY = startY + i * (panelH + stackGap);
        float evenY = evenGap + i * (panelH + evenGap);
        float y = Mathf.Clamp(Mathf.Lerp(stackY, evenY, spreadY), 0f, Mathf.Max(0f, this.Size.Y - panelH));
        pp.Position = new Vector2(pp.Position.X, y);
      }
    }

    private float SpreadCenterX(float centerX, Control panel, PartId id)
    {
      float t = SpreadFactor(this.Size.X, GameTheme.RiderLab.PaperdollAreaSpreadReferenceWidth);
      if (t <= 0f || !this.Side.TryGetValue(id, out var side))
      {
        return centerX;
      }

      float half = panel.Size.X * 0.5f;
      float edge = side == 0
        ? half + GameTheme.RiderLab.PaperdollAreaSpreadEdgeMargin
        : this.Size.X - half - GameTheme.RiderLab.PaperdollAreaSpreadEdgeMargin;
      // Only ever move outward, never pull a panel that
      // already sits past the edge target back inward.
      float outward = side == 0 ? Mathf.Min(centerX, edge) : Mathf.Max(centerX, edge);
      return Mathf.Lerp(centerX, outward, t);
    }

    private void StackPlacedPanels(float panelH, float stackGap)
    {
      // Stacking (round 30): per dot-side, in
      // dot-height order, the panels form one
      // contiguous stack (gap from StackGapNow), anchored at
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
      foreach (var side in new[] { 0, 1 })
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
        float startY = Mathf.Clamp(yOf[group[0].Panel] - panelH * 0.5f, 0f, Mathf.Max(0f, this.Size.Y - total));
        this.PlaceStack(group, panelH, startY, stackGap);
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

    public override void _Draw()
    {
      if (this.Size.X < GameTheme.RiderLab.PaperdollAreaDrawMinWidth)
      {
        return;
      }

      var line = GameTheme.RiderLab.PaperdollAreaConnectorLineColor;
      var dot = GameTheme.RiderLab.PaperdollAreaAnchorDotColor;
      foreach (var (id, panel) in this.Panels)
      {
        Vector2 anchor;
        if (this.Live.TryGetValue(id, out var lv))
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
        if (Mathf.Abs(dir.X) > GameTheme.RiderLab.PaperdollAreaRectEdgeEpsilon)
        {
          t = Mathf.Min(t, (rect.Size.X * 0.5f) / Mathf.Abs(dir.X));
        }

        if (Mathf.Abs(dir.Y) > GameTheme.RiderLab.PaperdollAreaRectEdgeEpsilon)
        {
          t = Mathf.Min(t, (rect.Size.Y * 0.5f) / Mathf.Abs(dir.Y));
        }

        this.DrawLine(c + dir * t, anchor, line, GameTheme.RiderLab.PaperdollAreaConnectorLineWidth);
        this.DrawCircle(anchor, GameTheme.RiderLab.PaperdollAreaAnchorDotRadius, dot);
      }
    }
  }


}
