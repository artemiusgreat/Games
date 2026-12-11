namespace Titans.Definitions;

// Pure game data - no engine references, so the catalog, the loadout
// rules and the knockdown math can move to another engine as-is.
// Weapon weights drive two things: the RiderLab slot capacities and the
// knockdown rule (cumulative impact weight vs rider tonnage).

/// <summary>Weapon definition ids (owner, 2026-11-25: an enum,
/// not strings - the WeaponDef catalog keys). No string form is
/// kept: nothing outside the process names a weapon (unlike
/// bone names, which must match the FBX skeletons). Moved to
/// Titans.Core with WeaponDef (step 3, phase 3a).</summary>
public enum WeaponId { SmallLaser, MediumLaser, LargeLaser, Ppc, MachineGun, Autocannon, HeavyCannon, Srm, Lrm }

public enum WeaponSlotType { Energy, Ballistic, Missile }

// The damage-step family a weapon volleys on (owner,
// 2026-12-11): lasers, cannons, the machine gun and
// missiles each carry their own volley step, so the
// step cannot key on the slot type alone (the machine
// gun shares Ballistic with the cannons). Data on the
// definition, like every other per-weapon difference -
// the PPC rides with the lasers as the other energy
// beam. CombatMath owns the step values.
public enum DamageFamily { Laser, Cannon, MachineGun, Missile }

// Energy beam look: the PPC's blue bolt vs the lasers' red.
public enum BeamKind { Laser, Ppc }

public sealed class WeaponDef
{
  public WeaponId Id { get; set; }
  public string Name { get; set; }
  public string ShortName { get; set; }    // panel row label
  public WeaponSlotType Type { get; set; }
  public DamageFamily VolleyFamily { get; set; }
  public float Weight { get; set; }        // tons (per launcher for missile packs)
  // Damage is NOT data any more (spec section 1, owner's
  // 2026-12-07 ruling): a fitted weapon's shot damage is
  // CombatMath.ShotDamage of its fitted class, its own
  // cooldown and its firing family - see Houses.cs.
  public float Cooldown { get; set; }      // seconds
  public int Rockets { get; set; }         // missile packs only: rockets per salvo
  public float Splash { get; set; }        // splash radius, 0 = direct only
                                           // Ballistic weapons only: the shell's muzzle velocity (u/s).
                                           // THE place to tune bullet speed - the player volley and the
                                           // AI gunnery both read it from here. All cannons share the
                                           // autocannon's 420 (owner: medium and large match the
                                           // smallest cannon); the machine gun keeps its slow 85 u/s
                                           // tracer stream (owner's standing exception).
  public float MuzzleSpeed { get; set; }
  // Effective range in world units, as shown in the lab - and
  // ENFORCED by the firing code (owner): each weapon reaches
  // exactly its own Range and no further. Lasers/PPC resolve
  // per weapon on the view ray up to their Range; ballistic
  // shells burn out at theirs; missile salvos solve onto the
  // aim point clamped to theirs. The figures sit on the
  // owner's round-kilometre ladder (2026-11-14, superseding
  // the Sarna MW4 table): 0.25 / 0.5 / 0.75 / 1 / 1.25 / 1.5
  // km - SL, MG and SRM at 0.25; ML at 0.5; LL,
  // Autocannon and Heavy Cannon at 0.75; PPC at 1; LRM at
  // 1.5. In world units (1 unit = 0.001 km): 250 / 500 /
  // 750 / 1000 / 1250 / 1500.
  public float Range { get; set; }
  // True when the RiderLab offers this weapon for mounting.
  // Resolution (ById, loadouts, knockdown weight) never
  // consults it - it only filters the lab's pick list.
  public bool CatalogListed { get; set; }
  // Presentation and ballistics that used to be per-id
  // conditionals in the firing code - data now, read
  // generically like every other field.
  public BeamKind Beam { get; set; }          // energy weapons: beam look
  public float SfxPitch { get; set; }         // cannon report: pitch offset (semitones)
  public float SfxRate { get; set; }         // cannon report: rate scale
  public float RocketBaseSpeed { get; set; }  // missile packs: solver base speed
  public float RocketGravity { get; set; }    // missile packs: solver gravity
  public float RocketTofMax { get; set; }     // missile packs: time-of-flight cap
  // missile packs: per-rocket cone in degrees (both packs set 0 - every rocket converges on the reticle; LRM 2026-11-23, SRM 2026-11-25)
  public float RocketSpread { get; set; }

  public WeaponDef()
  {
    this.CatalogListed = true;
    this.SfxRate = 1f;
    this.RocketSpread = 1.1f;
  }

  public float PerRocketWeight => this.Rockets > 0 ? this.Weight / this.Rockets : this.Weight;
}

public static class WeaponCatalog
{
  public static readonly WeaponDef SmallLaser = new()
  {
    Id = WeaponId.SmallLaser,
    Name = "Small Laser",
    ShortName = "S LAS",
    Type = WeaponSlotType.Energy,
    VolleyFamily = DamageFamily.Laser,
    Weight = 1f,
    Cooldown = 0.25f,
    Range = 250f
  };
  public static readonly WeaponDef MediumLaser = new()
  {
    Id = WeaponId.MediumLaser,
    Name = "Medium Laser",
    ShortName = "M LAS",
    Type = WeaponSlotType.Energy,
    VolleyFamily = DamageFamily.Laser,
    Weight = 3f,
    Cooldown = 0.35f,
    Range = 500f
  };
  public static readonly WeaponDef LargeLaser = new()
  {
    Id = WeaponId.LargeLaser,
    Name = "Large Laser",
    ShortName = "LAS",
    Type = WeaponSlotType.Energy,
    VolleyFamily = DamageFamily.Laser,
    Weight = 5f,
    Cooldown = 0.45f,
    Range = 750f
  };
  public static readonly WeaponDef Ppc = new()
  {
    Id = WeaponId.Ppc,
    Name = "PPC",
    ShortName = "PPC",
    Type = WeaponSlotType.Energy,
    VolleyFamily = DamageFamily.Laser,
    Weight = 9f,
    Cooldown = 1.4f,
    Range = 1000f,
    Beam = BeamKind.Ppc
  };
  public static readonly WeaponDef MachineGun = new()
  {
    Id = WeaponId.MachineGun,
    Name = "Machine Gun",
    ShortName = "MG",
    Type = WeaponSlotType.Ballistic,
    VolleyFamily = DamageFamily.MachineGun,
    Weight = 2f,
    Cooldown = 0.12f,
    Range = 250f,
    MuzzleSpeed = 4000f,
    SfxPitch = -7f,
    SfxRate = 1.65f
  };
  public static readonly WeaponDef Autocannon = new()
  {
    Id = WeaponId.Autocannon,
    Name = "Autocannon",
    ShortName = "AC",
    Type = WeaponSlotType.Ballistic,
    VolleyFamily = DamageFamily.Cannon,
    Weight = 12f,
    Cooldown = 0.85f,
    Range = 750f,
    MuzzleSpeed = 4000f
  };
  public static readonly WeaponDef HeavyCannon = new()
  {
    Id = WeaponId.HeavyCannon,
    Name = "Heavy Cannon",
    ShortName = "HVY",
    Type = WeaponSlotType.Ballistic,
    VolleyFamily = DamageFamily.Cannon,
    Weight = 16f,
    Cooldown = 1.6f,
    Range = 750f,
    MuzzleSpeed = 4000f,
    SfxRate = 0.72f
  };
  // Missile packs are per-pod: a full salvo fires every alive pod's
  // pack. The default fit (LRM in both pods) reproduces the original
  // 8-rocket salvo, 4 with one pod lost.
  public static readonly WeaponDef Srm = new()
  {
    Id = WeaponId.Srm,
    Name = "SRM Pack",
    ShortName = "SRM",
    Type = WeaponSlotType.Missile,
    VolleyFamily = DamageFamily.Missile,
    Weight = 4f,
    Cooldown = 2.0f,
    Rockets = 3,
    Splash = 2.0f,
    Range = 250f,
    RocketBaseSpeed = 46f,
    RocketGravity = 9f,
    RocketTofMax = 1.6f,
    RocketSpread = 0f
  };
  public static readonly WeaponDef Lrm = new()
  {
    Id = WeaponId.Lrm,
    Name = "LRM Pack",
    ShortName = "LRM",
    Type = WeaponSlotType.Missile,
    VolleyFamily = DamageFamily.Missile,
    Weight = 10f,
    Cooldown = 3.5f,
    Rockets = 4,
    Splash = 3.0f,
    Range = 1500f,
    RocketBaseSpeed = 36f,
    RocketGravity = 11f,
    RocketTofMax = 2.2f,
    RocketSpread = 0f
  };

  public static readonly WeaponDef[] All =
  {
        SmallLaser, MediumLaser, LargeLaser, Ppc,
        MachineGun, Autocannon, HeavyCannon,
        Srm, Lrm
    };

  public static WeaponDef ById(WeaponId id)
  {
    foreach (var w in All)
    {
      if (w.Id == id)
      {
        return w;
      }
    }

    return null;
  }
}
