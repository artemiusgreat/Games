using System.Collections.Generic;
using Titans.Definitions;

namespace Titans.Core;

// One rocket of a planned salvo: which pod fires it, which
// pack it belongs to, and how long after the trigger pull.
public readonly struct SalvoShot
{
  public SalvoShot(float delay, bool left, WeaponDef def)
  {
    this.Delay = delay;
    this.Left = left;
    this.Def = def;
  }

  public float Delay { get; }

  public bool Left { get; }

  public WeaponDef Def { get; }
}

// Salvo planning (step 3, phase 3): each pod fires every pack
// fitted in it (multi-fit); the pods interleave - left, right,
// left, right - and the launches stagger by a fixed step so
// the salvo leaves as a ripple, not a single clump.
public static class SalvoPlan
{
  public static List<SalvoShot> Order(IReadOnlyList<WeaponDef> leftPods, IReadOnlyList<WeaponDef> rightPods, float stagger)
  {
    var left = Expand(leftPods);
    var right = Expand(rightPods);
    var ordered = new List<SalvoShot>();
    int li = 0, ri = 0;
    while (li < left.Count || ri < right.Count)
    {
      if (li < left.Count)
      {
        ordered.Add(new SalvoShot(ordered.Count * stagger, true, left[li++]));
      }

      if (ri < right.Count)
      {
        ordered.Add(new SalvoShot(ordered.Count * stagger, false, right[ri++]));
      }
    }

    return ordered;
  }

  private static List<WeaponDef> Expand(IReadOnlyList<WeaponDef> pods)
  {
    var expanded = new List<WeaponDef>();
    foreach (var def in pods)
    {
      for (int i = 0; i < def.Rockets; i++)
      {
        expanded.Add(def);
      }
    }

    return expanded;
  }
}
