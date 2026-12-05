using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// The Zone 1 floor: flat-shaded 2 m tiles covering the northern arc of the round greenhouse
    /// (only tiles inside World.InZ1 + a margin are built), whose vertex colours blend dry soil → lush grass
    /// as the RestoreGrid levels rise (GDD §6 "환경 블렌딩" done with vertex colours instead of Shader Graph).
    /// </summary>
    public class GroundField : MonoBehaviour
    {
        public const int Size = 68;
        public const float Tile = 2f;
        public const float OriginX = -58f, OriginZ = -44f;   // grid covers x -58..78, z -44..92
        bool[] include;
        public RestoreGrid Grid;
        float[,] heights;
        Mesh[] chunkMeshes;
        readonly HashSet<int> dirty = new HashSet<int>();
        public static GroundField I { get; private set; }

        public struct Flat { public Vector2 C; public float R; public float H; }
        static readonly List<Flat> flats = new List<Flat>();

        public static void AddFlat(float x, float z, float r, float h = 0f) => flats.Add(new Flat { C = new Vector2(x, z), R = r, H = h });

        public static float RawHeight(float x, float z)
        {
            float h = (Noise.Fbm(x * 0.045f + 10f, z * 0.045f + 3f, 11, 3) - 0.5f) * 1.6f;
            h += (Noise.Hash01(Mathf.RoundToInt(x * 2), Mathf.RoundToInt(z * 2), 5, 3) - 0.5f) * 0.12f;
            foreach (var f in flats)
            {
                float d = Vector2.Distance(new Vector2(x, z), f.C);
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(f.R, f.R + 5f, d));
                h = Mathf.Lerp(f.H, h, t);
            }
            // rise a little toward the glass, the shelf foot and the side walls so the edges feel enclosed
            float r = World.TreeDist(x, z), b = World.Bearing(x, z);
            h += Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(World.GlassR - 9f, World.GlassR, r)) * 0.9f;
            h += Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(World.ShelfR + 4f, World.ShelfR, r)) * 0.7f;
            float side = Mathf.Min(Mathf.Abs(b - World.WestBearing), Mathf.Abs(b - World.EastBearing)) * Mathf.Deg2Rad * r;
            h += Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 1f, side)) * 0.6f;
            return h;
        }

        public float Height(float x, float z)
        {
            float gx = (x - OriginX) / Tile, gz = (z - OriginZ) / Tile;
            int ix = Mathf.Clamp(Mathf.FloorToInt(gx), 0, Size - 1), iz = Mathf.Clamp(Mathf.FloorToInt(gz), 0, Size - 1);
            float fx = Mathf.Clamp01(gx - ix), fz = Mathf.Clamp01(gz - iz);
            float a = heights[ix, iz], b = heights[ix + 1, iz], c = heights[ix, iz + 1], d = heights[ix + 1, iz + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
        }

        public static GroundField Create(Transform parent)
        {
            var go = new GameObject("Ground");
            go.transform.SetParent(parent, false);
            var g = go.AddComponent<GroundField>();
            I = g;
            g.Build();
            return g;
        }

        void Build()
        {
            Grid = new RestoreGrid(Size, Tile, new Vector2(OriginX, OriginZ), 10);
            heights = new float[Size + 1, Size + 1];
            for (int x = 0; x <= Size; x++)
            for (int z = 0; z <= Size; z++)
                heights[x, z] = RawHeight(OriginX + x * Tile, OriginZ + z * Tile);
            include = new bool[Size * Size];
            Grid.Mask = new bool[Size * Size];
            for (int z = 0; z < Size; z++)
            for (int x = 0; x < Size; x++)
            {
                Vector2 tc = Grid.TileCenter(x, z);
                include[z * Size + x] = World.InZ1(tc.x, tc.y, 5f);
                Grid.Mask[z * Size + x] = World.InZ1(tc.x, tc.y, 0f);
            }

            int cps = Grid.ChunksPerSide;
            chunkMeshes = new Mesh[cps * cps];
            for (int cz = 0; cz < cps; cz++)
            for (int cx = 0; cx < cps; cx++)
            {
                var mb = new MeshBuilder();
                BuildChunk(mb, cx, cz);
                var cgo = Props.Spawn("GroundChunk", mb, transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
                chunkMeshes[cz * cps + cx] = cgo.GetComponent<MeshFilter>().sharedMesh;
                chunkMeshes[cz * cps + cx].MarkDynamic();
            }
            // single collision mesh
            var col = new MeshBuilder();
            for (int x = 0; x < Size; x++)
            for (int z = 0; z < Size; z++)
                if (include[z * Size + x]) AddTileGeo(col, x, z, new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255));
            var colGo = new GameObject("GroundCollider");
            colGo.transform.SetParent(transform, false);
            colGo.AddComponent<MeshCollider>().sharedMesh = col.ToMesh("GroundCollider");
        }

        Vector3 P(int x, int z) => new Vector3(OriginX + x * Tile, heights[x, z], OriginZ + z * Tile);

        void AddTileGeo(MeshBuilder mb, int x, int z, Color32 c0, Color32 c1)
        {
            Vector3 a = P(x, z), b = P(x + 1, z), c = P(x + 1, z + 1), d = P(x, z + 1);
            // alternate the diagonal for a less regular faceting
            if (((x + z) & 1) == 0)
            {
                mb.TriRaw(a, d, c, c0);
                mb.TriRaw(a, c, b, c1);
            }
            else
            {
                mb.TriRaw(a, d, b, c0);
                mb.TriRaw(d, c, b, c1);
            }
        }

        void BuildChunk(MeshBuilder mb, int cx, int cz)
        {
            int n = Grid.ChunkTiles;
            for (int z = cz * n; z < Mathf.Min(Size, (cz + 1) * n); z++)
            for (int x = cx * n; x < Mathf.Min(Size, (cx + 1) * n); x++)
            {
                if (!include[z * Size + x]) continue;
                TileColors(x, z, out Color32 c0, out Color32 c1);
                AddTileGeo(mb, x, z, c0, c1);
            }
        }

        public static Color DryColor(float wx, float wz, int salt)
        {
            float n = Noise.Fbm(wx * 0.08f, wz * 0.08f, 21, 2);
            float h = Noise.Hash01(Mathf.RoundToInt(wx * 3), Mathf.RoundToInt(wz * 3), salt, 9);
            Color c = Color.Lerp(Pal.SoilDry2, Pal.SoilDry3, n);
            c = Color.Lerp(c, Pal.SoilDry, h * 0.5f);
            return Pal.Jit(c, 0.035f, h);
        }

        public static Color LushColor(float wx, float wz, int salt)
        {
            float n = Noise.Fbm(wx * 0.07f + 40f, wz * 0.07f, 23, 2);
            float h = Noise.Hash01(Mathf.RoundToInt(wx * 3), Mathf.RoundToInt(wz * 3), salt, 13);
            Color c = Color.Lerp(Pal.Grass2, Pal.Grass3, n);
            if (h > 0.8f) c = Color.Lerp(c, Pal.Moss, 0.5f);
            return Pal.Jit(c, 0.04f, h);
        }

        void TileColors(int x, int z, out Color32 c0, out Color32 c1)
        {
            float lv = Grid.Level(x, z);
            Vector2 tc = Grid.TileCenter(x, z);
            float e0 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(lv * 1.25f));
            float e1 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(lv * 1.25f - 0.25f));
            c0 = MeshBuilder.Col(Color.Lerp(DryColor(tc.x - 0.5f, tc.y, 1), LushColor(tc.x - 0.5f, tc.y, 1), e0));
            c1 = MeshBuilder.Col(Color.Lerp(DryColor(tc.x + 0.5f, tc.y, 2), LushColor(tc.x + 0.5f, tc.y, 2), e1));
        }

        /// <summary>Restoration level at a grid corner: average of the 4 tiles sharing it (smooth edges).</summary>
        float CornerLevel(int i, int j)
        {
            float sum = 0f; int n = 0;
            for (int dz = -1; dz <= 0; dz++)
            for (int dx = -1; dx <= 0; dx++)
            {
                int x = i + dx, z = j + dz;
                if (x < 0 || z < 0 || x >= Size || z >= Size) continue;
                sum += Grid.Level(x, z); n++;
            }
            return n == 0 ? 0f : sum / n;
        }

        float CornerBlend(int i, int j)
        {
            float cl = CornerLevel(i, j);
            if (cl <= 0f) return 0f;
            if (cl >= 1f) return 1f;
            float jit = (Noise.Hash01(i, j, 5, 77) - 0.5f) * 0.4f;
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(cl * 1.5f - 0.2f + jit));
        }

        void RecolorChunk(int idx)
        {
            int cps = Grid.ChunksPerSide;
            int cx = idx % cps, cz = idx / cps;
            var cols = new List<Color32>();
            int n = Grid.ChunkTiles;
            for (int z = cz * n; z < Mathf.Min(Size, (cz + 1) * n); z++)
            for (int x = cx * n; x < Mathf.Min(Size, (cx + 1) * n); x++)
            {
                if (!include[z * Size + x]) continue;
                Vector2 tc = Grid.TileCenter(x, z);
                Color d0 = DryColor(tc.x - 0.5f, tc.y, 1), l0 = LushColor(tc.x - 0.5f, tc.y, 1);
                Color d1 = DryColor(tc.x + 0.5f, tc.y, 2), l1 = LushColor(tc.x + 0.5f, tc.y, 2);
                float ea = CornerBlend(x, z), eb = CornerBlend(x + 1, z), ec = CornerBlend(x + 1, z + 1), ed = CornerBlend(x, z + 1);
                Color32 A0 = MeshBuilder.Col(Color.Lerp(d0, l0, ea)), B0 = MeshBuilder.Col(Color.Lerp(d0, l0, eb)), C0 = MeshBuilder.Col(Color.Lerp(d0, l0, ec)), D0 = MeshBuilder.Col(Color.Lerp(d0, l0, ed));
                Color32 A1 = MeshBuilder.Col(Color.Lerp(d1, l1, ea)), B1 = MeshBuilder.Col(Color.Lerp(d1, l1, eb)), C1 = MeshBuilder.Col(Color.Lerp(d1, l1, ec)), D1 = MeshBuilder.Col(Color.Lerp(d1, l1, ed));
                if (((x + z) & 1) == 0)
                {
                    cols.Add(A0); cols.Add(D0); cols.Add(C0);
                    cols.Add(A1); cols.Add(C1); cols.Add(B1);
                }
                else
                {
                    cols.Add(A0); cols.Add(D0); cols.Add(B0);
                    cols.Add(D1); cols.Add(C1); cols.Add(B1);
                }
            }
            chunkMeshes[idx].SetColors(cols);
        }

        float acc;

        void Update()
        {
            Grid.Tick(Time.time, dirty);
            acc += Time.deltaTime;
            if (dirty.Count > 0 && acc > 0.05f)
            {
                acc = 0f;
                var all = new HashSet<int>();
                int cps = Grid.ChunksPerSide;
                foreach (int i in dirty)
                {
                    int cx = i % cps, cz = i / cps;
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = cx + dx, nz = cz + dz;
                        if (nx >= 0 && nz >= 0 && nx < cps && nz < cps) all.Add(nz * cps + nx);
                    }
                }
                foreach (int i in all) RecolorChunk(i);
                dirty.Clear();
            }
        }

        /// <summary>Immediately applies all levels (capture mode / debugging).</summary>
        public void ForceRefresh()
        {
            Grid.Tick(Time.time, dirty);
            for (int i = 0; i < chunkMeshes.Length; i++) RecolorChunk(i);
            dirty.Clear();
        }
    }
}
