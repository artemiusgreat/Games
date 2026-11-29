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
  // 3-slot Hector fielded less than the 4-slot Enyo despite
  // the bigger budget - slot count beat tonnage). The tonnage is
  // the real limit now, exactly like the MW4 lab.
  public System.Collections.Generic.Dictionary<PartId, System.Collections.Generic.List<WeaponId>> Equipped { get; }

  // Firing groups (owner): every fitted weapon belongs to a
  // group the PLAYER picks in the lab (the G-button on each
  // fitted row) - the duel fires a group as one volley and the
  // HUD lists groups, not weapon types. Stored parallel to
  // Equipped (same slot, same index). A weapon fitted without
  // an explicit pick takes the type default, which reproduces
  // the old type grouping (energy 1, ballistic 2, missile 3).
  public System.Collections.Generic.Dictionary<PartId, System.Collections.Generic.List<int>> GroupMap { get; }

  public LoadoutState()
  {
    this.Equipped = new();
    this.GroupMap = new();
  }
  public const int MaxGroup = 6;

  public static int DefaultGroupFor(WeaponDef def) =>
      def == null ? 1
      : def.Type == WeaponSlotType.Energy ? 1
      : def.Type == WeaponSlotType.Ballistic ? 2 : 3;

  public int GroupAt(PartId slotId, int index)
  {
    if (this.GroupMap.TryGetValue(slotId, out var g) && index >= 0 && index < g.Count)
    {
      return g[index];
    }

    var ids = this.WeaponsIn(slotId);
    return index >= 0 && index < ids.Count
        ? DefaultGroupFor(WeaponCatalog.ById(ids[index])) : 1;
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
      g = new System.Collections.Generic.List<int>();
      for (int i = 0; i < ids.Count; i++)
      {
        g.Add(DefaultGroupFor(WeaponCatalog.ById(ids[i])));
      }

      this.GroupMap[slotId] = g;
    }
    g[index] = group < 1 ? 1 : group > MaxGroup ? MaxGroup : group;
  }

  // Jump jets (thrusters) fitted. Only meaningful on a JumpCapable
  // chassis; the duel's effective rule is spec.JumpCapable && JumpJets.
  public bool JumpJets { get; set; }

  public System.Collections.Generic.IReadOnlyList<WeaponId> WeaponsIn(PartId slotId) =>
      this.Equipped.TryGetValue(slotId, out var l) ? l : System.Array.Empty<WeaponId>();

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
  // fits, else the reason it does not.
  public string Check(RiderSpec spec, PartId slotId, WeaponDef weapon)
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

    if (weapon.Type != slot.Type)
    {
      return $"{weapon.Name} is {weapon.Type} - the {slot.Display} hardpoint takes {slot.Type} only";
    }

    float left = slot.MaxWeight - this.SlotWeight(slotId);
    if (weapon.Weight > left)
    {
      return $"{weapon.Name} weighs {weapon.Weight:F0}t - only {left:F0}t left in the {slot.Display} hardpoint ({slot.MaxWeight:F0}t max)";
    }

    return null;
  }

  // Adds the weapon to the hardpoint (multi-fit). Returns null on
  // success, else the reason the drop is refused.
  public string TryAssign(RiderSpec spec, PartId slotId, WeaponDef weapon)
  {
    var err = this.Check(spec, slotId, weapon);
    if (err != null)
    {
      return err;
    }

    if (!this.Equipped.TryGetValue(slotId, out var l))
    {
      this.Equipped[slotId] = l = new System.Collections.Generic.List<WeaponId>();
    }

    l.Add(weapon.Id);
    if (!this.GroupMap.TryGetValue(slotId, out var g))
    {
      this.GroupMap[slotId] = g = new System.Collections.Generic.List<int>();
    }

    g.Add(DefaultGroupFor(weapon));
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

    if (l.Count == 0) { this.Equipped.Remove(slotId); this.GroupMap.Remove(slotId); }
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

    if (l.Count == 0) { this.Equipped.Remove(slotId); this.GroupMap.Remove(slotId); }
    return true;
  }

  public void Clear(PartId slotId) { this.Equipped.Remove(slotId); this.GroupMap.Remove(slotId); }

  public void Strip()
  {
    this.Equipped.Clear();
    this.GroupMap.Clear();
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
  // order. Thrusters come fitted exactly on the chassis that
  // can mount them (the old builders set the same values).
  public static LoadoutState DefaultFor(RiderSpec spec)
  {
    var l = new LoadoutState();
    l.JumpJets = spec.JumpCapable;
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
