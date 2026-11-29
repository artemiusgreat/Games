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
  private sealed partial class PaperdollArea : Control
  {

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

  }
}
