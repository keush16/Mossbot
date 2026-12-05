using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Restoration state of the ground tiles (pure logic). Each tile has a level 0 (dry) .. 1 (lush).
    /// A restore wave schedules tiles by distance so the green circle grows outward over time.
    /// </summary>
    public class RestoreGrid
    {
        public readonly int Size;
        public readonly float TileSize;
        public readonly Vector2 Origin; // world xz of tile (0,0) corner
        readonly float[] level;
        readonly float[] start;         // time the tile starts turning green (float.MaxValue = not scheduled)
        public const float TurnTime = 0.6f;
        public readonly int ChunkTiles;
        /// <summary>Optional playable-tile mask (null = every tile counts). Masked-out tiles are never scheduled or counted.</summary>
        public bool[] Mask;
        public bool Playable(int x, int z) => Mask == null || Mask[z * Size + x];

        public RestoreGrid(int size, float tileSize, Vector2 origin, int chunkTiles = 10)
        {
            Size = size;
            TileSize = tileSize;
            Origin = origin;
            ChunkTiles = chunkTiles;
            level = new float[size * size];
            start = new float[size * size];
            for (int i = 0; i < start.Length; i++) start[i] = float.MaxValue;
        }

        public int ChunksPerSide => (Size + ChunkTiles - 1) / ChunkTiles;

        public float Level(int x, int z) => level[z * Size + x];

        public Vector2 TileCenter(int x, int z) => Origin + new Vector2((x + 0.5f) * TileSize, (z + 0.5f) * TileSize);

        public bool WorldToTile(Vector3 p, out int x, out int z)
        {
            x = Mathf.FloorToInt((p.x - Origin.x) / TileSize);
            z = Mathf.FloorToInt((p.z - Origin.y) / TileSize);
            return x >= 0 && z >= 0 && x < Size && z < Size;
        }

        public float LevelAt(Vector3 p) => WorldToTile(p, out int x, out int z) ? Level(x, z) : 0f;

        /// <summary>Schedules every tile within radius. Returns the tiles newly scheduled (for foliage spawning).</summary>
        public List<Vector2Int> Schedule(Vector3 center, float radius, float duration, float now)
        {
            var list = new List<Vector2Int>();
            Vector2 c = new Vector2(center.x, center.z);
            for (int z = 0; z < Size; z++)
            for (int x = 0; x < Size; x++)
            {
                if (!Playable(x, z)) continue;
                float d = Vector2.Distance(TileCenter(x, z), c);
                if (d > radius) continue;
                float t = now + (radius <= 0f ? 0f : d / radius * duration);
                int i = z * Size + x;
                if (t < start[i])
                {
                    bool fresh = start[i] == float.MaxValue && level[i] < 0.999f;
                    start[i] = t;
                    if (fresh) list.Add(new Vector2Int(x, z));
                }
            }
            return list;
        }

        public float StartTime(int x, int z) => start[z * Size + x];

        /// <summary>Advances levels; adds the chunk index of every changed tile to dirtyChunks.</summary>
        public void Tick(float now, HashSet<int> dirtyChunks)
        {
            int cps = ChunksPerSide;
            for (int i = 0; i < level.Length; i++)
            {
                if (start[i] == float.MaxValue || level[i] >= 1f) continue;
                if (now < start[i]) continue;
                float nl = Mathf.Clamp01((now - start[i]) / TurnTime);
                if (nl > level[i])
                {
                    level[i] = nl;
                    int x = i % Size, z = i / Size;
                    dirtyChunks?.Add((z / ChunkTiles) * cps + (x / ChunkTiles));
                }
            }
        }

        public void SetAll(float v)
        {
            for (int i = 0; i < level.Length; i++)
            {
                level[i] = v;
                if (v >= 1f) start[i] = 0f;
            }
        }

        public float RestoredFraction
        {
            get
            {
                float s = 0f; int n = 0;
                for (int i = 0; i < level.Length; i++)
                {
                    if (Mask != null && !Mask[i]) continue;
                    s += level[i]; n++;
                }
                return n == 0 ? 0f : s / n;
            }
        }
    }
}
