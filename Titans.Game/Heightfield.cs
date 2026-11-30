using Godot;
using Titans.Definitions;

namespace Titans;

// The heightfield (step 3, phase 5): the baked grid and
// its bilinear sampler as an owned object - the data
// Main.HeightAt has always served, built from the active
// map's RawHeight recipe at the world's size and segment
// count. Main keeps the static facade (the gait, the hit
// model and the debris sim all call it); the grid itself
// lives here, held by the world's MapNode.
public sealed class Heightfield
{
  private readonly float[] Grid;
  private readonly int Size;
  private readonly int Segs;

  public Heightfield(MapDef map, int size, int segs)
  {
    this.Size = size;
    this.Segs = segs;
    int n = segs + 1;
    this.Grid = new float[n * n];
    float half = size / 2f;
    float step = (float)size / segs;
    for (int j = 0; j < n; j++)
    {
      for (int i = 0; i < n; i++)
      {
        this.Grid[j * n + i] = map.RawHeight(-half + i * step, -half + j * step);
      }
    }
  }

  private int GridN => this.Segs + 1; // sample points per side

  // Terrain height: bilinear sample of the grid (constant
  // outside the world, clamped to the rim). Called
  // constantly - keep it allocation-free.
  public float Sample(float x, float z)
  {
    float half = this.Size / 2f;
    float scale = this.Segs / (float)this.Size;
    float gx = Mathf.Clamp((x + half) * scale, 0f, this.Segs - 0.001f);
    float gz = Mathf.Clamp((z + half) * scale, 0f, this.Segs - 0.001f);
    int ix = (int)gx, iz = (int)gz;
    float fx = gx - ix, fz = gz - iz;
    int i0 = iz * this.GridN + ix;
    float a = this.Grid[i0], b = this.Grid[i0 + 1], c = this.Grid[i0 + this.GridN], d = this.Grid[i0 + this.GridN + 1];
    return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
  }

  // The stored analytic height at a grid node (the
  // terrain mesh builder and the verification hook).
  public float NodeHeight(int i, int j) => this.Grid[j * this.GridN + i];

  public Vector3 NodeNormal(int i, int j, float step)
  {
    int il = Mathf.Max(i - 1, 0), ir = Mathf.Min(i + 1, this.GridN - 1);
    int jd = Mathf.Max(j - 1, 0), ju = Mathf.Min(j + 1, this.GridN - 1);
    float dhdx = (this.Grid[j * this.GridN + ir] - this.Grid[j * this.GridN + il]) / ((ir - il) * step);
    float dhdz = (this.Grid[ju * this.GridN + i] - this.Grid[jd * this.GridN + i]) / ((ju - jd) * step);
    return new Vector3(-dhdx, 1f, -dhdz).Normalized();
  }
}
