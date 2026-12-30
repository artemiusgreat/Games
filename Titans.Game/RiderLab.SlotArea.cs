using Godot;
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
  // Static slot positions (owner, 2026-12-12): the lab's
  // centre column places slot panels at fixed places -
  // one around each shoulder, one around each hand, one
  // at the centre of the chest, and a left/right chest
  // pair for a rider with two chest cannons (Ares, owner
  // 2026-12-17) - the same for every rider, with no
  // leader lines or anchor dots. A four-slot rider shows
  // only the shoulder its shoulder slot is actually on;
  // the unused position shows nothing. Panel position is
  // pure UI: muzzle origins keep reading the slot
  // anchors on the model, untouched by this layout.
  private enum SlotPosition { LeftShoulder, RightShoulder, LeftHand, RightHand, Chest, ChestLeft, ChestRight }

  // The mapping reads slot data only, never the rider:
  // pods sit on their own shoulder, arms at their own
  // hand, the torso mount at the chest, paired chest
  // cannons at their own side of the chest row. A
  // further centre mount (Demeter's waist cannons) takes
  // the first free position in fallback order - for
  // Demeter that is the right shoulder, his chest rack
  // holding the left.
  private static SlotPosition? PreferredPosition(PartId id) => id switch
  {
    PartId.PodL => SlotPosition.LeftShoulder,
    PartId.PodR => SlotPosition.RightShoulder,
    PartId.ArmL => SlotPosition.LeftHand,
    PartId.ArmR => SlotPosition.RightHand,
    PartId.Torso => SlotPosition.Chest,
    PartId.Gun => SlotPosition.Chest,
    PartId.GunL => SlotPosition.ChestLeft,
    PartId.GunR => SlotPosition.ChestRight,
    _ => null,
  };

  private static readonly SlotPosition[] FallbackPositions =
  {
    SlotPosition.RightShoulder, SlotPosition.LeftShoulder,
    SlotPosition.RightHand, SlotPosition.LeftHand, SlotPosition.Chest,
    SlotPosition.ChestRight, SlotPosition.ChestLeft,
  };

  private sealed partial class SlotArea : Control
  {
    private readonly Dictionary<PartId, Control> Panels = new();
    private readonly Dictionary<PartId, SlotPosition> Positions = new();

    public string PositionName(PartId id) =>
      this.Positions.TryGetValue(id, out var pos) ? pos.ToString() : "none";

    public void AddPanel(PartId slotId, Control panel)
    {
      var taken = new HashSet<SlotPosition>(this.Positions.Values);
      var preferred = PreferredPosition(slotId);
      SlotPosition chosen = SlotPosition.Chest;
      if (preferred.HasValue && !taken.Contains(preferred.Value))
      {
        chosen = preferred.Value;
      }
      else
      {
        foreach (var candidate in FallbackPositions)
        {
          if (!taken.Contains(candidate))
          {
            chosen = candidate;
            break;
          }
        }
      }
      this.Positions[slotId] = chosen;
      this.Panels[slotId] = panel;
      this.AddChild(panel);
    }

    public override void _Ready() { this.Resized += this.Layout; }

    // Checkerboard formation (owner, 2026-12-12): the
    // five panels hug the rider - two at the top around
    // the shoulders, one in the middle around the chest,
    // two below the arms around the legs - instead of
    // spreading to the centre column's edges. The
    // formation is centred on the column (where the
    // rider stands) and capped: side panels keep their
    // inner edges a fixed gap apart across the centre,
    // rows a capped pitch from the middle row, so the
    // panels stay put relative to the rider however
    // wide the window gets. On a narrow column the gap
    // and pitch shrink to fit, as before. Panel height
    // fits the three rows with the row gap to spare
    // (two fitted rows where the height allows, the
    // list scrolling inside); rows never share vertical
    // space, so panels cannot overlap at any size.
    public void Layout()
    {
      if (this.Size.X <= 0f || this.Size.Y <= 0f)
      {
        return;
      }

      float rowGap = GameTheme.RiderLab.SlotRowGap;
      float panelH = Mathf.Min(GameTheme.RiderLab.SlotPanelTwoRowHeight,
        (this.Size.Y - 2f * rowGap) / 3f);
      panelH = Mathf.Max(panelH, GameTheme.RiderLab.SlotPanelMinHeight);
      float scrollH = panelH >= GameTheme.RiderLab.SlotPanelTwoRowHeight
        ? 2f * GameTheme.RiderLab.SlotRowPitch + GameTheme.RiderLab.SlotListSeparation
        : Mathf.Max(GameTheme.RiderLab.SlotMinScrollHeight,
            panelH - GameTheme.RiderLab.SlotPanelOverhead);
      float capW = Mathf.Max(0f, (this.Size.X - GameTheme.RiderLab.SlotColumnGap) * 0.5f);
      float maxSideW = 0f;
      float maxH = 0f;
      foreach (var (id, panel) in this.Panels)
      {
        float needW = panel.GetCombinedMinimumSize().X;
        if (panel is SlotPanel slotPanel)
        {
          needW = Mathf.Max(needW, slotPanel.NeedW);
          if (slotPanel.Scroll != null)
          {
            slotPanel.Scroll.CustomMinimumSize = new Vector2(0f, scrollH);
          }
        }
        float panelW = Mathf.Min(Mathf.Max(needW, GameTheme.RiderLab.SlotPanelMinWidth), capW);
        // The 170px floor must not itself defeat the
        // narrow-column cap: on a very small screen the
        // panel may shrink below the floor so all five
        // slots stay inside the centre column.
        panel.CustomMinimumSize = new Vector2(
          Mathf.Min(GameTheme.RiderLab.SlotPanelMinWidth, capW),
          GameTheme.RiderLab.SlotPanelMinHeight);
        panel.Size = new Vector2(panelW, panelH);
        // Measure the actual size: content minimum can
        // hold a panel a pixel taller than assigned, and
        // the formation must still land inside the column.
        if (this.Positions[id] != SlotPosition.Chest)
        {
          maxSideW = Mathf.Max(maxSideW, panel.Size.X);
        }
        maxH = Mathf.Max(maxH, panel.Size.Y);
      }
      float centreX = this.Size.X * 0.5f;
      float centreY = this.Size.Y * 0.5f;
      float gap = Mathf.Clamp(GameTheme.RiderLab.SlotCentreGap,
        GameTheme.RiderLab.SlotColumnGap, Mathf.Max(GameTheme.RiderLab.SlotColumnGap, this.Size.X - 2f * maxSideW));
      float pitch = Mathf.Min((this.Size.Y - maxH) * 0.5f, GameTheme.RiderLab.SlotRowPitchMax);
      foreach (var (id, panel) in this.Panels)
      {
        var pos = this.Positions[id];
        float x = pos switch
        {
          SlotPosition.LeftShoulder or SlotPosition.LeftHand or SlotPosition.ChestLeft =>
            centreX - gap * 0.5f - panel.Size.X,
          SlotPosition.RightShoulder or SlotPosition.RightHand or SlotPosition.ChestRight =>
            centreX + gap * 0.5f,
          _ => centreX - panel.Size.X * 0.5f,
        };
        float rowCentreY = pos switch
        {
          SlotPosition.LeftShoulder or SlotPosition.RightShoulder => centreY - pitch,
          SlotPosition.LeftHand or SlotPosition.RightHand => centreY + pitch,
          _ => centreY,
        };
        panel.Position = new Vector2(x, rowCentreY - panel.Size.Y * 0.5f);
      }
    }
  }
}
