using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: terrain, props, destructibles, debris chunks, collisions.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void CollectFieldRiders()
  {
    this.FieldRiders.Clear();
    this.FieldRiders.Add(this.Player);
    this.FieldRiders.Add(this.Enemy);
    if (this.Foe0 != null)
    {
      this.FieldRiders.Add(this.Foe0.Walker);
    }

    foreach (var a in this.Allies)
    {
      if (a.Walker != null)
      {
        this.FieldRiders.Add(a.Walker);
      }
    }
  }

  private void ResolveCollisions()
  {
    this.CollectFieldRiders();
    // Teammates are bodies too (owner, 2026-11-15: the
    // allies were never resolved at all, so a follower
    // walked straight through the leader): every rider
    // resolves against the world, then every pair against
    // each other, under the same universal separation.
    foreach (var w in this.FieldRiders)
    {
      ResolveOne(w);
    }

    for (int i = 0; i < this.FieldRiders.Count; i++)
    {
      for (int j = i + 1; j < this.FieldRiders.Count; j++)
      {
        this.ResolvePair(this.FieldRiders[i], this.FieldRiders[j]);
      }
    }
  }

  // rider vs rider: hold the universal separation (the
  // two body radii + RiderBody.Gap) in every pairing and
  // every mode (owner, 2026-11-15). The push lands on the
  // NPC - the player is NEVER displaced by another rider,
  // which is what let a follower shove him across the
  // field in Follow mode; two NPCs split the push as
  // before.
  private void ResolvePair(RiderWalker wa, RiderWalker wb)
  {
    var a = new Vector2(wa.RootPos.X, wa.RootPos.Z);
    var b = new Vector2(wb.RootPos.X, wb.RootPos.Z);
    var d = b - a;
    float dist = d.Length();
    float min = wa.CollisionRadius + wb.CollisionRadius + RiderBody.Gap;
    // Flyover (owner): a jumping rider passes OVER the other -
    // no separation push while either is high above the ground.
    if (dist >= min || wa.JumpHeight >= FlyoverHeight || wb.JumpHeight >= FlyoverHeight)
    {
      return;
    }

    if (dist < CoincidentDist)
    {
      d = new Vector2(0f, 1f);
    }
    else
    {
      d /= dist;
    }

    float push = min - dist;
    if (wa == this.Player) { b += d * push; wb.ApplyRootXZ(b); }
    else if (wb == this.Player) { a -= d * push; wa.ApplyRootXZ(a); }
    else
    {
      a -= d * push / 2f;
      b += d * push / 2f;
      wa.ApplyRootXZ(a);
      wb.ApplyRootXZ(b);
    }
  }

  // Steering brake (owner, 2026-11-15): true when rider w,
  // steering along yaw, would close inside the universal
  // separation of another living rider. NPC point-steering
  // (formation following, base patrols) checks it before
  // driving, so riders hold their distance by steering
  // instead of leaning on the collision pass. Moving AWAY
  // from a rider never brakes.
  private bool RiderAhead(RiderWalker w, float yaw)
  {
    var step = new Vector2(-Mathf.Sin(yaw), -Mathf.Cos(yaw));
    var p = new Vector2(w.RootPos.X, w.RootPos.Z);
    this.CollectFieldRiders();
    foreach (var o in this.FieldRiders)
    {
      if (this.RiderBlocks(w, o, p, step))
      {
        return true;
      }
    }

    return false;
  }

  private bool RiderBlocks(RiderWalker w, RiderWalker o, Vector2 p, Vector2 step)
  {
    if (o == null || o == w || this.IsDead(o))
    {
      return false;
    }

    var to = new Vector2(o.RootPos.X, o.RootPos.Z) - p;
    float len = to.Length();
    float min = w.CollisionRadius + o.CollisionRadius + RiderBody.Gap + SteeringBrakeMargin;
    if (len >= min)
    {
      return false;
    }

    if (len < CoincidentDist)
    {
      return true;
    }

    return to.Normalized().Dot(step) > SteeringBrakeDot;
  }

  // Any rider whose body is about to reach a standing tree crushes
  // it first (owner, round 29: the tree must explode BEFORE the
  // collision is noticeable - the old trigger fired only once the
  // rider's center was within CollisionRadius + 0.35 of the trunk,
  // i.e. after the body was already inside the trunk disc). The
  // trigger is the body's reach (collision radius + trunk radius)
  // plus a margin, so the tree drops into the fast evaporation
  // path (0.8s shrink with dust), its shot-blocking cylinder is
  // removed at once, and the rider walks on unimpeded.
  private void StompCheck()
  {
    // Team riders stomp too (owner's report, 2026-11-14:
    // trees survived being walked on - the NPC walkers of
    // story and bracket fights were never in this list).
    this.CollectFieldRiders();
    foreach (var w in this.FieldRiders)
    {
      if (this.IsDead(w))
      {
        continue;
      }

      if (w.JumpHeight > StompMaxJumpHeight)
      {
        continue; // flying over the canopy is not a stomp
      }

      var wp = new Vector2(w.RootPos.X, w.RootPos.Z);
      foreach (var d in this.Destructibles)
      {
        if (d.Kind != DestrKind.Tree || d.State != DestrState.Intact)
        {
          continue;
        }

        var tp = new Vector2(d.Center.X, d.Center.Z);
        // Reach is the CROWN's width, not the trunk's
        // (owner, 2026-11-14): the visible canopy spans
        // +-2u, so a rider whose body reaches the crown
        // has reached the tree - measuring from the
        // 0.7u trunk let riders brush the leaves and
        // leave the tree standing.
        float reach = d.Radius;
        foreach (var cyl in d.Cyls)
        {
          reach = Mathf.Max(reach, cyl.R);
        }

        if (wp.DistanceTo(tp) > w.CollisionRadius + reach + StompReachMargin)
        {
          continue;
        }

        this.DestroyTree(d, GameTheme.World.StompSmokeSeconds);
        if (w == this.Player)
        {
          this.Shake = Mathf.Max(this.Shake, GameTheme.World.StompShake);
        }

        Dbg.Print($"DUEL STOMP {this.TagOf(w)} crushed the tree at ({d.Center.X:F0},{d.Center.Z:F0})");
      }
    }
  }

  // Foot-target clamp (owner, 2026-12-11: a leg stepping
  // into a building's space). The walker's BeginStep has
  // always offered this seam; nothing ever assigned it,
  // so feet planted inside building boxes and past the
  // map bound freely while the root stopped at the wall.
  // A foot's landing point now resolves against the same
  // solids as the root - the map's building push-out and
  // the world bound - with the foot's own small pad
  // instead of the body's radius, so the foot plants
  // right at the wall base. Judged at the foot target's
  // own height: a target above a roof (stepping onto a
  // building in flight) is not pushed out.
  private const float FootPadRadius = 0.5f;

  private static Vector3 ClampFootTarget(Vector3 target)
  {
    var p = Maps.Active.PushOut(target, FootPadRadius);
    float lim = WorldBound - FootPadRadius;
    p.X = Mathf.Clamp(p.X, -lim, lim);
    p.Z = Mathf.Clamp(p.Z, -lim, lim);
    return p;
  }

  private static void ResolveOne(RiderWalker w)
  {
    // Movement collision is the world bound alone (owner,
    // 2026-11-27: trees are stomped, never walls, and the
    // building circles are gone with the buildings).
    var p = new Vector2(w.RootPos.X, w.RootPos.Z);
    float lim = WorldBound - w.CollisionRadius;
    p.X = Mathf.Clamp(p.X, -lim, lim);
    p.Y = Mathf.Clamp(p.Y, -lim, lim);
    w.ApplyRootXZ(p);
  }


}
