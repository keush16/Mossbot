using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>Plants that pop in with Scale 0 → 1.15 → 1.0 (GDD §6 "식물 팝업 애니메이션").</summary>
    public class Popper : MonoBehaviour
    {
        float delay, t, dur = 0.55f;
        Vector3 target;
        bool sound;

        public static void Pop(GameObject go, float delay, bool sound = false)
        {
            var p = go.AddComponent<Popper>();
            p.delay = delay;
            p.target = go.transform.localScale;
            p.sound = sound;
            go.transform.localScale = Vector3.zero;
        }

        void Update()
        {
            if (delay > 0f) { delay -= Time.deltaTime; return; }
            if (t == 0f && sound) AudioFX.I?.Pop();
            t += Time.deltaTime / dur;
            float s;
            if (t < 0.6f) s = Mathf.SmoothStep(0f, 1.15f, t / 0.6f);
            else s = Mathf.Lerp(1.15f, 1f, Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f));
            transform.localScale = target * s;
            if (t >= 1f)
            {
                transform.localScale = target;
                Destroy(this);
            }
        }
    }

    /// <summary>Mesh with a dry and a lush colour set that blends once the ground under it is restored.</summary>
    public class Restorable : MonoBehaviour
    {
        public Color32[] Dry, Lush;
        Mesh mesh;
        float t = -1f;
        public float Delay;
        public static readonly List<Restorable> All = new List<Restorable>();

        public static Restorable Make(GameObject go, MeshBuilder dry, MeshBuilder lush)
        {
            var r = go.AddComponent<Restorable>();
            r.mesh = go.GetComponent<MeshFilter>().sharedMesh;
            r.Dry = dry.C.ToArray();
            r.Lush = lush.C.ToArray();
            All.Add(r);
            return r;
        }

        void OnDestroy() => All.Remove(this);

        public bool Started => t >= 0f;

        public void Begin(float delay)
        {
            if (t >= 0f) return;
            t = 0f;
            Delay = delay;
        }

        void Update()
        {
            if (t < 0f || t >= 1f) return;
            if (Delay > 0f) { Delay -= Time.deltaTime; return; }
            t = Mathf.Min(1f, t + Time.deltaTime / 1.4f);
            Apply(t);
        }

        public void Apply(float k)
        {
            if (mesh == null || Dry == null) return;
            var c = new Color32[Dry.Length];
            for (int i = 0; i < c.Length; i++) c[i] = Color32.Lerp(Dry[i], Lush[i], k);
            mesh.colors32 = c;
        }

        public void ForceDone()
        {
            t = 1f;
            Apply(1f);
        }
    }

    /// <summary>Shared foliage meshes for restoration pop-ups.</summary>
    public static class FoliageKit
    {
        static Mesh[] tufts, flowers, clovers, bigFlowers;

        static void Ensure()
        {
            if (tufts != null) return;
            tufts = new Mesh[4];
            for (int i = 0; i < tufts.Length; i++)
            {
                var mb = new MeshBuilder();
                var rng = new Rng(100 + i);
                Props.Tuft(mb, Vector3.zero, rng.R(0.5f, 0.9f), rng.I(5, 9), rng, Pal.MossDark, i % 2 == 0 ? Pal.Grass3 : Pal.Grass);
                tufts[i] = mb.ToMesh("Tuft" + i);
            }
            Color[] cols = { Pal.FlowerPink, Pal.FlowerYellow, Pal.FlowerWhite, Pal.FlowerLilac, Pal.FlowerPink, Pal.FlowerYellow };
            flowers = new Mesh[cols.Length];
            for (int i = 0; i < cols.Length; i++)
            {
                var mb = new MeshBuilder();
                var rng = new Rng(200 + i);
                Props.Flower(mb, Vector3.zero, rng.R(0.55f, 0.9f), cols[i], rng, i % 3 == 2 ? 7 : 5);
                Props.Tuft(mb, Vector3.zero, 0.35f, 4, rng, Pal.MossDark, Pal.Grass);
                flowers[i] = mb.ToMesh("Flower" + i);
            }
            bigFlowers = new Mesh[3];
            for (int i = 0; i < bigFlowers.Length; i++)
            {
                var mb = new MeshBuilder();
                var rng = new Rng(300 + i);
                Props.Flower(mb, Vector3.zero, rng.R(1.4f, 2.2f), cols[i * 2 % cols.Length], rng, 6);
                Props.Flower(mb, new Vector3(0.4f, 0, 0.2f), rng.R(0.9f, 1.3f), cols[(i * 2 + 1) % cols.Length], rng, 5);
                Props.Tuft(mb, Vector3.zero, 0.6f, 7, rng, Pal.MossDark, Pal.Grass3);
                bigFlowers[i] = mb.ToMesh("BigFlower" + i);
            }
            clovers = new Mesh[2];
            for (int i = 0; i < clovers.Length; i++)
            {
                var mb = new MeshBuilder();
                var rng = new Rng(400 + i);
                for (int k = 0; k < 5; k++) Props.Clover(mb, new Vector3(rng.R(-0.4f, 0.4f), 0, rng.R(-0.4f, 0.4f)), rng.R(0.35f, 0.55f), rng);
                clovers[i] = mb.ToMesh("Clover" + i);
            }
        }

        public static GameObject Spawn(Transform parent, Vector3 pos, int kind, int variant, float scale, float yaw)
        {
            Ensure();
            Mesh m;
            switch (kind)
            {
                case 0: m = tufts[variant % tufts.Length]; break;
                case 1: m = flowers[variant % flowers.Length]; break;
                case 2: m = clovers[variant % clovers.Length]; break;
                default: m = bigFlowers[variant % bigFlowers.Length]; break;
            }
            var go = new GameObject("Plant");
            go.layer = 9;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MatLib.VLit;
            mr.shadowCastingMode = kind == 1 || kind == 3 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }

    /// <summary>Static dry decoration (tufts, twigs) per ground chunk that turns green with the tiles beneath.</summary>
    public class DecoLayer : MonoBehaviour
    {
        class Chunk
        {
            public MeshBuilder Mb = new MeshBuilder();
            public List<Color32> Lush = new List<Color32>();
            public List<int> TileOfVertex = new List<int>();
            public Mesh Mesh;
            public Color32[] Work;
        }

        Chunk[] chunks;
        RestoreGrid grid;
        public static DecoLayer I { get; private set; }

        public static DecoLayer Create(Transform parent, RestoreGrid grid)
        {
            var go = new GameObject("DecoLayer");
            go.transform.SetParent(parent, false);
            var d = go.AddComponent<DecoLayer>();
            d.grid = grid;
            int n = grid.ChunksPerSide;
            d.chunks = new Chunk[n * n];
            for (int i = 0; i < d.chunks.Length; i++) d.chunks[i] = new Chunk();
            I = d;
            return d;
        }

        /// <summary>Adds geometry built twice (same RNG seed) with dry and lush colours.</summary>
        public void Add(Vector3 pos, System.Action<MeshBuilder, bool> build)
        {
            if (!grid.WorldToTile(pos, out int tx, out int tz)) return;
            int cps = grid.ChunksPerSide;
            var ch = chunks[(tz / grid.ChunkTiles) * cps + (tx / grid.ChunkTiles)];
            var dry = new MeshBuilder();
            var lush = new MeshBuilder();
            build(dry, false);
            build(lush, true);
            if (dry.VertexCount != lush.VertexCount) return;
            int baseV = ch.Mb.VertexCount;
            ch.Mb.Add(dry, Matrix4x4.identity);
            ch.Lush.AddRange(lush.C);
            int tile = tz * grid.Size + tx;
            for (int i = 0; i < dry.VertexCount; i++) ch.TileOfVertex.Add(tile);
        }

        public void Finish()
        {
            foreach (var ch in chunks)
            {
                if (ch.Mb.VertexCount == 0) continue;
                var go = Props.Spawn("Deco", ch.Mb, transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
                ch.Mesh = go.GetComponent<MeshFilter>().sharedMesh;
                ch.Mesh.MarkDynamic();
                ch.Work = ch.Mb.C.ToArray();
            }
        }

        float acc;

        void Update()
        {
            acc += Time.deltaTime;
            if (acc < 0.1f) return;
            acc = 0f;
            Refresh(false);
        }

        public void Refresh(bool force)
        {
            foreach (var ch in chunks)
            {
                if (ch.Mesh == null) continue;
                bool changed = force;
                for (int i = 0; i < ch.Work.Length; i++)
                {
                    int tile = ch.TileOfVertex[i];
                    float lv = grid.Level(tile % grid.Size, tile / grid.Size);
                    if (lv <= 0f && !force) continue;
                    var c = Color32.Lerp(ch.Mb.C[i], ch.Lush[i], lv);
                    if (!c.Equals(ch.Work[i])) { ch.Work[i] = c; changed = true; }
                }
                if (changed) ch.Mesh.colors32 = ch.Work;
            }
        }
    }
}
