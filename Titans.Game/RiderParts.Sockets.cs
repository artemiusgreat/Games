using Godot;
using System;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// RiderParts: per-rider breakable-part registry for the duel. Owns the part
// model (which meshes belong to which part, per-part HP), per-mesh hit
// volumes anchored to skeleton bones, and hit attribution.
//
// The per-rider part mapping itself (which meshes form which
// part, the torso carve regions, per-part HP) lives one file
// per rider under source/riders/, reached through the
// RiderLayouts factory - this class is the shared machinery
// the layouts drive.
//
// Volumes: each mesh contributes one box in its bone's frame, derived from
// the mesh AABB at bind pose. A world point is transformed into each
// bone's frame and the box signed-distance decides attribution, so the
// volumes follow articulation (leg bends, torso twist) exactly. Attribution
// always returns the nearest part (torso included), destroyed parts are
// skipped once they break off.
public sealed partial class RiderParts
{

  private const float MinBindWeight = 0.01f;       // skin weights below this don't count toward a mesh's dominant bone
                                                   // Ray-vs-mesh guards.
  private const float RayMinT = 0.001f;            // hits at or below this distance are the ray's own origin
  private const float RayParallelEpsilon = 1e-8f;  // ray/plane parallelism guard
                                                   // The wreck deformation recipe (crush + tilt, applied
                                                   // in each mesh's own space) and its audit bound.
  private const float WreckTiltRad = 0.085f, WreckPitchRad = 0.045f;
  private const float WreckScaleXZ = 1.07f, WreckScaleY = 0.92f;
  private const float WreckAuditMaxDisp = 0.3f;    // a wreck may move a mesh's centre at most this far
                                                   // Debris launch and physics.
  private const float DebrisMinAwaySq = 0.25f;     // squared distance below which the break direction falls back to facing
  private const float DebrisLaunchAway = 2.0f, DebrisLaunchUp = 2.8f;
  private const float DebrisLaunchAngSpeed = 1.6f;
  private const float DebrisGravity = 20f;
  private const float DebrisSubstepSeconds = 1f / 120f; // debris integrates at the gait's rate
  private const float DebrisMinAngSpeed = 0.02f;   // tumble below this is not integrated
  private const float DebrisContactSkin = 0.002f;  // lowest-corner contact tolerance
  private const float DebrisBounceMinSpeed = 1.6f; // impacts slower than this settle instead of bouncing
  private const float DebrisRestitution = 0.22f;
  private const float DebrisBounceFriction = 0.55f; // horizontal velocity kept through a bounce
  private const float DebrisBounceAngDamp = 0.45f;  // tumble kept through a bounce
  // Leg death topple (owner, 2026-12-29): a destroyed rider's
  // legs stood upright because their feet start on the ground
  // and the contact test settled them before any tumble. Legs
  // now fall outward about the foot contact until lying.
  private const float LegToppleAngSpeed = 1.6f;     // rad/s about the foot
  private const float LegToppleAngleRad = 1.35f;    // ~77 degrees: lying, then normal seat
  private const float LegToppleLaunchAway = 0.5f;   // outward drift kept after the fall
  private const float FootPitchBand = 0.5f;        // foot verts within this of the ankle plane are neither toe nor heel
  private const float SlopeSampleStep = 2.0f;      // terrain-normal sampling distance for the slope conform
  private const float SlopeConformMinNormalY = 0.94f; // normals above this (~20 deg or gentler) keep the corner rest
  private const float ConformAxisEpsilon = 1e-8f;  // conform rotation-axis degeneracy guard
  private const float SeatRayRise = 50f;           // debris seat: ground ray starts this far above each sampled vertex
  private const float SeatRayLength = 200f;        // debris seat: ground ray reach below its start
  private const int SeatVertexBudget = 2048;       // debris seat: sampled vertices per mesh surface
  private const float SeatTerrainTolerance = 2f;   // debris seat: BVH ground accepted only this close to terrain height (roofs rejected)
  // ---------- queries ----------


}
