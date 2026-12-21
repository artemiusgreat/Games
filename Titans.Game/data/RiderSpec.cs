namespace Titans.Definitions;

// Pure game data - no engine references. A rider spec is its tonnage
// plus the weapon slots the RiderLab can fill. Slot weight capacity is
// the rule that keeps a light rider from carrying a heavy rider's gun.

public sealed class RiderSpec
{
  public RiderId Id { get; set; }
  public string Name { get; set; }
  // House affiliation (owner, 2026-11-23; recategorized
  // by fit, 2026-12-06): five houses - Harpies, Scorpions,
  // Hounds, Shadows, Dragons. (The house the data called
  // Ravens takes its spec name, Harpies, with the moves.)
  // Typed since the shields implementation (2026-12-07): the
  // shield matrix keys off it.
  public House House { get; set; }
  // The factory-fitted shield's class (owner,
  // 2026-12-12): shields run the same 1..10 ladder as
  // weapons and riders. A rider leaves the factory
  // with a shield of its own class; capacity is
  // 50 x (shield class + 2) (spec rev. 6 section 2).
  public int ShieldClass => this.Class;
  public float ShieldCapacity => CombatMath.ShieldCapacity(this.ShieldClass);
  public float Tonnage { get; set; }
  public bool JumpCapable { get; set; } // chassis can mount jump jets (thrusters)
  // The factory thrusters' class (owner,
  // 2026-12-12): thrusters run the 1..10 ladder
  // like weapons and shields, factory fit is the
  // rider's own class; power and recharge scale
  // with the class (CombatMath).
  public int ThrusterClass => this.Class;
  public SlotDef[] Slots { get; set; }

  // Chassis data the duel builds the walker from (round 22: the
  // lab lets each side pick its rider, so everything model-bound
  // lives here, not in the duel's construction code).
  public string ModelPath { get; set; }
  // The framed silhouette icon left of the player's
  // HUD title (owner, 2026-12-14), front-on per-part
  // layer renders of ModelPath; Paths holds the file
  // prefix reference.
  public string IconPath { get; set; }
  // The rider's class (spec section 4): from tonnage, the
  // ladder every pool and gate reads.
  public int Class => CombatMath.ClassOf(this.Tonnage);
  // Main pool (spec section 2): hull of the rider's class.
  public float MaxHp => CombatMath.HullCapacity(this.Class);
  public float Height { get; set; } // hit-capsule height
  public float Radius { get; set; } // collision / hit capsule radius
  public float StepTime { get; set; }
  public float StepThreshold { get; set; }
  public float StepLift { get; set; }
  public float Accel { get; set; }
  public float BaseSpeed { get; set; } // chassis walk speed before the weight-class factor.
                                       // 50/9 u/s (owner, 2026-11-14): chosen so the class
                                       // walks read round in kmh - Light 26, Medium 20,
                                       // Heavy 15 (x3 run: 78 / 60 / 45).
                                       // Weight-class speed (owner, 2026-11-06): a MEDIUM rider moves at
                                       // the chassis' defined speed, a LIGHT rider faster, a HEAVY rider
                                       // slower. MaxSpeed is the effective walk speed every movement
                                       // reader uses; class thresholds match the weight bands above.
  public float ClassSpeedFactor => this.Tonnage < 40f ? 1.30f : this.Tonnage < 60f ? 1.00f : 0.75f;
  public float MaxSpeed => this.BaseSpeed * this.ClassSpeedFactor;
  public bool FlipKneePole { get; set; } // plantigrade: knees bend forward
  public bool SagittalKneePole { get; set; } // legs track in the sagittal plane only: the rest pole's lateral part is dropped, its side kept

  public SlotDef Slot(PartId id)
  {
    foreach (var s in this.Slots)
    {
      if (s.Id == id)
      {
        return s;
      }
    }

    return null;
  }
}

public static partial class RiderSpecs
{
  // Acceleration tiers for the table below (owner,
  // 2026-11-25: no bare numbers - every Accel in the specs
  // is one of these named constants of this class. The two
  // 3.2 entries round to AccelStandard per the rounding
  // rule.)
  private const float AccelStandard = 3f;
  private const float AccelBrisk = 3.4f;
  private const float AccelNimble = 4.2f;

  // Weapon capacity rule (owner, 2026-10-31, MW4 RiderLab
  // model): the chassis tonnage IS the weapon budget - the
  // slot caps sum to exactly the tonnage (75t rider -> 75t of
  // mounts, 100t -> 100t). Per-slot caps still gate what a
  // single mount can hold.

  public static readonly RiderSpec Enyo = new()
  {
    Id = RiderId.Enyo,
    Name = "ENYO",
    Tonnage = 75f,
    House = House.Harpies,
    JumpCapable = true,
    ModelPath = Paths.EnyoModel,
    IconPath = Paths.EnyoIcon,
    Height = 13f,
    Radius = 2.0f,
    StepTime = 0.46f,
    StepThreshold = 1.7f,
    StepLift = 0.9f,
    Accel = AccelNimble,
    BaseSpeed = 50f / 9f,
    FlipKneePole = false,
    // Three types on every rider (owner, 2026-11-12):
    // Energy, Cannons, Rockets. Enyo's cannons ride a
    // chest mount (pool-owned torso part). And because
    // the chassis reads
    // naturally symmetrical, its slot tonnage splits
    // EQUALLY left/right (owner): arms 10 + 10, pods
    // 21 + 21, the 13t chest mount on the centreline -
    // caps still sum to the 75t budget.
    Slots = new[]
      {
            new SlotDef { Id = PartId.ArmL, Display = "LEFT ARM", Type = WeaponSlotType.Energy, MaxWeight = 10f },
            new SlotDef { Id = PartId.ArmR, Display = "RIGHT ARM", Type = WeaponSlotType.Energy, MaxWeight = 10f },
            new SlotDef { Id = PartId.Torso, Display = "CHEST", Type = WeaponSlotType.Ballistic, MaxWeight = 13f },
            new SlotDef { Id = PartId.PodL, Display = "LEFT POD", Type = WeaponSlotType.Missile, MaxWeight = 21f },
            new SlotDef { Id = PartId.PodR, Display = "RIGHT POD", Type = WeaponSlotType.Missile, MaxWeight = 21f },
        }
  };

  // Mirrored symmetry (owner, 2026-11-12, final word):
  // weapon symmetry binds the body's own mounts - arms,
  // legs, waist - so both arms of a rider carry the SAME
  // type and no weapon type fires from a single arm. The
  // other type lives on the centre mounts or pairs on
  // both arms itself. Pods sit outside the rule, with one
  // constraint: every pod on the roster is a missile
  // mount. Every rider also carries all three types.
  // Every chassis the lab can offer. Adding a rider = one new
  // RiderSpec + one entry here (+ its RiderParts layout and model).
  // AJAX (shield mech, original design, 85t Heavy): the wall -
  // a turret cannon up top, a twin-AC gun arm, a missile rack
  // on the left shoulder, and a small energy mount in the
  // shield arm. Caps sum to the 85t budget.
  public static readonly RiderSpec Medea = new()
  {
    Id = RiderId.Medea,
    Name = "MEDEA",
    Tonnage = 85f,
    House = House.Harpies,
    JumpCapable = false,
    ModelPath = Paths.MedeaModel,
    IconPath = Paths.MedeaIcon,
    Height = 12.0f,
    Radius = 2.2f,
    StepTime = 0.56f,
    StepThreshold = 1.7f,
    StepLift = 0.95f,
    Accel = AccelStandard,
    BaseSpeed = 50f / 9f,
    FlipKneePole = false,
    Slots = new[]
      {
            new SlotDef { Id = PartId.Torso, Display = "TURRET", Type = WeaponSlotType.Ballistic, MaxWeight = 26f },
            new SlotDef { Id = PartId.ArmR, Display = "RIGHT ARM", Type = WeaponSlotType.Energy, MaxWeight = 24f },
            new SlotDef { Id = PartId.ArmL, Display = "LEFT ARM", Type = WeaponSlotType.Energy, MaxWeight = 15f },
            new SlotDef { Id = PartId.PodL, Display = "LEFT LAUNCHER", Type = WeaponSlotType.Missile, MaxWeight = 10f },
            new SlotDef { Id = PartId.PodR, Display = "RIGHT LAUNCHER", Type = WeaponSlotType.Missile, MaxWeight = 10f },
        }
  };

  // DEMETER (100t Heavy): grouped build from the owner's
  // Demeter.blend (2026-12-20) on the shared bird-leg rig
  // (knees backward, same bones as Enyo/Theseus). Two
  // missile launchers, one per shoulder, so the old single
  // 20t left-shoulder missile slot splits 10+10. Energy
  // sits in both arms and the cannons move to the torso
  // (owner, 2026-12-20 item 3: no rider fires all its
  // energy from one chest point; Demeter has no chest-
  // cannon parts, so the torso mount takes the ballistic
  // pair). Caps sum to 100t.
  public static readonly RiderSpec Demeter = new()
  {
    Id = RiderId.Demeter,
    Name = "DEMETER",
    Tonnage = 100f,
    House = House.Dragons,
    JumpCapable = false,
    ModelPath = Paths.DemeterModel,
    IconPath = Paths.DemeterIcon,
    Height = 13.5f,
    Radius = 2.5f,
    StepTime = 0.62f,
    StepThreshold = 1.7f,
    StepLift = 0.95f,
    Accel = AccelStandard,
    BaseSpeed = 50f / 9f,
    FlipKneePole = false,
    Slots = new[]
      {
            new SlotDef { Id = PartId.ArmL, Display = "LEFT ARM", Type = WeaponSlotType.Energy, MaxWeight = 20f, AnchorForward = 2.5f },
            new SlotDef { Id = PartId.ArmR, Display = "RIGHT ARM", Type = WeaponSlotType.Energy, MaxWeight = 20f, AnchorForward = 2.5f },
            new SlotDef { Id = PartId.Torso, Display = "TORSO", Type = WeaponSlotType.Ballistic, MaxWeight = 40f },
            new SlotDef { Id = PartId.PodL, Display = "LEFT LAUNCHER", Type = WeaponSlotType.Missile, MaxWeight = 10f },
            new SlotDef { Id = PartId.PodR, Display = "RIGHT LAUNCHER", Type = WeaponSlotType.Missile, MaxWeight = 10f },
        }
  };

  // THESEUS (95t Heavy): grouped build from the owner's
  // Theseus.blend (2026-12-20) on the shared bird-leg rig
  // (knees backward, same bones as Enyo/Demeter). The
  // sculpt is mirrored now: a shoulder cannon per side
  // (the PodL/PodR missile mounts), chest cannons as
  // breakable GunL/GunR parts, arm cannons both sides.
  // Energy is distributed and symmetric (owner,
  // 2026-12-20 item 3): an energy slot inside each arm
  // plus the chest energy slot, so no volley leaves from
  // a single chest point; the ballistic pair rides the
  // chest-cannon groups. Caps sum to 95t.
  public static readonly RiderSpec Theseus = new()
  {
    Id = RiderId.Theseus,
    Name = "THESEUS",
    Tonnage = 95f,
    House = House.Hounds,
    JumpCapable = false,
    ModelPath = Paths.TheseusModel,
    IconPath = Paths.TheseusIcon,
    Height = 13.5f,
    Radius = 2.4f,
    StepTime = 0.60f,
    StepThreshold = 1.7f,
    StepLift = 0.95f,
    Accel = AccelStandard,
    BaseSpeed = 50f / 9f,
    FlipKneePole = false,
    Slots = new[]
      {
            new SlotDef { Id = PartId.ArmL, Display = "LEFT ARM", Type = WeaponSlotType.Energy, MaxWeight = 15f, AnchorForward = 2f },
            new SlotDef { Id = PartId.ArmR, Display = "RIGHT ARM", Type = WeaponSlotType.Energy, MaxWeight = 15f, AnchorForward = 2f },
            new SlotDef { Id = PartId.GunL, Display = "LEFT CHEST CANNON", Type = WeaponSlotType.Ballistic, MaxWeight = 14f, AnchorForward = 0.5f },
            new SlotDef { Id = PartId.GunR, Display = "RIGHT CHEST CANNON", Type = WeaponSlotType.Ballistic, MaxWeight = 14f, AnchorForward = 0.5f },
            new SlotDef { Id = PartId.Torso, Display = "CHEST", Type = WeaponSlotType.Energy, MaxWeight = 9f },
            new SlotDef { Id = PartId.PodL, Display = "LEFT SHOULDER CANNON", Type = WeaponSlotType.Missile, MaxWeight = 14f },
            new SlotDef { Id = PartId.PodR, Display = "RIGHT SHOULDER CANNON", Type = WeaponSlotType.Missile, MaxWeight = 14f },
        }
  };

  // HERMES (Orion, 75t Heavy): Tripo sculpt with its own
  // Mixamo skeleton, adopted 2026-11-16 at the owner's word
  // ("it should already contain rigs, use them") - the file's
  // joints are the game's joints, renamed to the game bone
  // vocabulary; fragments were split into loose islands and
  // bound rigidly, one bone per island, by surface-area
  // majority across the joint planes (the Demeter shin rule).
  // The sculpt: autocannon right arm, laser left arm, the
  // LRM honeycomb on the left shoulder (its own pod part),
  // recessed cockpit between the shoulders (Radius 2.0 is the
  // torso's honest half-width; the head sits back, hard to
  // snipe from the front - sculpt-true). Knee pole measured
  // +0.58 forward of the hip-ankle line - no mirror. Caps
  // sum to the 75t budget; all three types aboard.
  public static readonly RiderSpec Hermes = new()
  {
    Id = RiderId.Hermes,
    Name = "HERMES",
    Tonnage = 75f,
    House = House.Scorpions,
    JumpCapable = false,
    ModelPath = Paths.HermesModel,
    IconPath = Paths.HermesIcon,
    Height = 13f,
    Radius = 2.0f,
    StepTime = 0.46f,
    StepThreshold = 1.7f,
    StepLift = 0.9f,
    Accel = AccelNimble,
    BaseSpeed = 50f / 9f,
    FlipKneePole = false,
    Slots = new[]
      {
            new SlotDef { Id = PartId.ArmR, Display = "RIGHT ARM", Type = WeaponSlotType.Ballistic, MaxWeight = 24f },
            new SlotDef { Id = PartId.ArmL, Display = "LEFT ARM", Type = WeaponSlotType.Energy, MaxWeight = 16f },
            new SlotDef { Id = PartId.PodL, Display = "LRM RACK", Type = WeaponSlotType.Missile, MaxWeight = 21f },
            new SlotDef { Id = PartId.Torso, Display = "CHEST", Type = WeaponSlotType.Energy, MaxWeight = 14f },
        }
  };

  // HADES (75t Heavy): grouped build from Hades.blend
  // (2026-12-20), flat-foot forward-knee Mixamo rig like
  // Ares. Mirrored: arm + chest cannon per side (chest
  // cannons breakable GunL/GunR), shoulder blocks the
  // PodL/PodR missile mounts. Energy distributed as on
  // Theseus (owner, 2026-12-20 item 3): an energy slot
  // inside each arm plus the chest energy slot, the
  // ballistic pair on the chest cannons. Caps sum to
  // 75t.
  public static readonly RiderSpec Hades = new()
  {
    Id = RiderId.Hades,
    Name = "HADES",
    Tonnage = 75f,
    House = House.Dragons,
    JumpCapable = false,
    ModelPath = Paths.HadesModel,
    IconPath = Paths.HadesIcon,
    Height = 13.5f,
    Radius = 2.0f,
    StepTime = 0.52f,
    StepThreshold = 1.7f,
    StepLift = 0.95f,
    Accel = AccelBrisk,
    BaseSpeed = 50f / 9f,
    FlipKneePole = false,
    Slots = new[]
      {
            new SlotDef { Id = PartId.ArmL, Display = "LEFT ARM", Type = WeaponSlotType.Energy, MaxWeight = 10f, AnchorForward = 2f },
            new SlotDef { Id = PartId.ArmR, Display = "RIGHT ARM", Type = WeaponSlotType.Energy, MaxWeight = 10f, AnchorForward = 2f },
            new SlotDef { Id = PartId.GunL, Display = "LEFT CHEST CANNON", Type = WeaponSlotType.Ballistic, MaxWeight = 15f, AnchorForward = 0.5f },
            new SlotDef { Id = PartId.GunR, Display = "RIGHT CHEST CANNON", Type = WeaponSlotType.Ballistic, MaxWeight = 15f, AnchorForward = 0.5f },
            new SlotDef { Id = PartId.Torso, Display = "CHEST", Type = WeaponSlotType.Energy, MaxWeight = 5f },
            new SlotDef { Id = PartId.PodL, Display = "LEFT SHOULDER", Type = WeaponSlotType.Missile, MaxWeight = 10f },
            new SlotDef { Id = PartId.PodR, Display = "RIGHT SHOULDER", Type = WeaponSlotType.Missile, MaxWeight = 10f },
        }
  };

  // ARES (grouped build, 85t Heavy, owner 2026-12-17): two
  // missile launchers on the back, two handguns, two chest
  // cannons - 2 missile slots, 2 laser slots, 2 cannon
  // slots, mirrored left/right. The launchers raise the
  // raw model height from 1.0 to 1.097, so Height 14 keeps
  // the body at its previous scale (13 x 1.097 rounds to
  // 14). Knee pole measured forward - no mirror. Caps are
  // 14t on every slot (six mirrored slots cannot sum to
  // the odd 85t, so they sum to 84t); defaults fill every
  // slot to 84t. Each chest cannon's anchor offset puts
  // its muzzle on its own FrontCannon group centre, pushed
  // forward so the shot clears the barrel.
  public static readonly RiderSpec Ares = new()
  {
    Id = RiderId.Ares,
    Name = "ARES",
    Tonnage = 85f,
    House = House.Scorpions,
    JumpCapable = false,
    ModelPath = Paths.AresModel,
    IconPath = Paths.AresIcon,
    Height = 14.0f,
    Radius = 2.3f,
    StepTime = 0.56f,
    StepThreshold = 1.7f,
    StepLift = 0.95f,
    Accel = AccelStandard,
    BaseSpeed = 50f / 9f,
    FlipKneePole = false,
    Slots = new[]
      {
            new SlotDef { Id = PartId.ArmL, Display = "LEFT HANDGUN", Type = WeaponSlotType.Energy, MaxWeight = 14f },
            new SlotDef { Id = PartId.ArmR, Display = "RIGHT HANDGUN", Type = WeaponSlotType.Energy, MaxWeight = 14f },
            new SlotDef { Id = PartId.PodL, Display = "LEFT LAUNCHER", Type = WeaponSlotType.Missile, MaxWeight = 14f },
            new SlotDef { Id = PartId.PodR, Display = "RIGHT LAUNCHER", Type = WeaponSlotType.Missile, MaxWeight = 14f },
            new SlotDef { Id = PartId.GunL, Display = "LEFT CHEST CANNON", Type = WeaponSlotType.Ballistic, MaxWeight = 14f, AnchorForward = 0.5f },
            new SlotDef { Id = PartId.GunR, Display = "RIGHT CHEST CANNON", Type = WeaponSlotType.Ballistic, MaxWeight = 14f, AnchorForward = 0.5f },
        }
  };

  // AMADEUS (90t Heavy): grouped build from Amadeus.blend
  // (2026-12-20), claw-foot forward-knee rig from the
  // file. Two back pods, arm cannons, chest cannon plus
  // chest laser per side. Arms 20+20 ballistic, pods
  // 15+15 missile, chest groups 10+10 energy; caps sum
  // to 90t.
  public static readonly RiderSpec Amadeus = new()
  {
    Id = RiderId.Amadeus,
    Name = "AMADEUS",
    Tonnage = 90f,
    House = House.Shadows,
    JumpCapable = false,
    ModelPath = Paths.AmadeusModel,
    IconPath = Paths.AmadeusIcon,
    Height = 13.5f,
    Radius = 2.3f,
    StepTime = 0.58f,
    StepThreshold = 1.7f,
    StepLift = 0.95f,
    Accel = AccelStandard,
    BaseSpeed = 50f / 9f,
    FlipKneePole = false,
    Slots = new[]
      {
            new SlotDef { Id = PartId.ArmL, Display = "LEFT ARM", Type = WeaponSlotType.Ballistic, MaxWeight = 20f },
            new SlotDef { Id = PartId.ArmR, Display = "RIGHT ARM", Type = WeaponSlotType.Ballistic, MaxWeight = 20f },
            new SlotDef { Id = PartId.PodL, Display = "LEFT POD", Type = WeaponSlotType.Missile, MaxWeight = 15f },
            new SlotDef { Id = PartId.PodR, Display = "RIGHT POD", Type = WeaponSlotType.Missile, MaxWeight = 15f },
            new SlotDef { Id = PartId.GunL, Display = "LEFT CHEST", Type = WeaponSlotType.Energy, MaxWeight = 10f },
            new SlotDef { Id = PartId.GunR, Display = "RIGHT CHEST", Type = WeaponSlotType.Energy, MaxWeight = 10f },
        }
  };

  public static readonly RiderSpec[] AvailableRiders = { Enyo, Demeter, Medea, Theseus, Hermes, Hades, Ares, Amadeus };

  // The free-for-all's third rider is drawn from this
  // priority list: the first entry that is not already the
  // enemy. Roster data (the two original chassis, in
  // seniority order) - extending the rotation is a data
  // edit, never an engine branch.
  public static readonly RiderSpec[] FfaPartnerPriority = { Demeter, Enyo };

}

