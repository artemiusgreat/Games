using Godot;
using System.Collections.Generic;

namespace Titans;

// Dynamic loading for the Ascent campaign map (owner,
// 2026-11-20): the map is far too big to simulate and draw
// whole. Two mechanisms, both scoped to the ascent world
// (every other mode behaves exactly as before):
//
//  - Sector streaming: the terrain is built in 4x4 chunks
//    and every static world node (buildings, bridges,
//    decks, trees, rocks) is registered with its centre;
//    a node renders only while the player is within its
//    range. State is never touched - collision circles,
//    destructible hit points and damage all live outside
//    visibility, so a hidden building still blocks shots
//    and still burns.
//
//  - Rider dormancy, keyed to weapon reach as the owner
//    specified: a rider inside 500u simulates every frame;
//    between 500u and 1500u (the longest weapon range) it
//    ticks at 5 Hz with the accumulated time step, so it
//    still patrols and can still be fought at range;
//    beyond 1500u nothing can reach it, so it freezes and
//    hides until the player closes in.
public partial class Titans
{
  private readonly List<MeshInstance3D> TerrainChunks = new();
  private readonly Dictionary<RiderWalker, float> TickAcc = new();
  private readonly Dictionary<RiderWalker, float> TickNow = new();
  private bool StreamingLive;
  private float StreamAcc;

  private const float DormantRange = 500f;   // full rate inside this
  private const float FreezeRange = 1500f;   // = the longest weapon range (LRM)
  private const float DormantTick = 0.2f;    // 5 Hz between the two
  private const float StreamPassInterval = 0.25f;    // visibility pass cadence

  // Called once at the end of the ascent build: register
  // every static world node for sector streaming. The
  // registry lives on the MapNode (step 3, phase 5): it
  // enumerates the map's own children, and riders are
  // never under the map - so the exclusion the old root
  // enumeration needed (phase 2a put the riders under
  // RiderNode shells among the root's children, and
  // naming the walkers instead of the shells registered
  // every rider as a streamed static, hiding the whole
  // team on the Babylon hill) cannot recur here by
  // construction.
  private void RegisterStreaming()
  {
    int statics = this.Map.RegisterStatics(this.TerrainChunks);
    Dbg.Print($"STREAMING ascent: {this.Map.StreamedCount} streamed nodes " +
             $"({this.TerrainChunks.Count} terrain chunks, {statics} statics), " +
             $"dormancy {DormantRange}u full / {FreezeRange}u freeze");
  }

  // The per-frame streaming pass (live play only; harness
  // branches never call it, so their worlds stay whole).
  private void UpdateStreaming(float dt)
  {
    this.StreamingLive = true;
    this.TickNow.Clear();
    var pp = new Vector2(this.Player.RootPos.X, this.Player.RootPos.Z);
    this.DormCheck(this.Enemy, pp, dt);
    if (this.Foe0 != null)
    {
      this.DormCheck(this.Foe0.Walker, pp, dt);
    }

    foreach (var a in this.Allies)
    {
      this.DormCheck(a.Walker, pp, dt);
    }

    this.StreamAcc += dt;
    if (this.StreamAcc < StreamPassInterval)
    {
      return;
    }

    this.StreamAcc = 0f;
    // Destroyed props stay gone (owner, 2026-11-22): this pass
    // used to re-show a collapsed building within a quarter
    // second - StartCollapse hides the node and removes its
    // colliders for good, but the distance rule blindly turned
    // the mesh back on, leaving a standing ghost that riders
    // and shots passed through. A smoking-out tree (State 3)
    // is NOT in this set: its node must stay visible while it
    // shrinks, so only the finished states are pinned hidden.
    HashSet<Node3D> gone = null;
    foreach (var d in this.Destructibles)
    {
      if (d.State == DestrState.Gone)
      {
        (gone ??= new HashSet<Node3D>()).Add(d.Node);
      }
    }

    this.Map.StepVisibility(pp, gone);
  }

  private void DormCheck(RiderWalker w, Vector2 pp, float dt)
  {
    if (w == null)
    {
      return;
    }

    float d = pp.DistanceTo(new Vector2(w.RootPos.X, w.RootPos.Z));
    if (d > FreezeRange)
    {
      this.TickAcc.Remove(w);
      w.Visible = false;
      return;
    }
    w.Visible = true;
    if (d < DormantRange || this.Sniper)
    {
      // Sniper view (owner, 2026-11-25): in the 5 Hz
      // band a far rider's walk reads as jitter under
      // the scope's magnification, so while the scope
      // is up every visible rider ticks at full frame
      // rate - the view is temporary and the rider
      // count is small.
      this.TickNow[w] = dt;
      this.TickAcc.Remove(w);
      return;
    }
    float acc = (this.TickAcc.TryGetValue(w, out var v) ? v : 0f) + dt;
    if (acc >= DormantTick)
    {
      this.TickNow[w] = acc;
      this.TickAcc.Remove(w);
    }
    else
    {
      this.TickAcc[w] = acc;
    }
  }

  // Whether this walker simulates on the current frame,
  // and the time step it should use when it does. Outside
  // the live ascent pass both are the plain frame values.
  private bool TickReady(RiderWalker w)
      => !this.StreamingLive || this.TickNow.ContainsKey(w);

  private float TickDt(RiderWalker w, float frameDt)
      => this.StreamingLive && this.TickNow.TryGetValue(w, out var v) ? v : frameDt;
}
