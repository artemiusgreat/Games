using Godot;
using Titans.Definitions;

namespace Titans;

// Status-panel part cells (split out of Titans.Hud.Update.cs
// for the file-size cap): the per-part bars under the
// player's pool bar - destroyable slots only, with the
// torso cell keyed on the rider's torso weapon slot.
public partial class Titans
{
  private void UpdatePartCells()
  {
    // Per-part status cells (player rider).
    foreach (var (id, cell) in this.PartCells)
    {
      var cellBox = cell.Lab.GetParent() as Control;
      if (id == PartId.Torso)
      {
        // The torso carries no part HP of its own - its
        // damage is the hull pool. The cell shows only
        // when the rider's torso has a weapon slot
        // (owner, 2026-12-08), filled with the pool
        // fraction; no torso slot, no TORSO line.
        bool hasSlot = false;
        foreach (var sd in this.PlayerSpec.Slots)
        {
          if (sd.Id == PartId.Torso) { hasSlot = true; break; }
        }

        if (cellBox != null) { cellBox.Visible = hasSlot; }
        if (!hasSlot) { continue; }
        float poolFrac = this.PlayerSpec.MaxHp > 0f ? this.HpPlayer / this.PlayerSpec.MaxHp : 0f;
        cell.Bar.Value = poolFrac;
        var tfg = cell.Bar.GetThemeStylebox("fill") as StyleBoxFlat;
        if (tfg != null)
        {
          var torsoColor = GameTheme.Team.PartFill;
          if (this.HpPlayer <= 0f) { torsoColor = GameTheme.Team.DeadFill; }
          else if (poolFrac < GameTheme.Team.PartLowHealthFraction) { torsoColor = GameTheme.Team.PartWarningFill; }
          tfg.BgColor = torsoColor;
        }

        SetHudLabelColor(cell.Lab,
                  this.HpPlayer <= 0f ? GameTheme.Team.DeadLabelText : GameTheme.Team.PartText);
        continue;
      }

      var part = this.PartsPlayer.GetPart(id);
      if (part == null) { if (cellBox != null) { cellBox.Visible = false; } continue; } // chassis lacks this part (Hector: no pods)
      if (cellBox != null)
      {
        cellBox.Visible = true;
      }

      float frac = part.MaxHp > 0f ? part.Hp / part.MaxHp : 0f;
      cell.Bar.Value = frac;
      var fg = cell.Bar.GetThemeStylebox("fill") as StyleBoxFlat;
      if (fg != null)
      {
        var fillColor = GameTheme.Team.PartFill;
        if (part.Destroyed) { fillColor = GameTheme.Team.DeadFill; }
        else if (frac < GameTheme.Team.PartLowHealthFraction) { fillColor = GameTheme.Team.PartWarningFill; }
        fg.BgColor = fillColor;
      }

      SetHudLabelColor(cell.Lab,
                part.Destroyed ? GameTheme.Team.DeadLabelText : GameTheme.Team.PartText);
    }
  }

}
