using Godot;
using System.Linq;
using Titans.Core;
using Titans.Definitions;

namespace Titans;

// Titans module: firing, projectiles, damage and part consequences.
// (Aiming - the aim ray and reticle - lives in Combat/Titans.Aiming.cs;
// this file is part of the Combat folder: everything that aims or shoots.)
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  // Muzzle hardpoints: forearm weapons sit on the elbow bones
  // (the Hand_* parts are bound there), pushed forward along
  // the torso facing so the shot clears the arm.
  private static Vector3 ElbowMuzzle(RiderWalker w, bool left)
  {
    var bone = w.BoneWorldPos(left ? Bones.ElbowL : Bones.ElbowR);
    return bone + RiderWalker.HeadingVec(w.TorsoYawWorld) * ElbowMuzzleForward;
  }

  private Vector3 PlayerMuzzle(bool left) => ElbowMuzzle(this.Player, left);

  // Where a fitted weapon fires from, by hardpoint: the waist
  // gun slot shoots from the waist gun, a chest mount from the
  // upper torso, arm slots from their elbows.
  private static Vector3 MuzzleFor(RiderWalker w, PartId slot)
  {
    if (slot == PartId.Gun)
    {
      return TorsoGunMuzzle(w);
    }

    if (slot == PartId.Torso)
    {
      var t = w.BoneWorldPos(Bones.Torso);
      return t + Vector3.Up * TorsoMuzzleUp + RiderWalker.HeadingVec(w.TorsoYawWorld) * TorsoMuzzleForward;
    }
    return ElbowMuzzle(w, slot != PartId.ArmR);
  }

  // Torso gun (the Hector's waist gun): torso bone origin plus a
  // right/up/forward offset in the torso frame. Used by whichever
  // seat pilots an Hector - its shells leave from the waist gun,
  // not the fist.
  private static Vector3 TorsoGunMuzzle(RiderWalker w)
  {
    var torso = w.BoneWorldPos(Bones.Torso);
    var fwd = RiderWalker.HeadingVec(w.TorsoYawWorld);
    var right = new Vector3(-fwd.Z, 0f, fwd.X);
    return torso + right * GunMuzzleRight + fwd * GunMuzzleForward + Vector3.Up * GunMuzzleUp;
  }

  private Vector3 EnemyMuzzle() => MuzzleFor(this.Enemy, this.EnemyBallisticSlot ?? PartId.ArmR);

  // Beam glow pass: the beam is one soft halo this many
  // times wider than the old core ray (owner, 2026-11-25:
  // named constants for the bare values; core removed
  // 2026-12-10, halo only).
  private const float BeamGlowWidthScale = 5f;
  // Rocket-splash impact light intensity.
  private const float SplashLightIntensity = 3f;

  // Muzzle hardpoint offsets (owner, 2026-11-25: named and
  // rounded like everything else). Elbow guns sit this far
  // ahead of the elbow bone; the chest mount rides above
  // and ahead of the torso bone; the waist gun sits right /
  // forward / up in the torso frame; a pod with no volumes
  // of its own falls back to a shoulder spot beside the
  // torso (a volume-backed pod fires from its real centre,
  // lifted a touch).
  private const float ElbowMuzzleForward = 3f;
  private const float TorsoMuzzleUp = 2f;
  private const float TorsoMuzzleForward = 1.5f;
  private const float GunMuzzleRight = 1.5f;
  private const float GunMuzzleForward = 1.5f;
  private const float GunMuzzleUp = 2.5f;
  private const float PodMuzzleLift = 0.3f;
  private const float PodFallbackSide = 2.5f;
  private const float PodFallbackUp = 3.5f;
  private const float PodFallbackForward = 0.5f;

  // Beam and muzzle-flash recipe. The beam is halo only -
  // one soft glow, no bright core ray (owner, 2026-12-10:
  // lasers are supposed to be blurry, not solid lines).
  // Thinned 2026-12-10 (owner: 'flat tape') - 0.15u read
  // as a wide ribbon, so the halo is a third as wide.
  // Alpha 0.3 -> 0.7, 2026-12-10 (owner: 'more noticeable'):
  // 0.5 showed no change in the long frame, 0.7 reads +12% peak.
  private const float BeamWidth = 0.05f;
  private const float BeamLife = 0.1f;
  private const float BeamGlowAlpha = 0.7f;
  private const float MuzzleFlashSize = 0.3f;
  private const float CannonMuzzleFlashSize = 0.4f;
  private const float MuzzleFlashLife = 0.1f;
  // A laser's hit thickness: the cast inflate and the
  // prop-damage attribution reach are the same number.
  private const float LaserHitThickness = 1f;
  // Volley guns converge: impact FX spawn once per point
  // cluster this wide, damage stays per gun.
  private const float ImpactFxMergeRadius = 1f;
  // Below this aim distance the direction is meaningless;
  // the torso heading takes over.
  private const float MinAimDirLength = 0.5f;

  // Rocket guidance and lock (LaunchRocket): the axis
  // solve engages past this off-axis distance and this
  // much target lead; a locked salvo tracks this fraction
  // up the target's height (his chest, from his own
  // Height). The blend window itself is the Core Guidance
  // model's (step 3, phase 3b).
  private const float GuidanceOffAxisMin = 1.5f;
  private const float GuidanceMinRange = 15f;
  private const float LockTrackHeightFraction = 0.6f;
  private const float LockCastInflate = 2.5f;
  private const float MinAxisLengthSq = 0.5f;
  private const float SalvoStagger = 0.05f;

  // Projectile dressing: ONE visual scale for rockets and
  // tracers alike (owner, 2026-11-25: a 1.5 vs 1.6 split
  // is not a distinction anyone can see - it is just more
  // code), and the speed below which a spawn does not
  // bother orienting to its velocity.
  private const float ProjectileScale = 1.5f;
  private const float MinOrientSpeedSq = 0.01f;
  // Trail puffs: spawn spacing (squared) and life.
  private const float PuffSpacingSq = 0.3f;
  private const float PuffLife = 0.4f;
  // At or above this weapon weight a shell hit reports
  // the heavy "cannon" feedback kind, below it "mg".
  private const float HeavyKindWeight = 10f;

  // Impact FX recipes (the Spawn* argument sets at each
  // hit kind's call site, named per effect).
  // Cannon and laser impacts use the missile explosion
  // (SpawnExplosionFx) at half size: a full 3.4u burst on
  // every laser hit would overwhelm the fight.
  private const float ImpactExplosionScale = 0.5f;
  private const int LaserImpactSparkCount = 16;
  private const float LaserImpactSparkSpeed = 6.0f;
  private const float LaserImpactLightEnergy = 2.5f, LaserImpactLightRange = 10f, LaserImpactLightLife = 0.3f;
  private const int LaserImpactBurstCount = 26;
  private const float LaserImpactBurstLife = 0.6f, LaserImpactBurstVelMin = 6f, LaserImpactBurstVelMax = 11f;
  private const float LaserImpactBurstGravityY = -12f, LaserImpactBurstMeshRadius = 0.1f;
  private const float LaserImpactBurstScaleMin = 0.5f, LaserImpactBurstScaleMax = 1f;
  private const float RocketImpactLightRange = 14f, RocketImpactLightLife = 0.5f;
  private const int RocketImpactBurstCount = 54;
  private const float RocketImpactBurstLife = 1f, RocketImpactBurstVelMin = 5f, RocketImpactBurstVelMax = 10f;
  private const float RocketImpactBurstGravityY = -7f, RocketImpactBurstMeshRadius = 0.15f;
  private const float RocketImpactBurstScaleMin = 0.8f, RocketImpactBurstScaleMax = 1.5f;
  private const int CannonImpactSparkCount = 10;
  private const float CannonImpactSparkSpeed = 5f;
  private const float CannonImpactLightEnergy = 2.5f, CannonImpactLightRange = 11f, CannonImpactLightLife = 0.35f;
  private const int CannonImpactBurstCount = 16;
  private const float CannonImpactBurstLife = 0.7f, CannonImpactBurstVelMin = 4.5f, CannonImpactBurstVelMax = 8.5f;
  private const float CannonImpactBurstGravityY = -9f, CannonImpactBurstMeshRadius = 0.15f;
  private const float CannonImpactBurstScaleMin = 0.6f, CannonImpactBurstScaleMax = 1f;
  private const float BreakFlashSize = 1f, BreakFlashLife = 0.15f;
  private const float BreakHotFlashSize = 0.5f, BreakHotFlashLife = 0.1f;
  // Inaccuracy cone: below this |dir Y| the cone is built
  // around world up, above it around world right.
  private const float SpreadUpDotLimit = 0.9f;
  // Launch/death sound levels (PlaySfx volume offsets).
  private const float RocketLaunchVolumeDb = -1f;
  private const float ExplosionSoundVolumeDb = 3f;

  // Part consequences (owner's rules): one wrecked leg
  // limps with this lean; the head hit flickers the HUD
  // this long; the death explosion sounds from this
  // height at this pitch. The limp/crawl SPEED factors
  // themselves live in Titans.Core (LocomotionMachine) -
  // step 3, phase 2b.
  private const float LimpRollAngle = 0.1f;
  private const float HeadHitFlickerSeconds = 1.2f;
  private const float ExplosionSoundHeight = 4f;
  private const float ExplosionSoundPitch = 0.8f;

  // Weapon FX colours, created once and named for what
  // they paint (owner, 2026-11-25: a named colour reads
  // better than a bare Color at every Spawn call, whether
  // or not it allocates).
  private static readonly Color LaserBeamColor = new(1f, 0.82f, 0.18f);
  private static readonly Color PpcBeamColor = new(1f, 1f, 1f);
  private static readonly Color LaserMuzzleColor = new(1f, 0.8f, 0.25f);
  private static readonly Color LaserSparkColor = new(1f, 0.82f, 0.3f);
  private static readonly Color PpcSparkColor = new(0.65f, 0.95f, 1f);
  private static readonly Color LaserLightColor = new(1f, 0.78f, 0.3f);
  private static readonly Color PpcLightColor = new(0.55f, 0.9f, 1f);
  private static readonly Color CannonMuzzleColor = new(1f, 0.6f, 0.2f);
  private static readonly Color RocketColor = new(1f, 0.55f, 0.2f);
  private static readonly Color CannonSparkColor = new(1f, 0.8f, 0.5f);
  private static readonly Color CannonLightColor = new(1f, 0.75f, 0.4f);
  private static readonly Color BreakFlashColor = new(1f, 0.62f, 0.22f);
  private static readonly Color BreakFlashHotColor = new(1f, 0.88f, 0.55f);

  private const float BeamMinDrawLength = 0.1f; // a shorter beam is not drawn (see SpawnBeam)

  private void ApplyDamage(RiderWalker target, float dmg, HitModel.Result hit, string source, string kind = "",
      WeaponSlotType? wtype = null)
  {
    bool isPlayer = target == this.Player;
    bool isFoe = this.Foe0 != null && target == this.Foe0.Walker;
    var ally = isPlayer || isFoe ? null : this.AllyOf(target);
    bool isAlly = ally != null;
    bool targetDead = this.EnemyDead;
    if (isPlayer) { targetDead = this.PlayerDead; }
    else if (isFoe) { targetDead = this.Foe0.Dead; }
    else if (isAlly) { targetDead = ally.Dead; }
    if (targetDead)
    {
      return;
    }

    var parts = this.PartsEnemy;
    if (isPlayer) { parts = this.PartsPlayer; }
    else if (isFoe) { parts = this.Foe0.Parts; }
    else if (isAlly) { parts = ally.Parts; }
    // Damage routing (owner, 2026-11-03): EVERY hit burns the
    // main pool, whatever part it lands on - arms, legs, head,
    // pods all count. Parts additionally take their own damage
    // toward breaking or wrecking, exactly as before. Counters still record the nominal damage once per
    // hit event. Attribution: a box-ray hit already carries its part
    // (a box surface point is unambiguous, while an interior SDF
    // resolve can name a neighbor whose AABB overlaps the spot);
    // capsule points, splash and crafted hits resolve by nearest
    // part volume at the point.
    PartId partId = hit.Part != PartId.None
        ? hit.Part
        : parts.AttributePoint(hit.Point);
    if (isPlayer) { this.PlayerDmgEvents++; this.PlayerDmgTotal += dmg; }
    else if (!isFoe) { this.EnemyDmgEvents++; this.EnemyDmgTotal += dmg; }
    float poolNow = this.HpEnemy;
    if (isPlayer) { poolNow = this.HpPlayer; }
    else if (isFoe) { poolNow = this.Foe0.Hp; }
    else if (isAlly) { poolNow = ally.Hp; }
    float poolMax = this.EnemySpec.MaxHp;
    if (isPlayer) { poolMax = this.PlayerSpec.MaxHp; }
    else if (isFoe) { poolMax = this.Foe0.Spec.MaxHp; }
    else if (isAlly) { poolMax = ally.Spec.MaxHp; }
    var specNow = this.EnemySpec;
    if (isPlayer) { specNow = this.PlayerSpec; }
    else if (isFoe) { specNow = this.Foe0.Spec; }
    else if (isAlly) { specNow = ally.Spec; }
    // Shield (spec rev. 6, 2026-12-07): the matrix scales the
    // hit, the shield absorbs it, only the through damage
    // reaches the parts and the pool (Titans.Shields.cs).
    float through = this.BurnShield(isPlayer, isFoe, ally, specNow, dmg, wtype, out float shieldLeft);
    // Arm-break gate (owner, 2026-11-12; PartRules):
    // while the pool after this hit is still above the
    // gate, arm damage is capped so the arm keeps 1 HP -
    // shot to pieces but attached. Once the rider is
    // critical the cap lifts and the arm can come off.
    // The pool itself burns exactly as before.
    float partDmg = through;
    if ((partId == PartId.ArmL || partId == PartId.ArmR)
        && poolNow - through > poolMax * PartRules.ArmBreakPoolFraction)
    {
      partDmg = Mathf.Min(through, Mathf.Max(parts.HpOf(partId) - 1f, 0f));
    }

    float poolDmg = through;
    parts.DamagePart(partId, partDmg); // torso is pool-owned: a no-op there
    if (poolDmg > 0f)
    {
      if (isPlayer)
      {
        this.HpPlayer = Mathf.Max(this.HpPlayer - poolDmg, 0f);
      }
      else if (isFoe)
      {
        this.Foe0.Hp = Mathf.Max(this.Foe0.Hp - poolDmg, 0f);
      }
      else if (isAlly)
      {
        ally.Hp = Mathf.Max(ally.Hp - poolDmg, 0f);
      }
      else
      {
        this.HpEnemy = Mathf.Max(this.HpEnemy - poolDmg, 0f);
      }
    }
    float hp = this.HpEnemy;
    if (isPlayer) { hp = this.HpPlayer; }
    else if (isFoe) { hp = this.Foe0.Hp; }
    else if (isAlly) { hp = ally.Hp; }
    var targetRole = Roles.Enemy;
    if (isPlayer) { targetRole = Roles.Player; }
    else if (isFoe) { targetRole = Roles.Foe; }
    else if (isAlly) { targetRole = ally.Role; }
    Dbg.Print($"WPN DMG target={targetRole} dmg={dmg:F1} zone={hit.Zone} part={partId}"
      + $" poolDmg={poolDmg:F1} hp={hp:F1} shield={shieldLeft:F1} src={source}");
    // Detection (owner, 2026-11-25; revised 2026-12-09):
    // a hit by the player's side alerts a defender at any
    // distance - before, only the player's own hits did,
    // so a teammate opening fire left the guard passive.
    bool hitByPlayerSide = source == Roles.Player || (this.AllyByRole(source) is { } srcAlly && srcAlly.Team == 0);
    if (hitByPlayerSide)
    {
      if (isFoe)
      {
        this.Foe0.Alerted = true;
      }
      else if (isAlly && ally.Guard)
      {
        ally.Alerted = true;
      }
      else if (!isPlayer && !isAlly)
      {
        this.Foe0Alerted = true;
      }
    }
    this.OnDamaged(target, hit.Point, source, kind);
    if (hp <= 0f) { this.Die(target); }
    // Knockdown (owner's rule, current): weapon impacts NEVER topple
    // a rider, however heavy. A rider falls only when it loses a leg
    // (see SyncLegConsequences), and then it stays down.
  }

  // A part just broke off (fired from RiderParts.DamagePart): spark burst
  // at the separation point, HUD feed message, then the functional
  // consequences.
  private void OnPartBroken(RiderParts parts, PartId partId, Vector3 center)
  {
    // During a death explosion every part breaks at once: no feed
    // spam, no per-part consequences (leg loss would re-enter Die).
    if (this.Exploding)
    {
      return;
    }

    this.SpawnFlash(center, BreakFlashColor, BreakFlashSize, BreakFlashLife);
    this.SpawnFlash(center, BreakFlashHotColor, BreakHotFlashSize, BreakHotFlashLife);
    this.ApplyPartConsequences(parts, partId);
  }

  // Functional fallout of losing a part. Weapon mounts are gated live at
  // the fire/gunnery checks - every mount answers to its own part
  // (arm_L -> lasers, the waist gun -> its cannons, pods -> salvo
  // size, Hector head -> spread + tracking lag), so
  // the stateful consequences latched here are the legs and the player's
  // head (HUD disturbance timer; the sway itself is applied in the HUD
  // step from part state).
  private void ApplyPartConsequences(RiderParts parts, PartId partId)
  {
    if (partId == PartId.LegL || partId == PartId.LegR)
    {
      this.SyncLegConsequences(this.WalkerOf(parts), parts);
    }
    else if (partId == PartId.Head && parts == this.PartsPlayer)
    {
      this.HudFlickerT = HeadHitFlickerSeconds;
    }

    if (parts == this.PartsPlayer)
    {
      this.AutoSwitchWeapon();
    }
  }


  private bool WeaponAlive(int sel)
  {
    if (sel < 0 || sel >= this.Groups.Count)
    {
      return false;
    }

    foreach (var g in this.Groups[sel].Guns)
    {
      if (this.PartsPlayer.Alive(g.Slot))
      {
        return true;
      }
    }

    return false;
  }

  // Live fire (owner's groups): the selected lab group fires
  // as ONE volley - lasers through the beam path, cannons
  // through the shell path, pod weapons as a salvo. Cooldowns
  // are per weapon (owner): a weapon still cooling sits the
  // volley out; every fired weapon starts its own clock.
  private void SyncLegConsequences(RiderWalker w, RiderParts parts)
  {
    bool lDead = !parts.Alive(PartId.LegL);
    bool rDead = !parts.Alive(PartId.LegR);
    w.SetLegDisabled(true, lDead);
    w.SetLegDisabled(false, rDead);
    // The Core locomotion machine owns the speed factor
    // for a leg condition (step 3, phase 2b); the walker
    // just stores what it is given.
    var legs = LegCondition.BothIntact;
    if (lDead && rDead)
    {
      legs = LegCondition.BothWrecked;
    }
    else if (lDead || rDead)
    {
      legs = LegCondition.OneWrecked;
    }

    w.SpeedFactor = LocomotionMachine.SpeedFactorFor(legs);
    if (legs == LegCondition.BothWrecked)
    {
      w.LimpRoll = 0f;
      Dbg.Print($"BRK {(w == this.Player ? Roles.Player : Roles.Enemy)} both legs wrecked -> CRAWL (speedFactor 0.25)");
    }
    else if (legs == LegCondition.OneWrecked)
    {
      w.LimpRoll = lDead ? LimpRollAngle : -LimpRollAngle;
      Dbg.Print($"BRK {(w == this.Player ? Roles.Player : Roles.Enemy)} leg wrecked -> LIMP (speedFactor 0.55)");
    }
    else
    {
      w.LimpRoll = 0f;
    }
  }

  private void Die(RiderWalker w)
  {
    this.PlaySfx(this.SfxExplosion, w.RootPos + Vector3.Up * ExplosionSoundHeight, ExplosionSoundVolumeDb, ExplosionSoundPitch);
    w.Halted = true;
    w.SetDrive(w.LegsYaw, 0f);
    w.Host?.Machine.Fire(LocomotionTrigger.Die);
    if (w == this.Player) { this.PlayerDead = true; Dbg.Print("WPN DEATH PLAYER"); }
    else if (this.Foe0 != null && w == this.Foe0.Walker) { this.Foe0.Dead = true; Dbg.Print("WPN DEATH FOE"); }
    else if (this.AllyOf(w) is { } da)
    {
      da.Dead = true;
      Dbg.Print($"WPN DEATH {da.Role}");
      // Destroying a house's rider lowers standing with
      // that house (phase 3a/3b) - but only when the
      // contract completes (owner, 2026-12-09): the loss
      // is TALLIED here and settled at completion, never
      // applied mid-mission, so attacking riders of
      // several houses in one mission cannot lock the
      // objective part-way through. Only enemy riders in
      // a mission count - teammates are the player's own
      // side, and duels carry no reputation. The loss is
      // keyed to the guard's CAMP house, not its spec:
      // a rogue camp's guards carry House.None, so
      // destroying one costs no standing with any house.
      if (WorldConfig.IsMission && da.Team == 1)
      {
        Reputation.RecordRiderLoss(da.House, da.Spec.Class);
      }
    }
    else { this.EnemyDead = true; Dbg.Print("WPN DEATH ENEMY"); }
    this.OnDeath(w);
    // The driven rider is down but the team fights on:
    // command passes to a living teammate (owner, teams
    // stage step 4 - the leader is whoever the player
    // drives). Deferred to the next frame: Die runs inside
    // damage resolution, and swapping the driven rider
    // re-enters ApplyLoadout.
    if (w == this.Player && WorldConfig.IsMission && this.Allies.Any(a => !a.Dead && a.Team == 0))
    {
      this.PendingLeaderPass = true;
    }

    this.CheckMissionEnd();
    this.CheckBracketEnd();
  }

  // Story progression (owner, 2026-11-13; teams stage): the
  // mission is complete when every defender is down and at
  // least one team rider still stands; it fails when the
  // whole team is destroyed. A solo team reduces to the
  // pre-teams rule (the player must outlive the defenders).
  private void CheckMissionEnd()
  {
    if (!WorldConfig.IsMission || this.MissionDone)
    {
      return;
    }
    // The Ascent fields its defenders as guard records:
    // only HOSTILE ones count (phase 3b) - a welcoming
    // camp's guards patrol and never block completion.
    // (On other contracts there are none, and this reduces
    // to the two seats.)
    bool defendersDead = this.EnemyDead && (this.Foe0 == null || this.Foe0.Dead)
            && !this.Allies.Any(a => a.Team == 1 && !a.Dead && Titans.IsGuardHostile(a));
    if (defendersDead && this.TeamAlive)
    {
      this.MissionDone = true;
      this.MissionWon = true;
      StoryProgress.Complete(FlowMain.PlanetIndex, FlowMain.MissionIndex);
    }
    else if (!this.TeamAlive)
    {
      this.MissionDone = true;
    }
  }

}
