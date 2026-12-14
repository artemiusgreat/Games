using Godot;
using Titans.Definitions;

namespace Titans;

// Babylon detour steering over the camp solids (split out
// of maps/Babylon.cs for the file-size cap): the segment
// query the NPC brains route around buildings with.
public static partial class Babylon
{
  // Detour steering over the same solids PushOut uses
  // (owner bug, 2026-12-14: a guard east of Outpost C
  // could not walk around its U - steering was straight
  // at the target and push-out only slides along walls).
  // The segment is tested against each building box (and
  // the Citadel disc) grown by the rider radius; the
  // waypoint is the best solid corner (ring point for
  // the disc), grown by radius + clearance, minimizing
  // the origin -> waypoint -> destination path. Zero
  // allocation: plain loops over the camp table.
  private const float DetourClearance = 3f; // waypoint stands this far clear of the grown solid
  private const int DetourRingPoints = 12;  // disc waypoint candidates around the ring
  private const float DetourExcludeDist = 7f; // candidates this close to origin/previous waypoint are skipped

  public static bool PointInSolid(Vector2 point, float radius)
  {
    for (int i = 0; i < Camps.Length; i++)
    {
      if (Camps[i].Buildings != null)
      {
        for (int b = 0; b < Camps[i].Buildings.Length; b++)
        {
          var box = Camps[i].Buildings[b];
          if (Mathf.Abs(point.X - box.C.X) < box.Hx + radius &&
              Mathf.Abs(point.Y - box.C.Y) < box.Hz + radius)
          {
            return true;
          }
        }

        continue;
      }

      if (point.DistanceTo(Camps[i].C) < Camps[i].BlockR + radius)
      {
        return true;
      }
    }

    return false;
  }

  public static bool SegmentBlocked(Vector2 origin, Vector2 destination, float radius,
      Vector2 exclude, out Vector2 waypoint)
  {
    waypoint = destination;
    if (!SegmentHitsAnySolid(origin, destination, radius))
    {
      return false;
    }

    // Candidates: every solid's corners (ring points for
    // the disc), grown by radius + clearance. A U-shaped
    // camp needs more than the blocking box's own corners
    // to route around (measured on Outpost C: the east
    // leg's north corner still faces the chamfer boxes),
    // so the pool is the whole table - one visibility
    // step, replanned at each waypoint. Prefer a corner
    // whose both legs are clear; else the shortest clear
    // first leg; candidates near the origin or the
    // previous waypoint are skipped so the route cannot
    // oscillate between two corners.
    float grow = radius + DetourClearance;
    float bestScore = float.MaxValue;
    float bestLegScore = float.MaxValue;
    float bestClearScore = float.MaxValue;
    Vector2 best = destination;
    Vector2 bestLeg = destination;
    Vector2 bestClear = destination;
    for (int i = 0; i < Camps.Length; i++)
    {
      int boxes = Camps[i].Buildings?.Length ?? 0;
      int candidates = boxes > 0 ? boxes * 4 : DetourRingPoints;
      for (int c = 0; c < candidates; c++)
      {
        Vector2 cand;
        if (boxes > 0)
        {
          var box = Camps[i].Buildings[c / 4];
          cand = new Vector2(
            box.C.X + ((c & 1) == 0 ? -1f : 1f) * (box.Hx + grow),
            box.C.Y + ((c & 2) == 0 ? -1f : 1f) * (box.Hz + grow));
        }
        else
        {
          float angle = c * Mathf.Tau / DetourRingPoints;
          cand = Camps[i].C + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) *
            (Camps[i].BlockR + grow);
        }

        float score = origin.DistanceTo(cand) + cand.DistanceTo(destination);
        if (score < bestScore) { bestScore = score; best = cand; }
        if (origin.DistanceTo(cand) < DetourExcludeDist ||
            exclude.DistanceTo(cand) < DetourExcludeDist ||
            PointInSolid(cand, radius) ||
            SegmentHitsAnySolid(origin, cand, radius))
        {
          continue;
        }

        if (score < bestLegScore) { bestLegScore = score; bestLeg = cand; }
        if (!SegmentHitsAnySolid(cand, destination, radius) && score < bestClearScore)
        {
          bestClearScore = score; bestClear = cand;
        }
      }
    }

    waypoint = bestClearScore < float.MaxValue ? bestClear
      : bestLegScore < float.MaxValue ? bestLeg : best;
    return true;
  }

  private static bool SegmentHitsAnySolid(Vector2 origin, Vector2 destination, float radius)
  {
    for (int i = 0; i < Camps.Length; i++)
    {
      if (Camps[i].Buildings != null)
      {
        for (int b = 0; b < Camps[i].Buildings.Length; b++)
        {
          var box = Camps[i].Buildings[b];
          if (SegmentHitsBox(origin, destination, box.C, box.Hx + radius, box.Hz + radius, out _))
          {
            return true;
          }
        }

        continue;
      }

      if (SegmentHitsDisc(origin, destination, Camps[i].C, Camps[i].BlockR + radius, out _))
      {
        return true;
      }
    }

    return false;
  }

  // Slab test: segment against an axis-aligned box;
  // tEnter is where the segment first enters (0 when the
  // origin is already inside).
  private static bool SegmentHitsBox(Vector2 origin, Vector2 destination, Vector2 centre,
      float hx, float hz, out float tEnter)
  {
    tEnter = 0f;
    float tMin = 0f;
    float tMax = 1f;
    var d = destination - origin;
    if (Mathf.Abs(d.X) < 0.0001f)
    {
      if (origin.X < centre.X - hx || origin.X > centre.X + hx) { return false; }
    }
    else
    {
      float t1 = (centre.X - hx - origin.X) / d.X;
      float t2 = (centre.X + hx - origin.X) / d.X;
      tMin = Mathf.Max(tMin, Mathf.Min(t1, t2));
      tMax = Mathf.Min(tMax, Mathf.Max(t1, t2));
      if (tMin > tMax) { return false; }
    }

    if (Mathf.Abs(d.Y) < 0.0001f)
    {
      if (origin.Y < centre.Y - hz || origin.Y > centre.Y + hz) { return false; }
    }
    else
    {
      float t1 = (centre.Y - hz - origin.Y) / d.Y;
      float t2 = (centre.Y + hz - origin.Y) / d.Y;
      tMin = Mathf.Max(tMin, Mathf.Min(t1, t2));
      tMax = Mathf.Min(tMax, Mathf.Max(t1, t2));
      if (tMin > tMax) { return false; }
    }

    tEnter = tMin;
    return true;
  }

  private static bool SegmentHitsDisc(Vector2 origin, Vector2 destination, Vector2 centre,
      float radius, out float tEnter)
  {
    var d = destination - origin;
    float lenSq = d.LengthSquared();
    float t = lenSq > 0.0001f
      ? Mathf.Clamp((centre - origin).Dot(d) / lenSq, 0f, 1f)
      : 0f;
    tEnter = t;
    return (origin + d * t).DistanceTo(centre) < radius;
  }
}
