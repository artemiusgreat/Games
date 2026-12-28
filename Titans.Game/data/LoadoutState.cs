using System;
using System.Collections.Generic;

namespace Titans.Definitions;

// Pure game data - no engine references. A rider spec is its tonnage
// plus the weapon slots the RiderLab can fill. Slot weight capacity is
// the rule that keeps a light rider from carrying a heavy rider's gun.

// The player's current loadout: slot id -> weapon id (absent = empty).
// Assignment rules live here so the lab UI and any future UI share them.
public sealed class LoadoutState
{
  // A hardpoint fits as many weapons of its type as its tonnage
  // cap allows (owner, 2026-10-31: with one weapon per slot, the
  // 3-slot Demeter fielded less than the 4-slot Enyo despite
  // the bigger budget - slot count beat tonnage). The tonnage is
  // the real limit now, exactly like the MW4 lab.
  public Dictionary<PartId, List<WeaponId>> Equipped { get; }

  // Firing groups (owner): every fitted weapon belongs to a
  // group the PLAYER picks in the lab (the G-button on each
  // Installed weapons row) - the duel fires a group as one
  // volley and the HUD lists groups, not weapon types.
  // Stored parallel to Equipped (same slot, same index).
  // A weapon fitted without
  // an explicit pick takes the compact category default:
  // energy, ballistic, SRM and LRM in that order, numbered
  // sequentially over only the categories actually fitted
  // (owner, 2026-12-28: Enyo has no SRM, so its LRM is
  // group 3, not 4). Missiles stay split short/long
  // (owner, 2026-12-27), regroupable in the lab.
  public Dictionary<PartId, List<int>> GroupMap { get; }

  // Which GroupMap entries the player picked explicitly,
  // stored parallel to GroupMap exactly like it. Compact
  // renumbering after a fit/remove touches only the
  // entries still on their default, never an explicit pick.
  private Dictionary<PartId, List<bool>> ExplicitGroupMap { get; }

  // Fitted classes (owner's ruling, 2026-12-07): every
  // fitted weapon carries its own class, at most its
  // rider's - the carry gate. Stored parallel to Equipped
  // (same slot, same index), exactly like GroupMap. A
  // weapon fitted without an explicit pick takes the
  // rider's class, so factory fits are all own-class.
  public Dictionary<PartId, List<int>> ClassMap { get; }

  // The fitted shield's class (owner, 2026-12-12):
  // shields are classed 1..10 like weapons. The
  // factory fit is the rider's own class; choosing a
  // different shield arrives with trading (phase 3c),
  // so until then this only ever holds the factory
  // class. 0 means unset (a bare loadout) and reads
  // as the rider's class.
  public int ShieldClass { get; set; }

  public int ShieldClassFor(RiderSpec spec) =>
    this.ShieldClass >= CombatMath.MinClass && this.ShieldClass <= CombatMath.MaxClass
      ? this.ShieldClass : spec.ShieldClass;

  public float ShieldCapacityFor(RiderSpec spec) =>
    CombatMath.ShieldCapacity(this.ShieldClassFor(spec));

  public LoadoutState()
  {
    this.Equipped = new();
    this.GroupMap = new();
    this.ExplicitGroupMap = new();
    this.ClassMap = new();
  }
  public const int MaxGroup = 6;

  // The default-group categories in their fixed order.
  // A category's group number is its rank among the
  // categories present in this loadout, so an absent
  // category leaves no gap in the numbering.
  private enum DefaultCategory { Energy, Ballistic, Srm, Lrm }

  private const int DefaultCategoryCount = 4;

  private static DefaultCategory CategoryFor(WeaponDef def)
  {
    switch (def?.Type)
    {
      case WeaponSlotType.Ballistic:
        return DefaultCategory.Ballistic;
      case WeaponSlotType.Missile:
        return def.Id == WeaponId.Lrm ? DefaultCategory.Lrm : DefaultCategory.Srm;
      default:
        return DefaultCategory.Energy;
    }
  }

  private bool[] PresentCategories()
  {
    var present = new bool[DefaultCategoryCount];
    foreach (var ids in this.Equipped.Values)
    {
      foreach (var id in ids)
      {
        present[(int)LoadoutState.CategoryFor(WeaponCatalog.ById(id))] = true;
      }
    }

    return present;
  }

  // The compact default group for a weapon in this
  // loadout: 1 plus the number of earlier categories
  // actually fitted. A weapon whose category is not
  // fitted yet counts its own category, so the answer
  // is the group it would take if fitted now.
  public int DefaultGroupFor(WeaponDef def)
  {
    var present = this.PresentCategories();
    int category = (int)LoadoutState.CategoryFor(def);
    int group = 1;
    for (int i = 0; i < category; i++)
    {
      if (present[i])
      {
        group++;
      }
    }

    return group;
  }

  // Renumber every default (non-explicit) group after
  // the fitted set changes, so the categories present
  // always occupy groups 1..N with no gaps. Explicit
  // picks are left exactly as the player set them.
  private void RefreshDefaultGroups()
  {
    foreach (var (slotId, ids) in this.Equipped)
    {
      if (!this.GroupMap.TryGetValue(slotId, out var g))
      {
        this.GroupMap[slotId] = g = new List<int>();
      }

      if (!this.ExplicitGroupMap.TryGetValue(slotId, out var explicitPicks))
      {
        this.ExplicitGroupMap[slotId] = explicitPicks = new List<bool>();
      }

      for (int i = 0; i < ids.Count; i++)
      {
        while (g.Count <= i)
        {
          g.Add(1);
        }

        while (explicitPicks.Count <= i)
        {
          explicitPicks.Add(false);
        }

        if (!explicitPicks[i])
        {
          g[i] = this.DefaultGroupFor(WeaponCatalog.ById(ids[i]));
        }
      }
    }
  }

  public int GroupAt(PartId slotId, int index)
  {
    if (this.GroupMap.TryGetValue(slotId, out var g) && index >= 0 && index < g.Count)
    {
      return g[index];
    }

    var ids = this.WeaponsIn(slotId);
    return index >= 0 && index < ids.Count
        ? this.DefaultGroupFor(WeaponCatalog.ById(ids[index])) : 1;
  }

  public void SetGroup(PartId slotId, int index, int group)
  {
    var ids = this.WeaponsIn(slotId);
    if (index < 0 || index >= ids.Count)
    {
      return;
    }

    if (!this.GroupMap.TryGetValue(slotId, out var g))
    {
      g = new List<int>();
      for (int i = 0; i < ids.Count; i++)
      {
        g.Add(this.DefaultGroupFor(WeaponCatalog.ById(ids[i])));
      }

      this.GroupMap[slotId] = g;
    }

    if (!this.ExplicitGroupMap.TryGetValue(slotId, out var explicitPicks))
    {
      explicitPicks = new List<bool>();
      this.ExplicitGroupMap[slotId] = explicitPicks;
    }

    while (explicitPicks.Count < ids.Count)
    {
      explicitPicks.Add(false);
    }

    g[index] = Math.Clamp(group, 1, MaxGroup);
    explicitPicks[index] = true;
  }

  public int ClassAt(PartId slotId, int index, RiderSpec spec)
  {
    if (this.ClassMap.TryGetValue(slotId, out var c) && index >= 0 && index < c.Count)
    {
      return c[index];
    }

    return spec.Class;
  }

  // Jump jets (thrusters) mounted. Only meaningful on a JumpCapable
  // chassis; the duel's effective rule is spec.JumpCapable && JumpJets.
  public bool JumpJets { get; set; }

  // The mounted thrusters' class (owner,
  // 2026-12-12), explicit like the shield's: power
  // and recharge key off it. 0 means unset (a bare
  // loadout) and reads as the rider's class. The
  // on/off toggle above stays separate - removing
  // the thrusters keeps the chosen class.
  public int ThrusterClass { get; set; }

  public int ThrusterClassFor(RiderSpec spec) =>
    this.ThrusterClass >= CombatMath.MinClass && this.ThrusterClass <= CombatMath.MaxClass
      ? this.ThrusterClass : spec.ThrusterClass;

  public IReadOnlyList<WeaponId> WeaponsIn(PartId slotId) =>
      this.Equipped.TryGetValue(slotId, out var l) ? l : Array.Empty<WeaponId>();

  public WeaponDef FirstDef(PartId slotId) =>
      this.WeaponIn(slotId) is WeaponId id ? WeaponCatalog.ById(id) : null;

  public WeaponId? WeaponIn(PartId slotId) =>
      this.Equipped.TryGetValue(slotId, out var l) && l.Count > 0 ? l[0] : null;

  public float SlotWeight(PartId slotId)
  {
    float t = 0f;
    foreach (var id in this.WeaponsIn(slotId))
    {
      var w = WeaponCatalog.ById(id);
      if (w != null)
      {
        t += w.Weight;
      }
    }
    return t;
  }

  // Pure rule check (used live during drag hover): null = the weapon
  // fits, else the reason it does not. The class overload is
  // the carry gate: a weapon class above the rider's class
  // never fits, whatever the tonnage says.
  public string Check(RiderSpec spec, PartId slotId, WeaponDef weapon) =>
    this.Check(spec, slotId, weapon, spec.Class);

  public string Check(RiderSpec spec, PartId slotId, WeaponDef weapon, int weaponClass)
  {
    var slot = spec.Slot(slotId);
    if (slot == null)
    {
      return "no such slot";
    }

    if (weapon == null)
    {
      return "no weapon";
    }

    if (weaponClass > spec.Class)
    {
      return $"{weapon.Name} class {weaponClass} - a class {spec.Class} rider cannot carry above its class";
    }

    if (weapon.Type != slot.Type)
    {
      return $"{weapon.Name} is {weapon.Type} - the {slot.Display} hardpoint takes {slot.Type} only";
    }

    float left = slot.MaxWeight - this.SlotWeight(slotId);
    if (weapon.Weight > left)
    {
      return $"{weapon.Name} weighs {weapon.Weight:F0} - only {left:F0} left in the {slot.Display} hardpoint ({slot.MaxWeight:F0} max)";
    }

    return null;
  }

  // Adds the weapon to the hardpoint (multi-fit) at the
  // rider's own class unless a fitted class is given.
  // Returns null on success, else the reason the drop is
  // refused.
  public string TryAssign(RiderSpec spec, PartId slotId, WeaponDef weapon) =>
    this.TryAssign(spec, slotId, weapon, spec.Class);

  public string TryAssign(RiderSpec spec, PartId slotId, WeaponDef weapon, int weaponClass)
  {
    var err = this.Check(spec, slotId, weapon, weaponClass);
    if (err != null)
    {
      return err;
    }

    if (!this.Equipped.TryGetValue(slotId, out var l))
    {
      this.Equipped[slotId] = l = new List<WeaponId>();
    }

    l.Add(weapon.Id);
    if (!this.GroupMap.TryGetValue(slotId, out var g))
    {
      this.GroupMap[slotId] = g = new List<int>();
    }

    g.Add(1);
    if (!this.ExplicitGroupMap.TryGetValue(slotId, out var explicitPicks))
    {
      this.ExplicitGroupMap[slotId] = explicitPicks = new List<bool>();
    }

    explicitPicks.Add(false);
    if (!this.ClassMap.TryGetValue(slotId, out var c))
    {
      this.ClassMap[slotId] = c = new List<int>();
    }

    c.Add(weaponClass);
    this.RefreshDefaultGroups();
    return null;
  }

  // Removes the most recently added weapon from the hardpoint.
  public bool RemoveLast(PartId slotId, out WeaponId? removedId)
  {
    removedId = null;
    if (!this.Equipped.TryGetValue(slotId, out var l) || l.Count == 0)
    {
      return false;
    }

    removedId = l[l.Count - 1];
    l.RemoveAt(l.Count - 1);
    if (this.GroupMap.TryGetValue(slotId, out var g) && g.Count == l.Count + 1)
    {
      g.RemoveAt(g.Count - 1);
    }

    if (this.ExplicitGroupMap.TryGetValue(slotId, out var explicitPicks) && explicitPicks.Count == l.Count + 1)
    {
      explicitPicks.RemoveAt(explicitPicks.Count - 1);
    }

    if (this.ClassMap.TryGetValue(slotId, out var c) && c.Count == l.Count + 1)
    {
      c.RemoveAt(c.Count - 1);
    }

    if (l.Count == 0)
    {
      this.Equipped.Remove(slotId);
      this.GroupMap.Remove(slotId);
      this.ExplicitGroupMap.Remove(slotId);
      this.ClassMap.Remove(slotId);
    }

    this.RefreshDefaultGroups();
    return true;
  }

  // Removes one specific fitted weapon (the lab's list rows).
  public bool RemoveAt(PartId slotId, int index, out WeaponId? removedId)
  {
    removedId = null;
    if (!this.Equipped.TryGetValue(slotId, out var l) || index < 0 || index >= l.Count)
    {
      return false;
    }

    removedId = l[index];
    l.RemoveAt(index);
    if (this.GroupMap.TryGetValue(slotId, out var g) && index < g.Count)
    {
      g.RemoveAt(index);
    }

    if (this.ExplicitGroupMap.TryGetValue(slotId, out var explicitPicks) && index < explicitPicks.Count)
    {
      explicitPicks.RemoveAt(index);
    }

    if (this.ClassMap.TryGetValue(slotId, out var c) && index < c.Count)
    {
      c.RemoveAt(index);
    }

    if (l.Count == 0)
    {
      this.Equipped.Remove(slotId);
      this.GroupMap.Remove(slotId);
      this.ExplicitGroupMap.Remove(slotId);
      this.ClassMap.Remove(slotId);
    }

    this.RefreshDefaultGroups();
    return true;
  }

  public void Clear(PartId slotId)
  {
    this.Equipped.Remove(slotId);
    this.GroupMap.Remove(slotId);
    this.ExplicitGroupMap.Remove(slotId);
    this.ClassMap.Remove(slotId);
    this.RefreshDefaultGroups();
  }

  public void Strip()
  {
    this.Equipped.Clear();
    this.GroupMap.Clear();
    this.ExplicitGroupMap.Clear();
    this.ClassMap.Clear();
  }

  public float TotalWeaponWeight
  {
    get
    {
      float t = 0f;
      foreach (var l in this.Equipped.Values)
      {
        foreach (var id in l)
        {
          var w = WeaponCatalog.ById(id);
          if (w != null)
          {
            t += w.Weight;
          }
        }
      }

      return t;
    }
  }

  // The generic default-fit builder: any rider's factory
  // loadout is its row in RiderSpecs.DefaultFits, applied in
  // order. Thrusters come mounted exactly on the chassis that
  // can mount them (the old builders set the same values).
  public static LoadoutState DefaultFor(RiderSpec spec)
  {
    var l = new LoadoutState();
    l.JumpJets = spec.JumpCapable;
    l.ThrusterClass = spec.ThrusterClass;
    l.ShieldClass = spec.ShieldClass;
    if (RiderSpecs.DefaultFits.TryGetValue(spec.Id, out var fit))
    {
      foreach (var (slot, weapons) in fit)
      {
        foreach (var wid in weapons)
        {
          l.TryAssign(spec, slot, WeaponCatalog.ById(wid));
        }
      }
    }

    return l;
  }
}
