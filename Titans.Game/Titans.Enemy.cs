using Godot;
using Titans.Core;
using Titans.Definitions;

namespace Titans;

// Titans module: the opponent brains: movement AI, torso tracking,
// gunnery. Split from the single-file build (round 22 cleanup); the
// class stays one partial class - see Titans.cs for the field
// block.
//
// Free-for-all (owner, 2026-10-31): two AI opponents share this
// brain. Each picks the nearest living opponent - the player or
// the other AI - and plays the same range game against it. No
// teams, no collaboration: a foe will happily finish off the
// other foe while the player watches.
public partial class Titans
{
  // Mission guard duty (owner, 2026-11-06; detection rule
  // reworked 2026-11-25): on the big map the defenders
  // PATROL their own base and engage only on literal sight -
  // the nearest team rider within DetectRange with an
  // unobstructed chest-to-chest line - or when the player
  // has HIT them, which alerts at any distance and never
  // lapses. Past LeashRange an unalerted defender breaks
  // off and goes back to patrolling. No new AI framework -
  // a two-state latch (patrol/engaged) around the existing
  // range game, which still runs the fight once engaged.
  // Gunnery was already ray-gated, so an engaged defender
  // still cannot shoot through a hill; it has to crest it.
  private const float DetectRange = 500f;
  private const float LeashRange = 560f;
  private const float PatrolRadius = 55f; // the base plateau's flat disc is 60
                                          // Shared NPC tuning (the foe seats, the guards and the
                                          // teammates all steer and shoot by these - one value, one
                                          // meaning, named once for the whole partial class).
  private const float NpcTurnRate = 0.7f; // rad/s, every NPC steering clamp
  private const float SidestepAngle = 1.35f; // yaw offset tried on each side when the way ahead is blocked (MoveToward, the range game)
  private const float NpcFallbackCooldown = 2.4f; // cannon cooldown when a record has no def (defensive default)
  private const float NpcGunneryFallbackRange = 75f; // gunnery reach when the shooter has no weapon def (defensive default)
  private const float AdvanceRange = 38f; // the range game: advance beyond this
  private const float RetreatRange = 26f; // walk out inside this; orbit in the band between
  private const float HeadlessTorsoRate = 0.6f; // rad/s torso lag once the head (sensors) is gone
  private const float InaccuracySensedDeg = 1.2f; // gunnery cone with sensors alive
  private const float InaccuracyHeadlessDeg = 3.6f; // gunnery cone once the head is gone
  private const float PatrolArriveDist = 8f; // a patrol point counts as reached inside this
  private const float LosChestHeight = 8f; // chest height for the sight line's endpoints
  private const float ThinkSeconds = 0.75f; // target re-pick cadence
  private const float LosSampleStep = 6f; // terrain sampling step along the sight line
  private const float LosTerrainClearance = 0.75f; // terrain this close under the sight line blocks it
  private const float LosGroundTolerance = 4f; // a root further under the ground line than this is not standing on the world yet (build/settle window)
  private const float PatrolPointSeconds = 16f; // a patrol point expires after this; a fresh one is picked
  private const int PatrolPointTries = 8; // rejection samples for a patrol point outside the solids
  private const float PatrolPinnedRepickSeconds = 2f; // pinned: repick the patrol point within this
  private const float PatrolStopDist = 0.6f; // patrol halts this close to its point
  private const float RetreatSpeedFactor = 0.5f; // the range game: walk-out pace vs full pace
  private const float OrbitSpeedFactor = 0.7f; // the range game: in-band orbit pace vs full pace
  private const float OrbitFlipSeconds = 6f; // the orbit reverses direction this often
  private const float GunneryAimHeight = 7.6f; // gunnery aims this far above the target's root (chest)
  private const float FallbackMuzzleSpeed = 420f; // shell speed when the shooter has no weapon def
  private const float FallbackShellDamage = 18f, FallbackShellWeight = 16f; // shell payload when there is no def
  private const float NpcCannonSfxRate = 0.78f; // NPC cannon report playback rate
  private const float NpcCannonFlashSize = 0.5f, NpcCannonFlashLife = 0.08f; // NPC muzzle flash
  private bool Foe0Engaged;
  private bool Foe0Alerted;
  private Vector3 Foe0Patrol;
  private float Foe0PatrolT;

  private static Vector3 PadWorld(int i)
  {
    var p = Main.SpawnPads[i];
    return new Vector3(p.X, Main.HeightAt(p.X, p.Y), p.Y);
  }

  // The engagement latch, with hysteresis: trips in on
  // sight inside DetectRange, out at LeashRange, so a
  // defender on the boundary does not flicker between
  // states. The reference is the nearest living rider of
  // the player's TEAM (teams stage) - with a solo team
  // that is the player, the original rule.
  private bool GuardGate(RiderWalker self, ref bool engaged, bool alerted)
  {
    var near = this.NearestTeamWalker(self.RootPos);
    if (near == null) { engaged = false; return false; }
    if (alerted) { engaged = true; return true; }
    float dp = self.RootPos.DistanceTo(near.RootPos);
    if (!engaged && dp < DetectRange && HasLineOfSight(self, near))
    {
      engaged = true;
    }
    else if (engaged && dp > LeashRange)
    {
      engaged = false;
    }

    return engaged;
  }

  // Literal sight between two riders: the straight line
  // from chest to chest, sampled against the terrain
  // every few units - a crest between them blocks the
  // view even at close range (owner's screenshot, 2026-
  // 11-25: hidden behind the hilltop, already hunted).
  // On a world-mesh map (Babylon) the line tests against
  // the actual geometry instead: the heightfield samples
  // stepped OVER thin crests and straight through
  // buildings, and the guards saw through both (owner,
  // 2026-12-05).
  private bool HasLineOfSight(RiderWalker a, RiderWalker b)
  {
    // A rider whose root sits well under the ground line has
    // no sight and cannot be seen: during the staged world
    // build (and any respawn settle) a walker can briefly
    // stand at a stale height, tens of units under the real
    // terrain, and the chest-to-chest line then runs UNDER
    // the hills and reports clear - Babylon's OutpostC guards
    // latched onto the player through the ridge in the first
    // frames and never let go (owner, 2026-12-05). A settled
    // rider reads at most a few units under the centre sample
    // on steep ground (the average-of-feet root), so the
    // tolerance sits above that and far below the build
    // window's deficits.
    if (a.RootPos.Y < Main.HeightAt(a.RootPos.X, a.RootPos.Z) - LosGroundTolerance
        || b.RootPos.Y < Main.HeightAt(b.RootPos.X, b.RootPos.Z) - LosGroundTolerance)
    {
      return false;
    }

    var pa = a.RootPos + Vector3.Up * LosChestHeight;
    var pb = b.RootPos + Vector3.Up * LosChestHeight;
    float dist = pa.DistanceTo(pb);
    if (this.Hit.WorldRay != null)
    {
      return dist <= 0f || this.Hit.WorldRay(pa, (pb - pa) / dist, dist) < 0f;
    }

    int steps = Mathf.Max(2, (int)(dist / LosSampleStep));
    for (int i = 1; i < steps; i++)
    {
      var p = pa.Lerp(pb, (float)i / steps);
      if (Main.HeightAt(p.X, p.Z) > p.Y - LosTerrainClearance)
      {
        return false;
      }
    }
    return true;
  }

  // An NPC fires exactly ONE ballistic weapon - the one picked
  // at spawn. When that weapon's mount is shot away (or the
  // slot never had a weapon), the record used to go silent
  // forever: the shared gunnery returns on the dead mount and
  // nothing ever re-picked, so a disarmed Demeter stood inert
  // at point blank (owner, 2026-11-22). Re-pick any other
  // fitted cannon on a living part; only a rider with no live
  // cannon mount at all is truly disarmed.
  private static bool PickBallistic(RiderSpec spec, LoadoutState load, RiderParts parts, out PartId? slot, out WeaponDef def)
  {
    slot = null; def = null;
    int n = 0;
    while (SlotOf(spec, WeaponSlotType.Ballistic, n) is { } s)
    {
      var id = load.WeaponIn(s);
      var w = id == null ? null : WeaponCatalog.ById(id.Value);
      if (w != null && parts.Alive(s)) { slot = s; def = w; return true; }
      n++;
    }
    return false;
  }

  private static bool EnsureBallistic(Ally a)
  {
    if (PickBallistic(a.Spec, a.Loadout, a.Parts, out var s, out var w))
    {
      a.BallisticSlot = s; a.DefBallistic = w;
      a.Weapon = Titans.SyncWeapon(a.Weapon, w, Titans.FittedClassOf(a.Loadout, s, w, a.Spec));
      return true;
    }

    a.DefBallistic = null;
    return false;
  }

  private static bool EnsureBallistic(Foe f)
  {
    if (PickBallistic(f.Spec, f.Loadout, f.Parts, out var s, out var w))
    {
      f.BallisticSlot = s; f.DefBallistic = w;
      f.Weapon = Titans.SyncWeapon(f.Weapon, w, Titans.FittedClassOf(f.Loadout, s, w, f.Spec));
      return true;
    }

    f.DefBallistic = null;
    return false;
  }

  // The record's cooldown clock as a Core WeaponComponent
  // (step 3, phase 4e): created on the first pick, kept
  // while the pick stands, and replaced - with its
  // remaining time inherited - when a broken mount forces
  // a re-pick to a different weapon.
  // The fitted class of a def inside a loadout slot (the
  // first fitted match), defaulting to the rider's class.
  private static int FittedClassOf(LoadoutState loadout, PartId? slot, WeaponDef def, RiderSpec spec)
  {
    if (slot == null)
    {
      return spec.Class;
    }

    var fitted = loadout.WeaponsIn(slot.Value);
    for (int i = 0; i < fitted.Count; i++)
    {
      if (WeaponCatalog.ById(fitted[i]) == def)
      {
        return loadout.ClassAt(slot.Value, i, spec);
      }
    }

    return spec.Class;
  }

  private static WeaponComponent SyncWeapon(WeaponComponent current, WeaponDef def, int fittedClass)
  {
    if (current != null && current.Def == def)
    {
      return current;
    }

    var next = new WeaponComponent(def, fittedClass);
    if (current != null)
    {
      next.RestoreCooldown(current.CooldownRemaining);
    }

    return next;
  }

  // Walk a slow circuit of the home base: pick a point on the
  // plateau disc, stroll to it, pick another. The torso faces
  // the walk direction; weapons stay silent (gunnery is gated
  // on the same latch).
  private void PatrolMove(RiderWalker w, RiderParts parts, RiderSpec spec, Vector3 home,
      ref float yaw, ref Vector3 point, ref float timer, ref DetourState detour, float pace, float delta)
  {
    timer -= delta;
    // Pinned against a building: repick soon instead of
    // grinding out the whole point timer (owner bug,
    // 2026-12-14 - Outpost C's courtyard sealed its
    // patrol disc).
    if (w.Pinned)
    {
      timer = Mathf.Min(timer, PatrolPinnedRepickSeconds);
    }

    var flat = new Vector2(w.RootPos.X, w.RootPos.Z);
    var tgt = new Vector2(point.X, point.Z);
    if (timer <= 0f || flat.DistanceTo(tgt) < PatrolArriveDist)
    {
      // Rejection-sample outside the solids: a patrol
      // point inside a building (or its sealed courtyard
      // reach) is a point the rider can never stand on.
      for (int tries = 0; tries < PatrolPointTries; tries++)
      {
        float a = (float)this.Rng.NextDouble() * Mathf.Tau;
        float r = PatrolRadius * Mathf.Sqrt((float)this.Rng.NextDouble());
        point = home + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        var pointFlat = new Vector2(point.X, point.Z);
        // Also reject a point the home segment cannot
        // reach in a straight line - a sealed courtyard
        // centre is outside every solid yet unreachable.
        if (!Maps.Active.PointInSolid(pointFlat, spec.Radius) &&
            !Maps.Active.SegmentBlocked(new Vector2(home.X, home.Z), pointFlat,
              spec.Radius, pointFlat, out _))
        {
          break;
        }
      }

      point.Y = Main.HeightAt(point.X, point.Z);
      timer = PatrolPointSeconds;
      tgt = new Vector2(point.X, point.Z);
    }
    var to = new Vector3(tgt.X - flat.X, 0f, tgt.Y - flat.Y);
    float dist = to.Length();
    if (dist < PatrolStopDist)
    {
      // Stopped at the point: no drive, and the torso is
      // not re-tracked (the standing behaviour).
      Titans.ApplyDriveCommand(w, parts, spec, RiderCommand.Neutral, delta,
          NpcTurnRate, legScaledTurn: false, torsoHeadLag: true, applyTorso: false);
      return;
    }
    float yawTo = RiderWalker.YawOf(to.Normalized());
    float spd = dist > PatrolArriveDist ? pace : 0f;
    // Route around buildings on the way to the point
    // (the torso still faces the point itself).
    float desiredYaw = yawTo;
    if (spd > 0f && Titans.TryDetourYaw(w, spec, point, ref detour, delta, out float detourYaw))
    {
      desiredYaw = detourYaw;
    }

    var cmd = Titans.AiDriveCommand(desiredYaw, yaw, spd, spec.MaxSpeed, yawTo, delta);
    // Hold the universal separation (owner, 2026-11-15):
    // the check reads the yaw this command turns to, as
    // the hand-rolled steering did.
    float turnedYaw = yaw + DriveMath.TurnStep(cmd.Turn, NpcTurnRate, 1f, delta);
    if (spd > 0f && this.RiderAhead(w, turnedYaw))
    {
      cmd = Titans.AiDriveCommand(yawTo, yaw, 0f, spec.MaxSpeed, yawTo, delta);
    }

    yaw = Titans.ApplyDriveCommand(w, parts, spec, cmd, delta,
        NpcTurnRate, legScaledTurn: false, torsoHeadLag: true, applyTorso: true);
  }

  // The foe's current victim: nearest living opponent, re-picked
  // on a think timer so equidistant riders don't flip-flop.
  private (RiderWalker W, Vector3 Vel, string Tag) PickTarget(
      RiderWalker self, RiderWalker cur, ref float thinkT, float dt)
  {
    thinkT -= dt;
    if (cur != null && thinkT > 0f && !this.IsDead(cur))
    {
      return (cur, this.VelOf(cur), this.TagOf(cur));
    }

    thinkT = ThinkSeconds;
    // Nearest living rider of ANOTHER team (Stage D3):
    // the candidate pool is every rider on the field -
    // in the classic three-seat arena all teams differ,
    // so this reduces to the old free-for-all exactly.
    int myTeam = this.TeamOf(self);
    RiderWalker best = null;
    float bd = float.MaxValue;
    void Scan(RiderWalker cand)
    {
      if (cand == null || cand == self || this.IsDead(cand))
      {
        return;
      }

      if (this.TeamOf(cand) == myTeam)
      {
        return;
      }

      float d = self.RootPos.DistanceSquaredTo(cand.RootPos);
      if (d < bd) { bd = d; best = cand; }
    }
    Scan(this.Player);
    Scan(this.Enemy);
    if (this.Foe0 != null)
    {
      Scan(this.Foe0.Walker);
    }

    foreach (var a in this.Allies)
    {
      Scan(a.Walker);
    }

    return best == null ? (null, Vector3.Zero, "") : (best, this.VelOf(best), this.TagOf(best));
  }

  private bool IsDead(RiderWalker w)
  {
    if (w == this.Player) { return this.PlayerDead; }
    if (this.Foe0 != null && w == this.Foe0.Walker) { return this.Foe0.Dead; }
    if (this.AllyOf(w) is { } da) { return da.Dead; }
    return this.EnemyDead;
  }

  private Vector3 VelOf(RiderWalker w)
  {
    if (w == this.Player) { return this.PlayerVel; }
    if (this.Foe0 != null && w == this.Foe0.Walker) { return this.Foe0.Vel; }
    if (this.AllyOf(w) is { } va) { return va.Vel; }
    return this.EnemyVel;
  }

  private string TagOf(RiderWalker w)
  {
    if (w == this.Player) { return Roles.Player; }
    if (this.Foe0 != null && w == this.Foe0.Walker) { return Roles.Foe; }
    if (this.AllyOf(w) is { } ta) { return ta.Role; }
    return Roles.Enemy;
  }

  private RiderWalker WalkerOf(RiderParts parts)
  {
    if (parts == this.PartsPlayer) { return this.Player; }
    if (this.Foe0 != null && parts == this.Foe0.Parts) { return this.Foe0.Walker; }
    if (this.AllyOfParts(parts) is { } wa) { return wa.Walker; }
    return this.Enemy;
  }

  private RiderParts PartsOf(RiderWalker w)
  {
    if (w == this.Player) { return this.PartsPlayer; }
    if (this.Foe0 != null && w == this.Foe0.Walker) { return this.Foe0.Parts; }
    if (this.AllyOf(w) is { } pa) { return pa.Parts; }
    return this.PartsEnemy;
  }

  private void UpdateEnemyAI(float delta)
  {
    if (WorldConfig.IsMission)
    {
      if (!this.GuardGate(this.Enemy, ref this.Foe0Engaged, this.Foe0Alerted))
      {
        this.Foe0TargetW = null;
        this.PatrolMove(this.Enemy, this.PartsEnemy, this.EnemySpec, PadWorld(1), ref this.EnemyYaw,
                    ref this.Foe0Patrol, ref this.Foe0PatrolT, ref this.EnemyDetour, Mathf.Min(this.EnemySpec.MaxSpeed, EnemyMaxSpeed), delta);
        return;
      }
      this.Foe0TargetW = this.NearestTeamWalker(this.Enemy.RootPos) ?? this.Player;
      UpdateFoeMovement(this.Enemy, this.PartsEnemy, this.EnemySpec,
          PaceFor(this.EnemySpec, this.Enemy.RootPos.DistanceTo(this.Foe0TargetW.RootPos)),
                ref this.EnemyYaw, ref this.OrbitDir, ref this.OrbitTimer, ref this.EnemyDetour, this.Foe0TargetW, delta);
      return;
    }
    var (target, _, _) = this.PickTarget(this.Enemy, this.Foe0TargetW, ref this.Foe0ThinkT, delta);
    this.Foe0TargetW = target;
    float pace0 = target != null ? PaceFor(this.EnemySpec, this.Enemy.RootPos.DistanceTo(target.RootPos)) : this.EnemyPace;
    UpdateFoeMovement(this.Enemy, this.PartsEnemy, this.EnemySpec, pace0,
            ref this.EnemyYaw, ref this.OrbitDir, ref this.OrbitTimer, ref this.EnemyDetour, target, delta);
  }
}
