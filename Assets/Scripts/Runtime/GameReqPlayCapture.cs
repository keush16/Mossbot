using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// -mossreqplay DIR: one timed playthrough of the REQUIRED path only (start → entering Zone 3), capture mode only.
    /// The robot is moved through the real RobotController (DebugMove = held WASD relative to the camera), the camera
    /// is turned like a mouse, tools fire through the real MultiTool (DebugFire = held LMB), E presses call the target the
    /// game itself would pick (InteractTarget), crafts go through TryCraft (the panel button) with real print times.
    /// Nothing in the world is changed by this file; it only drives inputs, takes screenshots and writes audit.txt.
    /// </summary>
    public partial class Game
    {
        // ------------------------------------------------------------------ run state
        string rpDir;
        System.Text.StringBuilder rpLog, rpErr;
        float rpT0, rpReal0, rpExcluded, rpEstWalkForTeleports, rpWalked, rpRidden, rpBeat;
        Vector3 rpLastPos; bool rpHavePos;
        int rpShotN, rpTeleports, rpStuckEvents, rpBaseTrips, rpRampTrips, rpPowerSaves;
        bool rpDone, rpAbort, rpFreeze;
        string rpAbortWhy = "";
        Transform rpLastThing;
        readonly Dictionary<string, int> rpGathered = new Dictionary<string, int>();

        class RpStepRow { public string Step; public float Start, End; public float WalkStart, WalkEnd; public string Notes = ""; }
        readonly List<RpStepRow> rpRows = new List<RpStepRow>();
        class RpShotReq { public string Name; public int Kind; public float Due; public Transform Thing; }   // kind 0 play, 1 close
        readonly List<RpShotReq> rpQueue = new List<RpShotReq>();

        float RpNow => Time.time - rpT0;

        void RpLog(string s)
        {
            string line = $"[{RpNow,7:F1}s | real {Time.realtimeSinceStartup - rpReal0,7:F1}s] {s}";
            rpLog.AppendLine(line);
            Debug.Log("[MossBot][reqplay] " + line);
        }

        void RpNote(string s)
        {
            RpLog(s);
            if (rpRows.Count > 0) rpRows[rpRows.Count - 1].Notes += (rpRows[rpRows.Count - 1].Notes.Length > 0 ? "; " : "") + s;
        }

        // ------------------------------------------------------------------ nav grid
        class NavGrid
        {
            public float MinX, MinZ; public int NX, NZ; public bool Upper;
            public float[] H; public bool[] Ok, Reach; public byte[] Clr;
            public sbyte[] Edge;   // per cell x 8 dirs: 0 unknown, 1 open, 2 blocked
            public int Idx(int x, int z) => z * NX + x;
            public Vector3 Center(int i) => new Vector3(MinX + (i % NX + 0.5f), H[i], MinZ + (i / NX + 0.5f));
            public bool In(int x, int z) => x >= 0 && z >= 0 && x < NX && z < NZ;
            public int CellOf(Vector3 p) { int x = Mathf.FloorToInt(p.x - MinX), z = Mathf.FloorToInt(p.z - MinZ); return In(x, z) ? Idx(x, z) : -1; }
        }

        static readonly int[] NDX = { 1, -1, 0, 0, 1, 1, -1, -1 }, NDZ = { 0, 0, 1, -1, 1, -1, 1, -1 };
        const int NavMask = ~((1 << 8) | (1 << 9) | (1 << 2));
        NavGrid navLow, navUp;

        NavGrid BuildGrid(bool upper)
        {
            var g = new NavGrid { Upper = upper };
            if (upper) { g.MinX = 22f; g.MinZ = -100f; g.NX = 64; g.NZ = 86; }
            else { g.MinX = -60f; g.MinZ = -46f; g.NX = 140; g.NZ = 88; }
            int n = g.NX * g.NZ;
            g.H = new float[n]; g.Ok = new bool[n]; g.Reach = new bool[n]; g.Clr = new byte[n]; g.Edge = new sbyte[n * 8];
            for (int iz = 0; iz < g.NZ; iz++)
            for (int ix = 0; ix < g.NX; ix++)
            {
                float x = g.MinX + ix + 0.5f, z = g.MinZ + iz + 0.5f;
                int i = g.Idx(ix, iz);
                var hits = Physics.RaycastAll(new Vector3(x, 40f, z), Vector3.down, 60f, NavMask, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => b.distance.CompareTo(a.distance));
                foreach (var h in hits)
                {
                    if (upper && h.point.y < World.RampH - 1.5f) continue;
                    if (!upper && h.point.y > World.RampH - 3f) continue;
                    if (Vector3.Angle(h.normal, Vector3.up) > Tuning.RobotSlopeLimit) continue;
                    if (h.collider.GetComponentInParent<Target>() is ResourceNode) continue;   // nodes vanish when collected
                    Vector3 p = h.point;
                    if (Physics.CheckCapsule(p + Vector3.up * 0.48f, p + Vector3.up * 1.0f, 0.36f, NavMask, QueryTriggerInteraction.Ignore)) continue;
                    if (World.IsWater(p.x, p.z) && p.y < World.WaterY + 0.1f) continue;
                    g.H[i] = p.y; g.Ok[i] = true;
                    break;
                }
            }
            // reachability from the base pad (low) or the ramp-top platform (up)
            Vector3 s0 = upper ? World.RampWorld(World.RampLen + 3f, 0f, World.RampH) : World.BasePad.transform.position + new Vector3(2.5f, 0, -2.5f);
            int si = NearestOk(g, s0, 4f, false);
            if (si < 0) { RpLog("WARN nav start cell not found (upper=" + upper + ")"); return g; }
            var q = new Queue<int>();
            g.Reach[si] = true; q.Enqueue(si);
            int cnt = 0;
            while (q.Count > 0)
            {
                int i = q.Dequeue(); cnt++;
                for (int k = 0; k < 4; k++)
                {
                    int jx = i % g.NX + NDX[k], jz = i / g.NX + NDZ[k];
                    if (!g.In(jx, jz)) continue;
                    int j = g.Idx(jx, jz);
                    if (g.Reach[j] || !EdgeOpen(g, i, k)) continue;
                    g.Reach[j] = true; q.Enqueue(j);
                }
            }
            // clearance (Chebyshev distance to a non-reachable cell, capped at 4)
            var dq = new Queue<int>();
            for (int i = 0; i < n; i++) { if (!g.Reach[i]) { g.Clr[i] = 0; dq.Enqueue(i); } else g.Clr[i] = 4; }
            while (dq.Count > 0)
            {
                int i = dq.Dequeue();
                for (int k = 0; k < 8; k++)
                {
                    int jx = i % g.NX + NDX[k], jz = i / g.NX + NDZ[k];
                    if (!g.In(jx, jz)) continue;
                    int j = g.Idx(jx, jz);
                    if (g.Clr[j] > g.Clr[i] + 1) { g.Clr[j] = (byte)(g.Clr[i] + 1); dq.Enqueue(j); }
                }
            }
            RpLog($"nav grid {(upper ? "upper (Z2)" : "lower (Z1)")}: reachable cells {cnt}");
            return g;
        }

        bool EdgeOpen(NavGrid g, int i, int k)
        {
            int e = i * 8 + k;
            if (g.Edge[e] != 0) return g.Edge[e] == 1;
            int jx = i % g.NX + NDX[k], jz = i / g.NX + NDZ[k];
            bool open = false;
            if (g.In(jx, jz))
            {
                int j = g.Idx(jx, jz);
                if (g.Ok[i] && g.Ok[j] && Mathf.Abs(g.H[j] - g.H[i]) <= 0.45f)
                {
                    Vector3 pa = g.Center(i) + Vector3.up * 0.7f, pb = g.Center(j) + Vector3.up * 0.7f;
                    open = !Physics.Linecast(pa, pb, NavMask, QueryTriggerInteraction.Ignore) && !Physics.Linecast(pb, pa, NavMask, QueryTriggerInteraction.Ignore);
                    if (open && k >= 4)
                    {
                        // diagonal: both orthogonal neighbours must be open too (no corner cutting)
                        int a = g.Idx(i % g.NX + NDX[k], i / g.NX), b = g.Idx(i % g.NX, i / g.NX + NDZ[k]);
                        open = g.Ok[a] && g.Ok[b] && Mathf.Abs(g.H[a] - g.H[i]) <= 0.45f && Mathf.Abs(g.H[b] - g.H[i]) <= 0.45f;
                    }
                }
            }
            g.Edge[e] = (sbyte)(open ? 1 : 2);
            return open;
        }

        int NearestOk(NavGrid g, Vector3 p, float radius, bool needReach)
        {
            int cx = Mathf.FloorToInt(p.x - g.MinX), cz = Mathf.FloorToInt(p.z - g.MinZ);
            int R = Mathf.CeilToInt(radius);
            int best = -1; float bd = float.MaxValue;
            for (int z = cz - R; z <= cz + R; z++)
            for (int x = cx - R; x <= cx + R; x++)
            {
                if (!g.In(x, z)) continue;
                int i = g.Idx(x, z);
                if (!g.Ok[i] || (needReach && !g.Reach[i])) continue;
                Vector3 c = g.Center(i);
                float d = new Vector2(c.x - p.x, c.z - p.z).sqrMagnitude + Mathf.Abs(c.y - p.y) * 0.5f;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>A* to any reachable cell satisfying goal(). minClr: required clearance (cart = 2).</summary>
        List<Vector3> FindPath(NavGrid g, Vector3 from, Vector3 aim, System.Func<Vector3, bool> goal, int minClr)
        {
            int s = NearestOk(g, from, 4f, true);
            if (s < 0) return null;
            int n = g.NX * g.NZ;
            var gs = new float[n]; var par = new int[n]; var closed = new bool[n];
            for (int i = 0; i < n; i++) { gs[i] = float.MaxValue; par[i] = -1; }
            var open = new SortedSet<(float, int)>();
            gs[s] = 0; open.Add((Vector2.Distance(new Vector2(from.x, from.z), new Vector2(aim.x, aim.z)), s));
            int found = -1, iter = 0;
            while (open.Count > 0 && iter++ < 60000)
            {
                var cur = open.Min; open.Remove(cur);
                int i = cur.Item2;
                if (closed[i]) continue;
                closed[i] = true;
                Vector3 c = g.Center(i);
                if (goal(c)) { found = i; break; }
                for (int k = 0; k < 8; k++)
                {
                    int jx = i % g.NX + NDX[k], jz = i / g.NX + NDZ[k];
                    if (!g.In(jx, jz)) continue;
                    int j = g.Idx(jx, jz);
                    if (closed[j] || !g.Reach[j]) continue;
                    if (g.Clr[j] < minClr && !goal(g.Center(j))) continue;
                    if (!EdgeOpen(g, i, k)) continue;
                    float step = k < 4 ? 1f : 1.4142f;
                    float pen = g.Clr[j] <= 1 ? 1.6f : g.Clr[j] == 2 ? 0.5f : 0f;
                    if (minClr >= 2) pen *= 2f;
                    float ng = gs[i] + step + pen;
                    if (ng < gs[j])
                    {
                        gs[j] = ng; par[j] = i;
                        Vector3 cj = g.Center(j);
                        open.Add((ng + Vector2.Distance(new Vector2(cj.x, cj.z), new Vector2(aim.x, aim.z)) * 0.999f, j));
                    }
                }
            }
            if (found < 0) return null;
            var path = new List<Vector3>();
            for (int i = found; i >= 0; i = par[i]) path.Add(g.Center(i));
            path.Reverse();
            return path;
        }

        bool GridLineClear(NavGrid g, Vector3 a, Vector3 b, int minClr)
        {
            float d = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            int steps = Mathf.CeilToInt(d / 0.4f);
            int prev = g.CellOf(a);
            for (int s = 1; s <= steps; s++)
            {
                Vector3 p = Vector3.Lerp(a, b, s / (float)steps);
                int c = g.CellOf(p);
                if (c < 0 || !g.Reach[c] || g.Clr[c] < Mathf.Max(1, minClr)) return false;
                if (prev >= 0 && c != prev && Mathf.Abs(g.H[c] - g.H[prev]) > 0.45f) return false;
                prev = c;
            }
            return true;
        }

        bool OnUpper(Vector3 p) => p.y > World.RampH - 2f;
        NavGrid GridFor(Vector3 p) => Z3Grid(p) ?? (OnUpper(p) ? navUp : navLow);

        // ------------------------------------------------------------------ low-level "hands"
        void FaceCam(float yaw, float pitch, float dt, float rate = 260f)
        {
            Cam.Yaw = Mathf.MoveTowardsAngle(Cam.Yaw, yaw, rate * dt);
            Cam.Pitch = Mathf.MoveTowards(Cam.Pitch, Mathf.Clamp(pitch, -30f, 78f), rate * 0.5f * dt);
        }

        void SetMoveWorld(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) { DebugMove = Vector2.zero; return; }
            Vector3 local = Quaternion.Euler(0, -Cam.Yaw, 0) * dir.normalized;
            DebugMove = new Vector2(local.x, local.z);
            if (DebugMove.sqrMagnitude < 1e-4f) DebugMove = new Vector2(0f, 0.01f);
        }

        bool rpPowerSaveSeen;

        void RpTrack()
        {
            rpBeat = Time.realtimeSinceStartup;
            Vector3 p = Riding ? Ridden.transform.position : Robot.transform.position;
            if (rpHavePos)
            {
                float d = new Vector2(p.x - rpLastPos.x, p.z - rpLastPos.z).magnitude;
                if (d < 3f) { if (Riding) rpRidden += d; else rpWalked += d; }
            }
            rpLastPos = p; rpHavePos = true;
            if (Mode == State.PowerSave && !rpPowerSaveSeen) { rpPowerSaveSeen = true; rpPowerSaves++; RpNote("POWER SAVE: battery ran out (game returns the robot to a pad)"); }
            if (Mode == State.Play) rpPowerSaveSeen = false;
        }

        IEnumerator Frame() { RpTrack(); yield return null; }

        IEnumerator WaitPlay(float s)
        {
            float t = 0f;
            while (t < s) { DebugMove = Vector2.zero; t += Time.deltaTime; RpTrack(); yield return null; }
        }

        IEnumerator WaitPowerSave()
        {
            while (Mode == State.PowerSave) { DebugMove = Vector2.zero; DebugFire = false; RpTrack(); yield return null; }
        }

        void RpTeleport(Vector3 p, string why)
        {
            Vector3 from = Robot.transform.position;
            float d = Vector3.Distance(from, p);
            rpTeleports++;
            rpEstWalkForTeleports += d / Tuning.WalkSpeed;
            RpNote($"TELEPORT ({why}) {d:F1} m from ({from.x:F1},{from.y:F1},{from.z:F1}) to ({p.x:F1},{p.y:F1},{p.z:F1}); stuck time excluded, est. walk {d / Tuning.WalkSpeed:F1}s added back in the adjusted total");
            Robot.Teleport(p + Vector3.up * 0.35f, Robot.Yaw);
            Cam.Snap();
        }

        // ------------------------------------------------------------------ walking
        bool rpOk;

        /// <summary>Walk (held W + mouse steering) to a cell satisfying goal; result in rpOk.</summary>
        IEnumerator WalkTo(Vector3 aim, System.Func<Vector3, bool> goal, string what, float timeout = 150f)
        {
            rpOk = false;
            if (Riding) { yield return Dismount(); }
            float tStart = Time.time; float d0 = rpWalked;
            int replans = 0; float stuckSince = -1f;
            while (replans < 7 && !rpAbort)
            {
                Vector3 rp = Robot.transform.position;
                if (goal(rp)) { rpOk = true; break; }
                var g = GridFor(rp);
                var path = FindPath(g, rp, aim, goal, 1);
                if (path == null)
                {
                    RpNote($"no path for '{what}' from ({rp.x:F1},{rp.y:F1},{rp.z:F1}) on {(g.Upper ? "upper" : "lower")} grid");
                    if (NearestOk(g, rp, 1.0f, true) >= 0)
                    {
                        // standing on the grid but no goal cell (goal is on a raised pad / inside a collider footprint): walk straight at it
                        yield return DirectApproach(aim, goal, 4f);
                        break;
                    }
                    int c = NearestOk(g, rp, 6f, true);
                    if (c >= 0)
                    {
                        var cc = g.Center(c); float tt = 0f;
                        while (tt < 1f) { Vector3 dd = cc - Robot.transform.position; SetMoveWorld(dd); tt += Time.deltaTime; RpTrack(); yield return null; }
                        DebugMove = Vector2.zero;
                    }
                    replans++;
                    continue;
                }
                int wi = 0;
                float lastCheck = Time.time; Vector3 lastP = rp; float bestGoalDist = float.MaxValue; float lastImprove = Time.time;
                bool replan = false;
                while (!rpAbort)
                {
                    yield return WaitPowerSave();
                    rp = Robot.transform.position;
                    if (goal(rp)) { rpOk = true; break; }
                    if (Time.time - tStart > timeout) { RpNote($"walk '{what}' timed out after {timeout:F0}s"); break; }
                    for (int k = Mathf.Min(path.Count - 1, wi + 10); k > wi; k--)
                        if (GridLineClear(g, rp, path[k], 1)) { wi = k; break; }
                    Vector3 wp = path[wi];
                    if (HDist(wp, rp) < 0.6f)
                    {
                        if (wi >= path.Count - 1)
                        {
                            yield return DirectApproach(aim, goal, 3f);
                            if (rpOk) break;
                            replan = true; break;
                        }
                        wi++; wp = path[wi];
                    }
                    Vector3 dir = wp - rp; dir.y = 0f;
                    float yaw = Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Robot.transform.forward).eulerAngles.y;
                    FaceCam(yaw, 14f, Time.deltaTime, 200f);
                    SetMoveWorld(dir);
                    RpTrack();
                    yield return null;
                    float gd = HDist(aim, rp);
                    if (gd < bestGoalDist - 0.3f) { bestGoalDist = gd; lastImprove = Time.time; }
                    if (Time.time - lastCheck > 1.5f)
                    {
                        float moved = Vector3.Distance(Robot.transform.position, lastP);
                        lastCheck = Time.time; lastP = Robot.transform.position;
                        if (moved < 0.6f)
                        {
                            rpStuckEvents++;
                            if (stuckSince < 0f) stuckSince = Time.time - 1.5f;
                            RpLog($"stuck while walking to '{what}' at ({rp.x:F1},{rp.y:F1},{rp.z:F1}); sidestep + replan");
                            Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * ((rpStuckEvents % 2 == 0) ? 1f : -1f);
                            float tt = 0f;
                            while (tt < 0.6f) { SetMoveWorld(side - dir.normalized * 0.5f); tt += Time.deltaTime; RpTrack(); yield return null; }
                            if (Time.time - stuckSince > 9f)
                            {
                                int ahead = Mathf.Min(path.Count - 1, wi + 4);
                                rpExcluded += Time.time - stuckSince;
                                RpTeleport(path[ahead], "stuck > 9 s walking to " + what);
                                stuckSince = -1f;
                            }
                            replan = true; break;
                        }
                        else stuckSince = -1f;
                    }
                    if (Time.time - lastImprove > 25f) { RpLog($"no progress toward '{what}' for 25 s; replan"); replan = true; break; }
                }
                DebugMove = Vector2.zero;
                if (rpOk || !replan) break;
                replans++;
            }
            DebugMove = Vector2.zero;
            if (!rpOk && !rpAbort)
            {
                Vector3 rp = Robot.transform.position;
                RpNote($"WARN could not walk to '{what}' (at ({rp.x:F1},{rp.y:F1},{rp.z:F1}))");
            }
            RpLog($"walk '{what}': {(rpOk ? "arrived" : "FAILED")} in {Time.time - tStart:F1}s, {rpWalked - d0:F1} m");
        }

        static float HDist(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>Final approach: held W straight at the aim point until goal() or a stall; sets rpOk.</summary>
        IEnumerator DirectApproach(Vector3 aim, System.Func<Vector3, bool> goal, float maxT)
        {
            float t = 0f, chk = 0f; Vector3 lastP = Robot.transform.position;
            while (t < maxT && !rpAbort)
            {
                Vector3 rp = Robot.transform.position;
                if (goal(rp)) { rpOk = true; break; }
                Vector3 dir = aim - rp; dir.y = 0f;
                if (dir.magnitude < 0.25f) break;
                FaceCam(Quaternion.LookRotation(dir).eulerAngles.y, 14f, Time.deltaTime, 200f);
                SetMoveWorld(dir);
                t += Time.deltaTime; chk += Time.deltaTime; RpTrack();
                yield return null;
                if (chk > 1f) { chk = 0f; if (Vector3.Distance(Robot.transform.position, lastP) < 0.3f) break; lastP = Robot.transform.position; }
            }
            DebugMove = Vector2.zero;
            if (!rpOk && goal(Robot.transform.position)) rpOk = true;
        }

        Vector3 ClosestOn(Target t, Vector3 p)
        {
            var col = t.GetComponent<Collider>();
            return col != null && col.enabled && !col.isTrigger ? col.ClosestPoint(p) : t.transform.position;
        }

        bool LineHitsTarget(Vector3 from, Target t)
        {
            if (Physics.Linecast(from, t.AimPoint, out RaycastHit h, NavMask & ~(1 << 10), QueryTriggerInteraction.Ignore))
                return h.collider.GetComponentInParent<Target>() == t;
            return true;
        }

        /// <summary>Walk until the target is within `far` m (horizontal, from its collider) with a clear line to it.</summary>
        IEnumerator WalkNear(Target t, float far, string what)
        {
            if (t == null) { rpOk = false; yield break; }
            Vector3 tp = t.AimPoint;
            System.Func<Vector3, bool> goal = p =>
            {
                if (t == null) return true;
                Vector3 cp = ClosestOn(t, p + Vector3.up * 0.5f);
                float d = HDist(cp, p);
                if (d > far || Mathf.Abs(cp.y - p.y) > 4.5f) return false;
                return d < 1.6f || LineHitsTarget(p + Vector3.up * 0.9f, t);
            };
            yield return WalkTo(tp, goal, what);
        }

        // ------------------------------------------------------------------ aiming / tool / E
        void AimStep(Target t, float rate)
        {
            Vector3 dir = t.AimPoint - Camera.transform.position;
            float yaw = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.z) + Vector3.forward * 1e-4f).eulerAngles.y;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            FaceCam(yaw, pitch, Time.deltaTime, rate);
        }

        IEnumerator AimAt(Target t, float seconds)
        {
            float e = 0f;
            while (e < seconds && t != null) { AimStep(t, 300f); e += Time.deltaTime; RpTrack(); yield return null; }
        }

        /// <summary>Hold the tool (mode key + LMB) on t until done() or timeout. Walks closer if the beam does not lock.</summary>
        IEnumerator UseTool(Target t, int mode, System.Func<bool> done, float timeout, string what)
        {
            rpOk = false;
            float t0 = Time.time;
            for (int attempt = 0; attempt < 4 && !rpAbort; attempt++)
            {
                if (t == null) { rpOk = done(); yield break; }
                yield return WalkNear(t, attempt == 0 ? 3.4f : 2.2f, what);
                if (t == null) { rpOk = done(); yield break; }
                if (!rpOk && attempt > 0) break;
                if (!rpOk && HDist(ClosestOn(t, Robot.transform.position), Robot.transform.position) > Tuning.MagnetRange - 1f) break;
                if (Tool.Mode != mode) { Tool.SetMode(mode); yield return WaitPlay(0.15f); }
                yield return AimAt(t, 0.45f);
                DebugFire = true;
                float e = 0f, notLocked = 0f;
                while (t != null && !done() && e < timeout && !rpAbort)
                {
                    if (Mode == State.PowerSave) { DebugFire = false; yield return WaitPowerSave(); break; }
                    AimStep(t, 300f);
                    bool working = Tool.Active == t || (mode == 2 && Tool.Spraying && Tool.Aimed == t);
                    notLocked = working ? 0f : notLocked + Time.deltaTime;
                    if (notLocked > 1.6f) break;
                    e += Time.deltaTime; RpTrack();
                    yield return null;
                }
                DebugFire = false;
                yield return Frame();
                if (t == null || done()) { rpOk = true; break; }
                RpLog($"tool on '{what}' did not lock/finish (attempt {attempt + 1}, aimed={(Tool.Aimed != null ? Tool.Aimed.Label : "none")}); step closer");
            }
            DebugFire = false;
            if (!rpOk) RpNote($"WARN tool use '{what}' failed");
            else RpLog($"tool {MultiTool.ModeNames[mode]} on '{what}' done in {Time.time - t0:F1}s");
            if (t != null) rpLastThing = t.transform;
        }

        /// <summary>Walk into E range and press E on t (the game's own InteractTarget pick).</summary>
        IEnumerator PressE(Target t, string what)
        {
            rpOk = false;
            if (t == null) yield break;
            yield return WalkNear(t, Mathf.Max(1.2f, t.InteractRadius - 0.7f), what);
            if (t == null) yield break;
            yield return AimAt(t, 0.35f);
            float w = 0f;
            while (t != null && InteractTarget != t && w < 1.5f)
            {
                SetMoveWorld(t.AimPoint - Robot.transform.position); w += Time.deltaTime; RpTrack(); yield return null;
            }
            DebugMove = Vector2.zero;
            if (t == null) yield break;
            if (InteractTarget != t) RpNote($"WARN E on '{what}': game's interact target is '{(InteractTarget != null ? InteractTarget.Label : "none")}', pressing on '{t.Label}' anyway");
            t.Interact();
            rpOk = true;
            if (t != null) rpLastThing = t.transform;
            RpLog($"E on '{what}'");
            yield return Frame();
        }

        // ------------------------------------------------------------------ battery
        IEnumerator ChargeIfNeeded(float below, float upTo)
        {
            if (Battery.Fraction >= below) yield break;
            if (Z3Grid(Robot.transform.position) != null)
            {
                ChargePoint cpz = null; float cbd = float.MaxValue;
                foreach (var c in ChargePoint.All)
                    if (c != null && World.InZ3(c.transform.position, 3f)) { float dd = HDist(c.transform.position, Robot.transform.position); if (dd < cbd) { cbd = dd; cpz = c; } }
                if (cpz == null) yield break;
                if (Riding) yield return EnsureMainland();
                RpNote($"battery {Battery.Fraction * 100f:F0}%: to the Zone 3 charge beacon");
                yield return WalkTo(cpz.transform.position, p => cpz.InRange(p), "Zone 3 charge beacon");
                if (!cpz.InRange(Robot.transform.position)) { RpNote("WARN not in the beacon's charge range"); yield break; }
                float wz = 0f;
                while (Battery.Fraction < upTo && wz < 20f) { DebugMove = Vector2.zero; wz += Time.deltaTime; RpTrack(); yield return null; }
                RpLog($"charged to {Battery.Fraction * 100f:F0}% in {wz:F1}s (beacon)");
                yield break;
            }
            if (OnUpper(Robot.transform.position)) yield break;
            var pad = World.BasePad;
            RpNote($"battery {Battery.Fraction * 100f:F0}%: back to the charge pad");
            yield return WalkTo(pad.transform.position, p => pad.InRange(p), "charge pad");
            if (!pad.InRange(Robot.transform.position)) { RpNote("WARN not on the charge pad; skipping the charge wait"); yield break; }
            float w = 0f;
            while (Battery.Fraction < upTo && w < 12f) { DebugMove = Vector2.zero; w += Time.deltaTime; RpTrack(); yield return null; }
            RpLog($"charged to {Battery.Fraction * 100f:F0}% in {w:F1}s");
        }

        // ------------------------------------------------------------------ gathering
        readonly HashSet<ResourceNode> rpBadNodes = new HashSet<ResourceNode>();

        ResourceNode NearestNodeOnLevel(Res r, bool upper)
        {
            ResourceNode best = null; float bd = float.MaxValue;
            Vector3 rp = Robot.transform.position;
            foreach (var t in Target.All)
            {
                if (!(t is ResourceNode n) || n.Type != r || n.Amount <= 0 || n.Infinite || !n.isActiveAndEnabled) continue;
                if (rpBadNodes.Contains(n)) continue;
                Vector3 p = n.transform.position;
                var z3g = Z3Grid(rp);
                if (z3g != null)
                {
                    if (!World.InZ3(p, 1f) || !NodeReachable(z3g, p)) continue;
                    float dz = HDist(p, rp);
                    if (dz < bd) { bd = dz; best = n; }
                    continue;
                }
                if (OnUpper(p) != upper) continue;
                if (!NodeReachable(upper ? navUp : navLow, p)) continue;
                if (!upper && !World.InZ1(p.x, p.z, 1f)) continue;
                if (upper && !World.InZ2(p, 1f) && !World.OnUpperLevel(p)) continue;
                float d = HDist(p, rp);
                if (d < bd) { bd = d; best = n; }
            }
            return best;
        }

        bool NodeReachable(NavGrid g, Vector3 p)
        {
            int cx = Mathf.FloorToInt(p.x - g.MinX), cz = Mathf.FloorToInt(p.z - g.MinZ);
            for (int z = cz - 3; z <= cz + 3; z++)
            for (int x = cx - 3; x <= cx + 3; x++)
            {
                if (!g.In(x, z)) continue;
                int i = g.Idx(x, z);
                if (g.Reach[i] && HDist(g.Center(i), p) < 3.2f && Mathf.Abs(g.H[i] - p.y) < 2.5f) return true;
            }
            return false;
        }

        int BagRoom(Res r) => Bag.SpaceFor(r) - Pending(r) + (CartNear ? Cart.Cargo.SpaceFor(r) : 0);

        /// <summary>Magnet nodes on the current level until `want` is covered (Available), bag permitting.</summary>
        IEnumerator Gather(Dictionary<Res, int> want, string why)
        {
            bool upper = OnUpper(Robot.transform.position);
            int guard = 0;
            while (!rpAbort && guard++ < 60)
            {
                Res pick = Res.Scrap; bool any = false;
                foreach (var kv in want)
                {
                    if (kv.Key == Res.Water) continue;
                    int m = kv.Value - Available(kv.Key) - Pending(kv.Key);
                    if (m <= 0 || BagRoom(kv.Key) <= 0) continue;
                    if (NearestNodeOnLevel(kv.Key, upper) == null) continue;
                    pick = kv.Key; any = true; break;
                }
                if (!any) break;
                yield return ChargeIfNeeded(0.22f, 0.95f);
                if (upper && Battery.Fraction < 0.12f) { RpNote("battery low in Zone 2: stop gathering"); break; }
                var node = NearestNodeOnLevel(pick, upper);
                if (node == null) break;
                int before = Available(pick) + Pending(pick);
                int amt0 = node.Amount;
                var nn = node; var pk = pick;
                yield return UseTool(node, 1, () => nn == null || nn.Amount <= 0 || BagRoom(pk) <= 0, 4f + amt0 * 1.6f, ResInfo.Short(pick) + " node x" + amt0);
                if (!rpOk && node != null && node.Amount == amt0) { rpBadNodes.Add(node); RpNote("skipping unreachable " + ResInfo.Short(pick) + " node"); }
                yield return WaitPlay(0.35f);
                int got = Available(pick) + Pending(pick) - before;
                string k = ResInfo.Short(pick);
                rpGathered[k] = (rpGathered.TryGetValue(k, out int v) ? v : 0) + Mathf.Max(0, got);
            }
            yield return WaitPlay(0.5f);   // flying items land
            var sb = new System.Text.StringBuilder();
            foreach (var kv in want) sb.Append(ResInfo.Short(kv.Key)).Append(' ').Append(Available(kv.Key)).Append('/').Append(kv.Value).Append("  ");
            RpLog($"gather for {why}: {sb}(bag {Bag.TotalItems}/{Bag.Capacity})");
        }

        static Dictionary<Res, int> Want(params Cost[] costs)
        {
            var d = new Dictionary<Res, int>();
            foreach (var c in costs) d[c.Type] = (d.TryGetValue(c.Type, out int v) ? v : 0) + c.Amount;
            return d;
        }

        /// <summary>Everything the rest of the required path still costs from Zone 2 on (planning), in total.</summary>
        Dictionary<Res, int> RemainingNeedsZ2()
        {
            var d = new Dictionary<Res, int>();
            void Add(Res r, int n) { if (n > 0) d[r] = (d.TryGetValue(r, out int v) ? v : 0) + n; }
            if (!Progress.FuseMid) { Add(Res.Scrap, 2); Add(Res.Glass, 1); }
            if (!Progress.FuseBack) { Add(Res.Scrap, 2); Add(Res.Glass, 1); }
            if (!Progress.Crafted.Contains("processor")) { Add(Res.Scrap, 6); Add(Res.Glass, 3); Add(Res.Copper, 2); }
            int platesNeed = (!Progress.SkylightRepaired ? 4 : 0) + (!Progress.Crafted.Contains("boat") ? 4 : 0);
            int motorsNeed = (!Progress.SkylightRepaired ? 2 : 0) + (!Progress.Crafted.Contains("boat") ? 2 : 0);
            int pl = Mathf.Max(0, platesNeed - Available(Res.AlloyPlate)), mo = Mathf.Max(0, motorsNeed - Available(Res.PrecisionMotor));
            Add(Res.Scrap, pl * 3 + mo * 2); Add(Res.Copper, mo * 2);
            if (!Progress.SkylightRepaired) Add(Res.Glass, 6);
            if (!Progress.Crafted.Contains("boat")) Add(Res.Glass, 4);
            return d;
        }

        bool CanAfford(Cost[] c) => Missing(c).Count == 0;

        // ------------------------------------------------------------------ crafting
        IEnumerator CraftAtPrinter(string id)
        {
            var r = RecipeBook.Get(id);
            rpOk = false;
            yield return PressE(Printer.I, "printer");
            yield return WaitPlay(1.4f);   // read the panel, click the recipe
            float pt0 = Time.time;
            TryCraft(r);
            if (!Printer.I.Busy) { RpNote($"WARN craft '{id}' did not start (missing {Crafting.MissingText(Missing(r.Costs))})"); Hud.OpenPanel(false); rpOk = false; yield break; }
            RpLog($"printer: '{r.Name}' printing ({r.PrintTime:F1}s)");
            while (Printer.I.Busy) { DebugMove = Vector2.zero; RpTrack(); yield return null; }
            yield return Frame();
            rpOk = true;
            rpLastThing = Printer.I.transform;
            RpLog($"printer: '{r.Name}' done after {Time.time - pt0:F1}s");
        }

        IEnumerator CraftAtProcessor(string id)
        {
            var r = RecipeBook.Get(id);
            rpOk = false;
            yield return PressE(Processor.I, "parts processor");
            yield return WaitPlay(1.0f);
            TryCraft(r);
            if (!Processor.I.Busy) { RpNote($"WARN part '{id}' did not start (missing {Crafting.MissingText(Missing(r.Costs))})"); Hud.OpenPanel(false); rpOk = false; yield break; }
            while (Processor.I.Busy) { DebugMove = Vector2.zero; RpTrack(); yield return null; }
            yield return Frame();
            rpOk = true;
            rpLastThing = Processor.I.transform;
            RpLog($"processor: '{r.Name}' made (plates {Available(Res.AlloyPlate)}, motors {Available(Res.PrecisionMotor)})");
        }

        /// <summary>Placement ghost: look down at flat ground, turn until valid, click (same callback as LMB).</summary>
        IEnumerator PlaceCurrent()
        {
            rpOk = false;
            if (placement == null) yield break;
            float w = 0f; float baseYaw = Cam.Yaw; int k = 0;
            while (placement != null && w < 14f)
            {
                float yaw = baseYaw + (k % 2 == 0 ? 1 : -1) * 35f * ((k + 1) / 2);
                float t = 0f;
                while (t < 0.45f) { DebugMove = Vector2.zero; FaceCam(yaw, 24f, Time.deltaTime, 200f); t += Time.deltaTime; w += Time.deltaTime; RpTrack(); yield return null; }
                if (placement != null && placement.Valid)
                {
                    var r = placement.Recipe; Vector3 pt = placement.Point;
                    Destroy(placement.gameObject);
                    placement = null;
                    PlaceMachine(r.Id, pt);
                    Progress.Crafted.Add(r.Id);
                    RpLog($"placed '{r.Name}' at ({pt.x:F1},{pt.y:F1},{pt.z:F1})");
                    rpOk = true;
                    yield return Frame();
                    yield break;
                }
                k++;
                if (k == 8)
                {
                    Vector3 step = Quaternion.Euler(0, baseYaw + 180f, 0) * Vector3.forward; float tt = 0f;
                    while (tt < 0.8f) { SetMoveWorld(step); tt += Time.deltaTime; RpTrack(); yield return null; }
                    DebugMove = Vector2.zero;
                }
            }
            RpNote("WARN placement found no valid spot");
        }

        // ------------------------------------------------------------------ vehicles
        IEnumerator Mount(CartVehicle c)
        {
            if (Riding) yield break;
            yield return PressE(c, c.IsBoat ? "boat" : "cart");
            yield return WaitPlay(0.3f);
            if (!Riding) RpNote("WARN mount failed");
        }

        IEnumerator Dismount()
        {
            if (!Riding) yield break;
            DebugMove = Vector2.zero;
            yield return WaitPlay(0.4f);
            var v = Ridden;
            v.Interact();   // E
            yield return WaitPlay(0.3f);
            if (Riding) { RpNote("WARN dismount refused; forcing"); ToggleRide(v, true); }
        }

        void SteerTo(CartVehicle c, Vector3 wp, float slowNear)
        {
            Vector3 cp = c.transform.position;
            Vector3 to = wp - cp; to.y = 0;
            float want = Quaternion.LookRotation(to + Vector3.forward * 1e-4f).eulerAngles.y;
            float err = Mathf.DeltaAngle(c.transform.eulerAngles.y, want);
            float fwd = Mathf.Abs(err) > 70f ? 0.35f : Mathf.Abs(err) > 35f ? 0.6f : 1f;
            fwd = Mathf.Min(fwd, slowNear);
            DebugMove = new Vector2(Mathf.Clamp(err / 25f, -1f, 1f), fwd);
            Cam.Yaw = Mathf.MoveTowardsAngle(Cam.Yaw, c.transform.eulerAngles.y, 160f * Time.deltaTime);
            Cam.Pitch = Mathf.MoveTowards(Cam.Pitch, 14f, 60f * Time.deltaTime);
        }

        /// <summary>Drive the ridden cart along a lower-grid path (steering like a player: W + A/D).</summary>
        IEnumerator DriveTo(Vector3 aim, float arrive, string what)
        {
            rpOk = false;
            var c = Ridden; if (c == null) yield break;
            float t0 = Time.time, r0 = rpRidden;
            List<Vector3> path = null;
            for (int clr = 3; clr >= 1 && path == null; clr--)
                path = FindPath(navLow, c.transform.position, aim, p => HDist(p, aim) < arrive, clr);
            if (path == null) { RpNote($"WARN no cart path to '{what}'"); yield break; }
            int wi = 0; float lastCheck = Time.time; Vector3 lastP = c.transform.position; int stuck = 0;
            while (!rpAbort && Time.time - t0 < 90f)
            {
                Vector3 cp = c.transform.position;
                if (HDist(cp, aim) < arrive) { rpOk = true; break; }
                for (int k = Mathf.Min(path.Count - 1, wi + 8); k > wi; k--)
                    if (GridLineClear(navLow, cp, path[k], 2)) { wi = k; break; }
                if (HDist(path[wi], cp) < 1.8f && wi < path.Count - 1) wi++;
                SteerTo(c, path[wi], HDist(cp, aim) < arrive + 3f ? 0.5f : 1f);
                RpTrack();
                yield return null;
                if (Time.time - lastCheck > 1.5f)
                {
                    float moved = HDist(c.transform.position, lastP);
                    lastCheck = Time.time; lastP = c.transform.position;
                    if (moved < 0.8f)
                    {
                        stuck++; rpStuckEvents++;
                        RpLog($"cart stuck on the way to '{what}'; reverse + turn");
                        float tt = 0f;
                        while (tt < 1.0f) { DebugMove = new Vector2(stuck % 2 == 0 ? 1f : -1f, -1f); tt += Time.deltaTime; RpTrack(); yield return null; }
                        if (stuck >= 6)
                        {
                            rpExcluded += 9f;
                            Vector3 tgt = path[Mathf.Min(path.Count - 1, wi + 4)];
                            float dd = HDist(tgt, c.transform.position);
                            rpTeleports++; rpEstWalkForTeleports += dd / Tuning.CartSpeed;
                            RpNote($"TELEPORT cart (stuck) {dd:F1} m toward '{what}'");
                            c.SnapTo(tgt + Vector3.up * 0.4f, c.transform.eulerAngles.y);
                            stuck = 0;
                        }
                    }
                }
            }
            DebugMove = Vector2.zero;
            RpLog($"drive '{what}': {(rpOk ? "arrived" : "FAILED")} in {Time.time - t0:F1}s, {rpRidden - r0:F1} m");
        }

        IEnumerator GoUp()
        {
            rpRampTrips++;
            RpNote($"ramp trip {rpRampTrips}: up to Zone 2 by cart");
            yield return ChargeIfNeeded(0.85f, 0.97f);
            if (Cart == null) { rpAbort = true; rpAbortWhy = "no cart"; yield break; }
            if (OnUpper(Cart.transform.position))
            {
                RampSign sign = null;
                foreach (var t in Target.All) if (t is RampSign s) sign = s;
                yield return PressE(sign, "ramp sign (call the cart)");
                yield return WaitPlay(0.6f);
                if (OnUpper(Cart.transform.position)) RpNote("WARN cart recall did not bring the cart down");
            }
            yield return Mount(Cart);
            if (!Riding) { rpAbort = true; rpAbortWhy = "could not mount cart"; yield break; }
            Vector3 foot = World.RampWorld(-8f, 0f);
            yield return DriveTo(foot, 3.5f, "ramp foot");
            float t0 = Time.time;
            bool midShot = false;
            while (!rpAbort && Time.time - t0 < 40f)
            {
                var c = Ridden; if (c == null) break;
                Vector3 cp = c.transform.position;
                var l = World.RampLocal(cp.x, cp.z);
                if (l.x > World.PlatEnd + 3f || World.InZ2(cp, -2f)) break;
                SteerTo(c, World.RampWorld(Mathf.Max(l.x, -6f) + 6f, 0f), 1f);
                if (!midShot && l.x > World.RampLen * 0.55f && rpRampTrips == 1) { midShot = true; QueueShot("rep_z1_ramp_ride", 0, 0f, null); }
                RpTrack();
                yield return null;
            }
            DebugMove = Vector2.zero;
            var cc = Ridden;
            if (cc != null && !(World.InZ2(cc.transform.position, -2f) || World.RampLocal(cc.transform.position.x, cc.transform.position.z).x > World.PlatEnd + 3f))
            {
                rpExcluded += Time.time - t0;
                RpNote("WARN cart did not make it up the ramp in 40 s; snapping cart to the platform (time excluded, est 6 s added)");
                rpTeleports++; rpEstWalkForTeleports += 6f;
                cc.SnapTo(World.RampWorld(World.PlatEnd + 3.5f, 0f, World.RampH + 0.6f), World.RampYaw);
            }
            yield return WaitPlay(0.4f);
            yield return Dismount();
            RpLog($"up the ramp: {Time.time - t0:F1}s from the foot; inZ2={World.InZ2(Robot.transform.position)} enteredZ2={Progress.EnteredZone2}");
        }

        IEnumerator GoDown()
        {
            RpNote("down the gravel ramp on foot");
            Vector3 top = World.RampWorld(World.RampLen + 2.5f, 0f, World.RampH);
            yield return WalkTo(top, p => HDist(p, top) < 2.2f, "ramp top");
            Vector3 foot = World.RampWorld(-4f, 0f);
            float t0 = Time.time;
            while (!rpAbort && Time.time - t0 < 25f)
            {
                yield return WaitPowerSave();
                Vector3 rp = Robot.transform.position;
                if (HDist(rp, foot) < 1.5f || (rp.y < 0.8f && World.RampLocal(rp.x, rp.z).x < -1f)) break;
                Vector3 dir = foot - rp; dir.y = 0;
                FaceCam(Quaternion.LookRotation(dir + Vector3.forward * 1e-4f).eulerAngles.y, 14f, Time.deltaTime, 200f);
                SetMoveWorld(dir);
                RpTrack();
                yield return null;
            }
            DebugMove = Vector2.zero;
            if (OnUpper(Robot.transform.position)) { rpExcluded += Time.time - t0; RpTeleport(World.GroundPoint(foot.x, foot.z), "could not walk down the ramp"); }
            RpLog($"down the ramp in {Time.time - t0:F1}s");
        }

        IEnumerator GoBaseUnload()
        {
            rpBaseTrips++;
            var pad = World.BasePad.transform.position;
            yield return WalkTo(pad, p => HDist(p, pad) < Tuning.UnloadRadius - 1.5f, "base (unload)");
            yield return WaitPlay(0.3f);
        }

        // ------------------------------------------------------------------ shots
        void QueueShot(string name, int kind, float delay, Transform thing)
        {
            rpQueue.Add(new RpShotReq { Name = name, Kind = kind, Due = Time.time + delay, Thing = thing });
        }

        IEnumerator RpShot(string name)
        {
            rpShotN++;
            string n = $"{rpShotN:D2}_{name}";
            yield return Shot(rpDir, n);
            RpLog("shot " + n + ".png");
        }

        /// <summary>Take due queued shots with game time frozen (timeScale 0), so screenshots cost no play time.</summary>
        IEnumerator FlushShots(bool closeAllowed)
        {
            if (rpFreeze) yield break;
            for (int i = 0; i < rpQueue.Count; i++)
            {
                var q = rpQueue[i];
                if (q.Due > Time.time) continue;
                if (q.Kind == 1 && !closeAllowed) continue;
                rpQueue.RemoveAt(i); i--;
                rpFreeze = true;
                Time.timeScale = 0f;
                bool firing = DebugFire; Vector2 mv = DebugMove;
                if (q.Kind == 0) yield return RpShot(q.Name);
                else if (q.Thing != null)
                {
                    Vector3 c = q.Thing.position + Vector3.up * 1.2f;
                    Vector3 from = Robot.transform.position - c; from.y = 0;
                    if (from.sqrMagnitude < 0.5f) from = -Camera.transform.forward;
                    from.y = 0; from = from.normalized;
                    float r = 4.5f;
                    if (q.Thing.GetComponent<CartVehicle>() != null || q.Thing.GetComponent<Processor>() != null) r = 6f;
                    Vector3 pos = c + Quaternion.Euler(0, 35f, 0) * from * r + Vector3.up * 2.2f;
                    Hud.SetHudVisible(false);
                    PoseCam(pos, c);
                    yield return RpShot(q.Name);
                    Hud.SetHudVisible(true);
                    Cam.enabled = true; posed = false;
                }
                Time.timeScale = 1f;
                DebugFire = firing; DebugMove = mv;
                rpFreeze = false;
            }
        }

        IEnumerator PosedShot(string name, Vector3 pos, Vector3 look)
        {
            while (rpFreeze) yield return null;
            Time.timeScale = 0f;
            rpFreeze = true;
            Hud.SetHudVisible(false);
            PoseCam(pos, look);
            yield return RpShot(name);
            Hud.SetHudVisible(true);
            Cam.enabled = true; posed = false;
            Time.timeScale = 1f;
            rpFreeze = false;
        }

        static string StepThingName(Progress.Step s)
        {
            switch (s)
            {
                case Progress.Step.CollectScrap: return "scrap";
                case Progress.Step.RepairPrinter: return "printer";
                case Progress.Step.GetWater: return "puddle";
                case Progress.Step.CraftSprinkler: return "sprinkler";
                case Progress.Step.TendPot: return "pot";
                case Progress.Step.FindMirror: return "mirror";
                case Progress.Step.FixReflector: return "reflector";
                case Progress.Step.WakePot: return "pot_bloom";
                case Progress.Step.RestoreFountain: return "fountain_valve";
                case Progress.Step.CraftCart: return "cart";
                case Progress.Step.ClimbSlope: return "ramp";
                case Progress.Step.LightSections: return "fuse";
                case Progress.Step.CollectCopper: return "copper";
                case Progress.Step.BuildProcessor: return "processor";
                case Progress.Step.MakeParts: return "parts";
                case Progress.Step.RepairSkylight: return "skylight";
                case Progress.Step.CraftBoat: return "boat";
                case Progress.Step.EnterZone3: return "z3_door";
                default: return s.ToString();
            }
        }

        /// <summary>Watches the objective step (the HUD's own lastStep) every frame; logs + queues shots on change.</summary>
        IEnumerator RpMonitor()
        {
            Progress.Step seen = (Progress.Step)(-1);
            while (!rpDone)
            {
                if (!rpFreeze && rpStopT < 0f && lastStep != seen && (int)lastStep >= 0)
                {
                    var prev = seen;
                    seen = lastStep;
                    if (rpRows.Count > 0) { rpRows[rpRows.Count - 1].End = RpNow; rpRows[rpRows.Count - 1].WalkEnd = rpWalked; }
                    rpRows.Add(new RpStepRow { Step = seen.ToString(), Start = RpNow, WalkStart = rpWalked });
                    rpFallbacks = 0;
                    RpLog($"=== STEP -> {seen}  (objective '{LastObjective}')  walked {rpWalked:F0} m, rode {rpRidden:F0} m, battery {Battery.Fraction * 100f:F0}%");
                    if ((int)prev >= 0)
                    {
                        QueueShot($"{prev}_done_play", 0, 0f, null);
                        if (rpLastThing != null) QueueShot($"{prev}_done_close_{StepThingName(prev)}", 1, 0f, rpLastThing);
                    }
                    else QueueShot($"{seen}_start_play", 0, 0f, null);
                }
                if (!rpFreeze) yield return FlushShots(false);
                if (Time.realtimeSinceStartup - rpReal0 > (rpZ3Mode ? 75f : 50f) * 60f && !rpAbort) { rpAbort = true; rpAbortWhy = "real-time guard"; }
                if (RpNow > (rpZ3Mode ? 140f : 75f) * 60f && !rpAbort) { rpAbort = true; rpAbortWhy = "game-time guard (75 min)"; }
                if (rpBeat > 0f && Time.realtimeSinceStartup - rpBeat > 60f && !rpDone)
                {
                    rpAbort = true; rpAbortWhy = "bot coroutine stopped (no heartbeat 60 s real time)";
                    RpLog("ABORT: " + rpAbortWhy);
                    yield return RpFinish();
                    yield break;
                }
                yield return null;
            }
        }

        void OnRpLog(string msg, string stack, LogType type)
        {
            if (rpErr == null) return;
            if (type == LogType.Exception || type == LogType.Error) rpErr.AppendLine($"[{RpNow:F1}s] {type}: {msg}\n{stack}");
        }

        // ------------------------------------------------------------------ the run
        IEnumerator ReqPlayCaptureRoutine(string dir)
        {
            rpDir = dir;
            System.IO.Directory.CreateDirectory(dir);
            rpLog = new System.Text.StringBuilder(); rpErr = new System.Text.StringBuilder();
            Application.logMessageReceived += OnRpLog;
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            rpReal0 = Time.realtimeSinceStartup;
            rpT0 = Time.time;
            yield return new WaitForSeconds(2.0f);
            Time.captureFramerate = 30;   // fixed 1/30 s frames: game time = what a player would live through
            StartPlay();                  // "press any key" on the title
            Hud.SetHudVisible(true);
            yield return null;
            navLow = BuildGrid(false);
            navUp = BuildGrid(true);
            yield return null;
            rpT0 = Time.time;
            rpReal0 = Time.realtimeSinceStartup;
            rpBeat = Time.realtimeSinceStartup;
            RpLog("play started (title -> play). captureFramerate 30, WalkSpeed " + Tuning.WalkSpeed + ", CartSpeed " + Tuning.CartSpeed);
            RpLog("census at start:\n" + NodeCensus());
            StartCoroutine(RpMonitor());
            yield return null;

            int loops = 0;
            while (!Progress.EnteredZone3 && !rpAbort && loops++ < 400)
            {
                yield return FlushShots(true);
                yield return WaitPowerSave();
                var step = lastStep;
                switch (step)
                {
                    case Progress.Step.CollectScrap:
                    case Progress.Step.RepairPrinter:
                        yield return Gather(Want(RecipeBook.PrinterRepair), "printer repair");
                        if (Available(Res.Scrap) >= 2) yield return UseTool(Printer.I, 3, () => Progress.PrinterRepaired, 6f, "printer");
                        else yield return GatherFallback(RecipeBook.PrinterRepair, "printer repair");
                        break;

                    case Progress.Step.GetWater:
                    case Progress.Step.CraftSprinkler:
                    {
                        var r = RecipeBook.Get("sprinkler");
                        if (placement != null) { yield return PlaceCurrent(); var sp0 = RpSprinkler(); if (sp0 != null) rpLastThing = sp0.transform; break; }
                        yield return Gather(Want(r.Costs), "sprinkler");
                        if (Tank.Whole < 2) yield return FillWater();
                        if (!CanAfford(r.Costs)) { yield return GatherFallback(r.Costs, "sprinkler"); break; }
                        yield return CraftAtPrinter("sprinkler");
                        if (placement != null) { yield return PlaceCurrent(); var sp = RpSprinkler(); if (sp != null) rpLastThing = sp.transform; }
                        break;
                    }

                    case Progress.Step.TendPot:
                    {
                        var pot = NextPotToTend(false);
                        if (pot == null) { rpAbort = true; rpAbortWhy = "no pot to tend"; break; }
                        var pp = pot;
                        if (pot.Stage == 0)
                        {
                            if (Tank.Amount < 2.4f) yield return FillWater();
                            yield return UseTool(pot, 2, () => pp.Stage >= 1, 6f, (pot.Big ? "big" : "small") + " pot (water)");
                            yield return WaitPlay(0.4f);
                        }
                        else if (pot.Stage == 1)
                        {
                            if (pot.Care == PotCare.Shade) { yield return PressE(pot, "pot (move the shade leaf)"); yield return WaitPlay(1.2f); }
                            else yield return UseTool(pot, 3, () => pp.Stage >= 2, 5f, "pot (" + pot.Care + ")");
                            RpNote($"pot care '{pot.Care}' -> stage {pot.Stage}");
                        }
                        break;
                    }

                    case Progress.Step.FindMirror:
                        if (World.Mirror != null) yield return PressE(World.Mirror, "mirror shard (canyon)");
                        yield return WaitPlay(0.5f);
                        break;

                    case Progress.Step.FixReflector:
                        yield return Gather(Want(World.Reflector.Costs), "reflector");
                        if (!CanAfford(World.Reflector.Costs)) { yield return GatherFallback(World.Reflector.Costs, "reflector"); break; }
                        yield return UseTool(World.Reflector, 3, () => Progress.ReflectorFixed, 6f, "sun reflector");
                        break;

                    case Progress.Step.WakePot:
                    {
                        var pot = NextPotToTend(true);
                        if (pot == null) { rpAbort = true; rpAbortWhy = "no pot ready to wake"; break; }
                        yield return PressE(pot, "pot (wake the flower)");
                        yield return WaitPlay(1.5f);   // seed flies in
                        rpLastThing = pot.transform;
                        if (pot.Stage >= 3) QueueShot("rep_z1_pot_bloom", 1, 0f, pot.transform);
                        break;
                    }

                    case Progress.Step.RestoreFountain:
                    {
                        var costs = RecipeBook.FountainValve;
                        yield return Gather(Want(costs), "fountain valve");
                        if (Tank.Whole < 4) yield return FillWater();
                        if (!CanAfford(costs)) { yield return GatherFallback(costs, "fountain valve"); break; }
                        yield return UseTool(World.Valve, 3, () => Progress.FountainRestored, 8f, "fountain valve");
                        if (Progress.FountainRestored)
                        {
                            rpLastThing = World.Valve.transform;
                            yield return WaitPlay(2.0f);
                            QueueShot("rep_z1_fountain_play", 0, 0f, null);
                            yield return FlushShots(true);
                            Vector3 fp = World.FountainPos;
                            yield return PosedShot("rep_z1_fountain_wide", fp + new Vector3(9f, 6f, 9f), fp + Vector3.up * 1.5f);
                        }
                        break;
                    }

                    case Progress.Step.CraftCart:
                    {
                        var r = RecipeBook.Get("cart");
                        yield return Gather(Want(r.Costs), "cart");
                        if (!CanAfford(r.Costs)) { yield return GatherFallback(r.Costs, "cart"); break; }
                        yield return CraftAtPrinter("cart");
                        if (Cart != null) rpLastThing = Cart.transform;
                        break;
                    }

                    case Progress.Step.ClimbSlope:
                        yield return GoUp();
                        break;

                    default:
                        yield return Zone2Logic(step);
                        break;
                }
                yield return Frame();
            }

            if (Progress.EnteredZone3 && rpZ3Mode)
            {
                RpLog("=== ENTERED ZONE 3 (continuing: water-flow restoration) ===");
                yield return WaitPlay(1.0f);
                yield return Z3FlowLoop();
            }
            else if (Progress.EnteredZone3)
            {
                RpLog("=== ENTERED ZONE 3 ===");
                if (rpRows.Count > 0) { rpRows[rpRows.Count - 1].End = RpNow; rpRows[rpRows.Count - 1].WalkEnd = rpWalked; }
                rpRows.Add(new RpStepRow { Step = "EnteredZone3", Start = RpNow, End = RpNow, WalkStart = rpWalked, WalkEnd = rpWalked, Notes = "stop" });
                rpStopT = RpNow;
                while (rpFreeze) yield return null;
                rpFreeze = true;
                Time.timeScale = 0f;
                yield return RpShot("pond_arrival_play");
                Time.timeScale = 1f; rpFreeze = false;
                yield return WaitPlay(3f);
                yield return RpShot("pond_arrival_play_3s");
                yield return PosedShot("pond_arrival_overview", World.Polar(150f, 66f) + Vector3.up * 18f, World.PondC);
            }
            else RpLog("STOPPED without entering Zone 3: " + (rpAbort ? rpAbortWhy : "loop limit"));
            yield return RpFinish();
        }
        float rpStopT = -1f;

        Sprinkler RpSprinkler()
        {
            var all = World.Machines != null ? World.Machines.GetComponentsInChildren<Sprinkler>() : new Sprinkler[0];
            return all.Length > 0 ? all[all.Length - 1] : null;
        }

        IEnumerator FillWater()
        {
            yield return ChargeIfNeeded(0.2f, 0.9f);
            var pud = World.Puddle;
            float w0 = Tank.Amount;
            yield return UseTool(pud, 1, () => Tank.Full, 8f, "water puddle");
            RpLog($"water {w0:F1} -> {Tank.Amount:F1}");
            rpLastThing = pud.transform;
        }

        int rpFallbacks;

        /// <summary>No node left of a missing type on this level (or bag full): unload or wait for the game's refill heap.</summary>
        IEnumerator GatherFallback(Cost[] costs, string why)
        {
            var miss = Missing(costs);
            bool bagFull = false;
            foreach (var m in miss) if (m.Type != Res.Water && BagRoom(m.Type) <= 0) bagFull = true;
            if (bagFull) { RpNote("bag full: back to base to unload"); yield return GoBaseUnload(); yield break; }
            RpNote($"no reachable nodes for {why} (missing {Crafting.MissingText(miss)}); waiting for a refill heap");
            yield return WaitPlay(4.5f);
            rpFallbacks++;
            if (rpFallbacks > 12) { rpAbort = true; rpAbortWhy = "resources unobtainable for " + why; }
        }

        IEnumerator Zone2Logic(Progress.Step step)
        {
            bool up = OnUpper(Robot.transform.position);
            if (up && Battery.Fraction < 0.2f && step != Progress.Step.EnterZone3)
            {
                RpNote($"battery {Battery.Fraction * 100f:F0}% in Zone 2 (no charger up here): down to the base pad");
                yield return GoDown();
                yield return GoBaseUnload();
                yield return ChargeIfNeeded(0.9f, 0.97f);
                yield break;
            }
            if (step == Progress.Step.LightSections)
            {
                if (!up) { yield return GoUp(); yield break; }
                var fb = !Progress.FuseMid ? World.FuseMidBox : World.FuseBackBox;
                if (!CanAfford(fb.Costs)) yield return Gather(Want(fb.Costs), "fuse box");
                if (!CanAfford(fb.Costs) && Battery.Fraction < 0.2f) yield break;   // next pass goes down to charge
                if (!CanAfford(fb.Costs)) { yield return GatherFallback(fb.Costs, "fuse box"); yield break; }
                var f = fb;
                bool mid = f == World.FuseMidBox;
                yield return UseTool(fb, 3, () => f.Done, 6f, mid ? "middle fuse box" : "back fuse box");
                if (f.Done) { yield return WaitPlay(1.2f); QueueShot(mid ? "rep_z2_fuse_mid" : "rep_z2_fuse_back", 1, 0f, f.transform); }
                yield break;
            }
            if (step == Progress.Step.EnterZone3)
            {
                if (!up) { yield return GoUp(); yield break; }
                yield return ToZone3();
                yield break;
            }
            if (up)
            {
                if (step == Progress.Step.RepairSkylight && CanAfford(World.Skylight.Costs))
                {
                    yield return UseTool(World.Skylight, 3, () => Progress.SkylightRepaired, 9f, "skylight gearbox");
                    if (Progress.SkylightRepaired)
                    {
                        yield return WaitPlay(3.5f);
                        QueueShot("rep_z2_skylight_play", 0, 0f, null);
                        yield return FlushShots(true);
                        yield return PosedShot("rep_z2_skylight_wide", World.Z2(76f, 62f, 9f), World.Z2(104f, 55f, 1f));
                    }
                    yield break;
                }
                // a warehouse visit: collect what the rest of the path still needs (copper first), bag permitting, then go down
                var need = RemainingNeedsZ2();
                var ordered = new Dictionary<Res, int>();
                foreach (var r in new[] { Res.Copper, Res.Glass, Res.Scrap }) if (need.TryGetValue(r, out int v)) ordered[r] = v;
                yield return Gather(ordered, "Zone 2 haul (rest of the required path)");
                if (lastStep == Progress.Step.RepairSkylight && CanAfford(World.Skylight.Costs)) yield break;
                if (lastStep == Progress.Step.EnterZone3 || lastStep == Progress.Step.LightSections) yield break;
                yield return GoDown();
                yield return GoBaseUnload();
                yield break;
            }
            // ---- lower level (base)
            if (step == Progress.Step.CollectCopper) { yield return GoUp(); yield break; }
            if (step == Progress.Step.BuildProcessor)
            {
                var r = RecipeBook.Get("processor");
                if (placement != null) { yield return PlaceCurrent(); if (Processor.I != null) rpLastThing = Processor.I.transform; yield break; }
                if (!CanAfford(r.Costs))
                {
                    yield return Gather(Want(r.Costs), "processor (Zone 1 nodes)");
                    if (!CanAfford(r.Costs)) { yield return GoUp(); yield break; }
                }
                yield return CraftAtPrinter("processor");
                if (placement != null)
                {
                    yield return PlaceCurrent();
                    if (Processor.I != null) { rpLastThing = Processor.I.transform; QueueShot("rep_z2_processor_at_base", 1, 0f, Processor.I.transform); }
                }
                yield break;
            }
            if (step == Progress.Step.MakeParts || step == Progress.Step.CraftBoat || step == Progress.Step.RepairSkylight)
            {
                if (Processor.I == null) { rpAbort = true; rpAbortWhy = "processor missing"; yield break; }
                int platesNeed = (!Progress.SkylightRepaired ? 4 : 0) + (!Progress.Crafted.Contains("boat") ? 4 : 0);
                int motorsNeed = (!Progress.SkylightRepaired ? 2 : 0) + (!Progress.Crafted.Contains("boat") ? 2 : 0);
                var alloy = RecipeBook.Get("alloy"); var motor = RecipeBook.Get("motor");
                int made = 0;
                while (!rpAbort && made < 16)
                {
                    bool wantMotor = Available(Res.PrecisionMotor) < motorsNeed && CanAfford(motor.Costs);
                    bool wantPlate = Available(Res.AlloyPlate) < platesNeed && CanAfford(alloy.Costs);
                    string id = null;
                    // the skylight's own 4 plates / 2 motors first, then the boat's
                    int skyPl = Progress.SkylightRepaired ? 0 : 4, skyMo = Progress.SkylightRepaired ? 0 : 2;
                    if (wantPlate && Available(Res.AlloyPlate) < skyPl) id = "alloy";
                    else if (wantMotor && Available(Res.PrecisionMotor) < skyMo) id = "motor";
                    else if (wantPlate) id = "alloy";
                    else if (wantMotor) id = "motor";
                    if (id == null) break;
                    yield return CraftAtProcessor(id);
                    if (!rpOk) break;
                    made++;
                }
                if (made > 0) RpNote($"made {made} part(s): plates {Available(Res.AlloyPlate)}, motors {Available(Res.PrecisionMotor)}");
                if (lastStep == Progress.Step.CraftBoat)
                {
                    var b = RecipeBook.Get("boat");
                    if (CanAfford(b.Costs))
                    {
                        yield return CraftAtPrinter("boat");
                        if (Boat != null) { rpLastThing = Boat.transform; QueueShot("rep_z2_boat_printed", 1, 0.8f, Boat.transform); }
                        yield break;
                    }
                }
                if (lastStep == Progress.Step.RepairSkylight) { yield return GoUp(); yield break; }
                if (made == 0)
                {
                    var need = RemainingNeedsZ2();
                    var z1 = new Dictionary<Res, int>();
                    foreach (var kv in need) if (kv.Key == Res.Scrap || kv.Key == Res.Glass) z1[kv.Key] = kv.Value;
                    int before = Available(Res.Scrap) + Available(Res.Glass);
                    bool copperShort = need.TryGetValue(Res.Copper, out int cu) && cu > Available(Res.Copper);
                    if (z1.Count > 0 && !copperShort) yield return Gather(z1, "parts (Zone 1 nodes)");
                    if (copperShort || Available(Res.Scrap) + Available(Res.Glass) == before)
                    {
                        if (Bag.TotalItems > 0 && HDist(Robot.transform.position, World.BasePad.transform.position) > 6f) yield return GoBaseUnload();
                        yield return GoUp();
                    }
                }
                yield break;
            }
            RpNote("WARN unhandled step " + step);
            yield return WaitPlay(1f);
        }

        IEnumerator ToZone3()
        {
            Vector3 doorStand = FloorAt(World.Z2(121.5f, 57f));
            yield return WalkTo(doorStand, p => HDist(p, doorStand) < 2.5f || (World.Z3DoorIsOpen && HDist(p, World.Z3Door) < 8f), "Zone 3 door");
            float w = 0f;
            while (!World.Z3DoorIsOpen && w < 6f) { DebugMove = Vector2.zero; w += Time.deltaTime; RpTrack(); yield return null; }
            if (!World.Z3DoorIsOpen) { RpNote($"WARN Z3 door did not open (mayOpen={Progress.Z3DoorMayOpen})"); yield return WaitPlay(2f); rpFallbacks++; if (rpFallbacks > 12) { rpAbort = true; rpAbortWhy = "Z3 door never opened"; } yield break; }
            yield return WaitPlay(1.4f);
            QueueShot("rep_z2_z3_door_open", 0, 0f, null);
            yield return FlushShots(true);
            Vector3[] legs = { World.Z3SlipTop, World.Z3SlipFoot };
            float t0 = Time.time;
            foreach (var leg in legs)
            {
                float lt = 0f, chk = 0f; Vector3 lastP = Robot.transform.position;
                while (!Progress.EnteredZone3 && lt < 25f && !rpAbort)
                {
                    Vector3 rp = Robot.transform.position;
                    if (HDist(rp, leg) < 1.2f) break;
                    Vector3 dir = leg - rp; dir.y = 0;
                    FaceCam(Quaternion.LookRotation(dir + Vector3.forward * 1e-4f).eulerAngles.y, 14f, Time.deltaTime, 200f);
                    SetMoveWorld(dir);
                    lt += Time.deltaTime; chk += Time.deltaTime; RpTrack();
                    yield return null;
                    if (chk > 2f) { chk = 0f; if (HDist(Robot.transform.position, lastP) < 0.5f) { RpNote("stuck on the slipway"); break; } lastP = Robot.transform.position; }
                }
                if (Progress.EnteredZone3) break;
            }
            DebugMove = Vector2.zero;
            if (!Progress.EnteredZone3)
            {
                rpExcluded += Time.time - t0;
                RpTeleport(World.Z3SlipFoot, "slipway walk did not enter Zone 3");
                yield return WaitPlay(0.5f);
            }
        }

        IEnumerator RpFinish()
        {
            if (rpFinished) yield break;
            rpFinished = true;
            rpDone = true;
            DebugMove = Vector2.zero; DebugFire = false;
            float raw = rpStopT >= 0f ? rpStopT : RpNow;
            if (rpRows.Count > 0 && rpRows[rpRows.Count - 1].End <= 0f) { rpRows[rpRows.Count - 1].End = raw; rpRows[rpRows.Count - 1].WalkEnd = rpWalked; }
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(rpZ3Mode ? "MossBot Zone 3 water-flow audit: bot plays the Zone 3 chain until the pond is purified (" + (rpZ3FastStart ? "fast-forward start at the Zone 3 door" : "full required path from the title") + ")"
                : "MossBot -mossreqplay audit: REQUIRED path only, start (title -> play) to entering Zone 3");
            sb.AppendLine($"date {System.DateTime.Now:yyyy-MM-dd HH:mm:ss} (PC local)   unity {Application.unityVersion}");
            sb.AppendLine("Method: robot moved through RobotController with DebugMove (held WASD, camera-relative, WalkSpeed " + Tuning.WalkSpeed + ", never dashing),");
            sb.AppendLine("camera turned like a mouse, tools via DebugFire (held LMB) through the real MultiTool (real hold times, magnet 1 s/unit),");
            sb.AppendLine("E = Target.Interact() on the game's own InteractTarget, crafts = TryCraft (the panel button) with real print times,");
            sb.AppendLine("placement = the same callback as LMB on a valid ghost spot. Paths: A* on a 1 m walk grid (robot capsule/slope/step rules).");
            sb.AppendLine("Time = Time.time with captureFramerate 30 (1/30 s per frame). Screenshots are taken with timeScale 0 (cost no play time).");
            sb.AppendLine("Human pauses: ~0.4 s aiming before each tool use, 1.4 s reading the printer panel, 1.0 s at the processor panel, 1.5 s after waking the pot.");
            sb.AppendLine("Zone 1: follows the HUD objective step by step (gather only what the current step costs, nearest node first).");
            sb.AppendLine("Zone 2: plans ahead (each warehouse visit collects copper, glass, scrap for everything still needed, bag permitting; parts are made");
            sb.AppendLine("for the skylight and the boat when materials allow) to keep ramp trips low. The processor goes at the base (its ghost cannot ride the cart).");
            sb.AppendLine();
            if (rpZ3Mode) { sb.AppendLine(Z3AuditLines()); }
            sb.AppendLine($"RESULT: {(Progress.EnteredZone3 ? "ENTERED ZONE 3" : "DID NOT REACH ZONE 3 (" + (rpAbort ? rpAbortWhy : "loop limit") + ")")}");
            float adj = raw - rpExcluded + rpEstWalkForTeleports;
            sb.AppendLine($"total play time to stop: {raw:F1} s = {raw / 60f:F1} min   (adjusted for teleports: {adj:F1} s = {adj / 60f:F1} min; excluded stuck {rpExcluded:F1} s, added est. {rpEstWalkForTeleports:F1} s)");
            sb.AppendLine($"real time: {Time.realtimeSinceStartup - rpReal0:F0} s");
            sb.AppendLine($"walked {rpWalked:F0} m, rode {rpRidden:F0} m, ramp trips up {rpRampTrips}, base unload trips {rpBaseTrips}, stuck events {rpStuckEvents}, teleports {rpTeleports}, power-saves {rpPowerSaves}, refills spawned {RefillCount}");
            var gsb = new System.Text.StringBuilder();
            foreach (var kv in rpGathered) gsb.Append(kv.Key).Append(' ').Append(kv.Value).Append("  ");
            sb.AppendLine("gathered by magnet: " + gsb);
            sb.AppendLine();
            sb.AppendLine($"{"step",-18} {"start",8} {"end",8} {"dur",7} {"walk m",7}  notes");
            foreach (var r in rpRows)
                sb.AppendLine($"{r.Step,-18} {r.Start,7:F1}s {r.End,7:F1}s {r.End - r.Start,6:F1}s {r.WalkEnd - r.WalkStart,7:F0}  {r.Notes}");
            sb.AppendLine();
            sb.AppendLine("optional things NOT done (state at stop):");
            int potsDone = 0; foreach (var p in World.Pots) if (p.Done) potsDone++;
            sb.AppendLine($"  pots bloomed {Progress.BloomedAny}/{World.Pots.Count} (done flags {potsDone}), compost fixed={Progress.CompostFixed}, hand pump fixed={Progress.PumpFixed}");
            sb.AppendLine($"  crane lowered={Progress.CraneLowered} (CraneDown={World.CraneDown}), workbench opened={Progress.WorkbenchFixed}, shelf moved={Progress.ShelfMoved} (ShelfOpen={World.ShelfOpen}), chain oiled={Progress.ChainOiled}");
            var crafted = new List<string>(Progress.Crafted); crafted.Sort();
            sb.AppendLine("  crafted: " + string.Join(", ", crafted));
            sb.AppendLine($"  Z3: station={Progress.StationFixed} screen={Progress.ScreenFound} clogs={Progress.ClogA}/{Progress.ClogB} seams={Progress.SeamA}/{Progress.SeamB} filter={Progress.FilterFixed} pump={Progress.PumpRestored}");
            sb.AppendLine($"  flags: printer={Progress.PrinterRepaired} sprinkler={Progress.SprinklerPlaced} potCared={Progress.PotCared} mirror={Progress.MirrorFound} reflector={Progress.ReflectorFixed} fountain={Progress.FountainRestored} cart={Progress.CartBuilt} Z2={Progress.EnteredZone2} fuses={Progress.FuseMid}/{Progress.FuseBack} processor={Progress.ProcessorPlaced} skylight={Progress.SkylightRepaired} boat={Progress.Crafted.Contains("boat")} Z3door={Progress.Z3DoorOpen} Z3={Progress.EnteredZone3}");
            sb.AppendLine();
            sb.AppendLine("census at stop:\n" + NodeCensus());
            sb.AppendLine();
            sb.AppendLine("errors/exceptions during run:");
            sb.AppendLine(rpErr.Length > 0 ? rpErr.ToString() : "  none");
            sb.AppendLine();
            sb.AppendLine("---- event log ----");
            sb.Append(rpLog);
            System.IO.File.WriteAllText(System.IO.Path.Combine(rpDir, "audit.txt"), sb.ToString());
            Debug.Log("[MossBot] reqplay capture done");
            Application.logMessageReceived -= OnRpLog;
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
        bool rpFinished;
    }
}
