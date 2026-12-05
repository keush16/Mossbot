using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Zone 3 water-flow playthrough (bot plays with held keys, real tools, real boat):
    ///   -mossreqplayz3 DIR  : the full required path from the title, continuing in Zone 3 until the pond is purified.
    ///   -mossz3flow DIR     : fast-forward to the Zone 3 door (Z1/Z2 flags given), then the same Zone 3 bot.
    ///   -mossz3flowart DIR  : art check: posed before/after shots of every flow segment (states forced, no timing).
    /// </summary>
    public partial class Game
    {
        NavGrid navZ3, navZ3i;
        bool rpZ3Mode, rpZ3FastStart;
        float rpZ3EnterT = -1f, rpZ3EndT = -1f;
        int rpZ3SegSeen;
        readonly List<(int bank, float due)> rpBankShots = new List<(int, float)>();

        bool OnIsland(Vector3 p) => HDist(p, World.PumpIsland) < 6.2f || HDist(p, World.ReedIsland) < 4.4f
            || (navZ3i != null && HDist(p, World.PumpIsland) < 10f && NodeReachable(navZ3i, p));
        bool OnPumpIsland(Vector3 p) => !Riding && (HDist(p, World.PumpIsland) < 6.2f || (navZ3i != null && HDist(p, World.PumpIsland) < 10f && NodeReachable(navZ3i, p)));

        NavGrid Z3Grid(Vector3 p)
        {
            if (navZ3 == null || !World.InZ3(p, 2f) || p.y > 3.5f) return null;
            return OnIsland(p) ? navZ3i : navZ3;
        }

        NavGrid BuildGridZ3(bool islands)
        {
            var g = new NavGrid { Upper = false, MinX = -98f, MinZ = -138f, NX = 172, NZ = 110 };
            int n = g.NX * g.NZ;
            g.H = new float[n]; g.Ok = new bool[n]; g.Reach = new bool[n]; g.Clr = new byte[n]; g.Edge = new sbyte[n * 8];
            for (int iz = 0; iz < g.NZ; iz++)
            for (int ix = 0; ix < g.NX; ix++)
            {
                float x = g.MinX + ix + 0.5f, z = g.MinZ + iz + 0.5f;
                if (!World.InZ3Sector(x, z)) continue;
                int i = g.Idx(ix, iz);
                var hits = Physics.RaycastAll(new Vector3(x, 14f, z), Vector3.down, 30f, NavMask, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var h in hits)
                {
                    if (h.point.y > 3.5f) continue;
                    if (Vector3.Angle(h.normal, Vector3.up) > Tuning.RobotSlopeLimit) break;
                    if (h.collider.GetComponentInParent<Target>() is ResourceNode) continue;
                    Vector3 p = h.point;
                    if (Physics.CheckCapsule(p + Vector3.up * 0.48f, p + Vector3.up * 1.0f, 0.36f, NavMask, QueryTriggerInteraction.Ignore)) break;
                    if (World.IsDeepWater(p.x, p.z) && p.y < World.WaterY) break;
                    g.H[i] = p.y; g.Ok[i] = true;
                    break;
                }
            }
            var seeds = islands ? new[] { World.PumpIsland, World.ReedIsland } : new[] { World.Z3SlipFoot };
            var q = new Queue<int>();
            foreach (var s0 in seeds)
            {
                int si = NearestOk(g, s0, 4f, false);
                if (si < 0) { RpLog("WARN z3 nav seed not found at " + s0); continue; }
                if (!g.Reach[si]) { g.Reach[si] = true; q.Enqueue(si); }
            }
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
            RpLog($"nav grid Zone 3 {(islands ? "islands" : "mainland")}: reachable cells {cnt}");
            return g;
        }

        // ------------------------------------------------------------------ boat
        Vector3 BoatWaypoint(Vector3 from, Vector3 aim)
        {
            foreach (var (c, r) in new[] { (World.PumpIsland, 4.6f + 2.6f), (World.ReedIsland, 3f + 2.4f) })
            {
                if (HDist(aim, c) < r + 1.5f) continue;   // landing at that island
                Vector2 a = new Vector2(from.x, from.z), b = new Vector2(aim.x, aim.z), cc = new Vector2(c.x, c.z);
                Vector2 ab = b - a; float L = ab.magnitude; if (L < 0.01f) continue;
                Vector2 dir = ab / L; float t = Vector2.Dot(cc - a, dir);
                if (t <= 0f || t >= L) continue;
                Vector2 closest = a + dir * t;
                if ((closest - cc).magnitude >= r) continue;
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float side = Vector2.Dot(closest - cc, perp) >= 0f ? 1f : -1f;
                Vector2 wp = cc + perp * side * (r + 1.8f) + dir * 1.5f;
                return new Vector3(wp.x, from.y, wp.y);
            }
            return aim;
        }

        IEnumerator SailTo(Vector3 aim, float arrive, string what)
        {
            rpOk = false;
            var c = Ridden; if (c == null || !c.IsBoat) { RpNote("WARN SailTo without a boat"); yield break; }
            float t0 = Time.time, r0 = rpRidden;
            float lastCheck = Time.time; Vector3 lastP = c.transform.position; int stuck = 0;
            while (!rpAbort && Time.time - t0 < 80f)
            {
                yield return WaitPowerSave();
                Vector3 cp = c.transform.position;
                float d = HDist(cp, aim);
                if (d < arrive) { rpOk = true; break; }
                Vector3 wp = BoatWaypoint(cp, aim);
                SteerTo(c, wp, d < arrive + 3.5f ? 0.45f : 1f);
                RpTrack();
                yield return null;
                if (Time.time - lastCheck > 1.5f)
                {
                    float moved = HDist(c.transform.position, lastP);
                    lastCheck = Time.time; lastP = c.transform.position;
                    if (moved < 0.7f && HDist(c.transform.position, aim) < arrive + 3f) { rpOk = true; RpLog($"boat touched the shore near '{what}'"); break; }
                    if (moved < 0.7f)
                    {
                        stuck++; rpStuckEvents++;
                        RpLog($"boat stuck on the way to '{what}'; reverse + turn");
                        float tt = 0f;
                        while (tt < 1.1f) { DebugMove = new Vector2(stuck % 2 == 0 ? 1f : -1f, -1f); tt += Time.deltaTime; RpTrack(); yield return null; }
                        if (stuck >= 6)
                        {
                            rpExcluded += 9f;
                            Vector3 dirv = aim - c.transform.position; dirv.y = 0f;
                            Vector3 tgt = c.transform.position + dirv.normalized * Mathf.Min(6f, dirv.magnitude * 0.5f);
                            float dd = HDist(tgt, c.transform.position);
                            rpTeleports++; rpEstWalkForTeleports += dd / 8f;
                            RpNote($"TELEPORT boat (stuck) {dd:F1} m toward '{what}'");
                            c.SnapTo(new Vector3(tgt.x, World.BoatFloatY, tgt.z), c.transform.eulerAngles.y);
                            stuck = 0;
                        }
                    }
                }
            }
            DebugMove = Vector2.zero;
            yield return WaitPlay(0.4f);
            RpLog($"sail '{what}': {(rpOk ? "arrived" : "FAILED")} in {Time.time - t0:F1}s, {rpRidden - r0:F1} m");
        }

        /// <summary>Step off the boat onto land (pushes a little further in when the game refuses on open water).</summary>
        IEnumerator BoatDismount(Vector3 land)
        {
            for (int k = 0; k < 4 && Riding; k++)
            {
                DebugMove = Vector2.zero;
                yield return WaitPlay(0.3f);
                Ridden.Interact();
                yield return WaitPlay(0.4f);
                if (!Riding) break;
                RpLog("dismount refused (open water); nudge toward land");
                float tt = 0f;
                while (tt < 1.2f && Riding) { SteerTo(Ridden, land, 0.5f); tt += Time.deltaTime; RpTrack(); yield return null; }
            }
            if (Riding) { RpNote("WARN boat dismount refused 4x; forcing"); ToggleRide(Ridden, true); }
        }

        IEnumerator BoardBoat()
        {
            if (Riding && Ridden == Boat) yield break;
            if (Boat == null) { rpAbort = true; rpAbortWhy = "no boat"; yield break; }
            Vector3 rp = Robot.transform.position;
            if (!OnIsland(rp) && HDist(Boat.transform.position, World.BoatDockSpot) > 5f && HDist(Boat.transform.position, rp) > 7f)
            {
                yield return PressE(World.Dock, "dock post (call the boat)");
                yield return WaitPlay(1.0f);
            }
            yield return Mount(Boat);
            if (!Riding) { rpFallbacks++; if (rpFallbacks > 8) { rpAbort = true; rpAbortWhy = "could not board the boat"; } }
        }

        IEnumerator EnsureIsland()
        {
            if (OnPumpIsland(Robot.transform.position)) yield break;
            for (int attempt = 0; attempt < 3 && !rpAbort; attempt++)
            {
                yield return BoardBoat();
                if (!Riding) yield break;
                Vector3 dir = Quaternion.Euler(0f, attempt * 55f, 0f) * (World.BoatDockSpot - World.PumpIsland);
                dir.y = 0f;
                Vector3 aim = World.PumpIsland + dir.normalized * 3.2f;
                yield return SailTo(aim, 2.2f, "pump island");
                yield return BoatDismount(World.PumpIsland);
                if (OnPumpIsland(Robot.transform.position)) break;
                if (!Riding && navZ3i != null && NodeReachable(navZ3i, Robot.transform.position))
                {
                    Vector3 ip = World.PumpIsland;
                    yield return WalkTo(ip, p => HDist(p, ip) < 4.5f, "up onto the pump island");
                    if (OnPumpIsland(Robot.transform.position)) break;
                }
                RpNote($"landing attempt {attempt + 1} missed the island (at {HDist(Robot.transform.position, World.PumpIsland):F1} m); again");
            }
            RpLog($"on the pump island: {OnPumpIsland(Robot.transform.position)} ({HDist(Robot.transform.position, World.PumpIsland):F1} m from its centre)");
        }

        IEnumerator EnsureMainland()
        {
            Vector3 rp = Robot.transform.position;
            if (!Riding && !OnIsland(rp)) yield break;
            if (!Riding) yield return BoardBoat();
            if (!Riding) yield break;
            yield return SailTo(World.BoatDockSpot, 2.8f, "dock");
            yield return BoatDismount(World.Dock.transform.position);
        }

        // ------------------------------------------------------------------ zone links
        IEnumerator LeaveZ3()
        {
            yield return EnsureMainland();
            RpNote("leave Zone 3 up the slipway");
            Vector3 foot = World.Z3SlipFoot;
            yield return WalkTo(foot, p => HDist(p, foot) < 2.2f, "slipway foot");
            Vector3 doorStand = FloorAt(World.Z2(121.5f, 57f));
            Vector3[] legs = { World.Z3SlipTop, doorStand };
            float t0 = Time.time;
            foreach (var leg in legs)
            {
                float lt = 0f, chk = 0f; Vector3 lastP = Robot.transform.position;
                while (lt < 25f && !rpAbort)
                {
                    Vector3 rp = Robot.transform.position;
                    if (HDist(rp, leg) < 1.4f) break;
                    Vector3 dir = leg - rp; dir.y = 0;
                    FaceCam(Quaternion.LookRotation(dir + Vector3.forward * 1e-4f).eulerAngles.y, 14f, Time.deltaTime, 200f);
                    SetMoveWorld(dir);
                    lt += Time.deltaTime; chk += Time.deltaTime; RpTrack();
                    yield return null;
                    if (chk > 2f) { chk = 0f; if (HDist(Robot.transform.position, lastP) < 0.5f) { RpNote("stuck on the slipway (up)"); break; } lastP = Robot.transform.position; }
                }
            }
            DebugMove = Vector2.zero;
            if (!OnUpper(Robot.transform.position)) { rpExcluded += Time.time - t0; RpTeleport(doorStand, "slipway walk up failed"); yield return WaitPlay(0.4f); }
        }

        IEnumerator BackToZ3()
        {
            Vector3 doorStand = FloorAt(World.Z2(121.5f, 57f));
            yield return WalkTo(doorStand, p => HDist(p, doorStand) < 2.5f || (World.Z3DoorIsOpen && HDist(p, World.Z3Door) < 8f), "Zone 3 door");
            float w = 0f;
            while (!World.Z3DoorIsOpen && w < 6f) { DebugMove = Vector2.zero; w += Time.deltaTime; RpTrack(); yield return null; }
            Vector3[] legs = { World.Z3SlipTop, World.Z3SlipFoot };
            float t0 = Time.time;
            foreach (var leg in legs)
            {
                float lt = 0f, chk = 0f; Vector3 lastP = Robot.transform.position;
                while (lt < 25f && !rpAbort)
                {
                    Vector3 rp = Robot.transform.position;
                    if (HDist(rp, leg) < 1.2f) break;
                    Vector3 dir = leg - rp; dir.y = 0;
                    FaceCam(Quaternion.LookRotation(dir + Vector3.forward * 1e-4f).eulerAngles.y, 14f, Time.deltaTime, 200f);
                    SetMoveWorld(dir);
                    lt += Time.deltaTime; chk += Time.deltaTime; RpTrack();
                    yield return null;
                    if (chk > 2f) { chk = 0f; if (HDist(Robot.transform.position, lastP) < 0.5f) { RpNote("stuck on the slipway (down)"); break; } lastP = Robot.transform.position; }
                }
            }
            DebugMove = Vector2.zero;
            if (!World.InZ3(Robot.transform.position, 0f)) { rpExcluded += Time.time - t0; RpTeleport(World.Z3SlipFoot, "slipway walk down failed"); yield return WaitPlay(0.4f); }
        }

        // ------------------------------------------------------------------ planning
        int Z3PlatesNeed() => Mathf.Max(0, (!Progress.Crafted.Contains("winch") ? 2 : 0) + (!Progress.PumpRestored ? 5 : 0) - Available(Res.AlloyPlate));
        int Z3MotorsNeed() => Mathf.Max(0, (!Progress.Crafted.Contains("winch") ? 1 : 0) + (!Progress.PumpRestored ? 3 : 0) - Available(Res.PrecisionMotor));
        bool Z3BioNeed => !Progress.PumpRestored && Available(Res.BioCell) < 1;

        Dictionary<Res, int> Z3TripWant()
        {
            var d = new Dictionary<Res, int>();
            void Add(Res r, int n) { if (n > 0) d[r] = (d.TryGetValue(r, out int v) ? v : 0) + n; }
            int fScrap = 0, fGlass = 0;
            if (!Progress.FilterFixed && World.Filter != null) foreach (var c in World.Filter.Costs) { if (c.Type == Res.Scrap) fScrap += c.Amount; if (c.Type == Res.Glass) fGlass += c.Amount; }
            int pl = Z3PlatesNeed(), mo = Z3MotorsNeed();
            int glass = fGlass + (Z3BioNeed && Available(Res.Amber) >= 2 ? 2 : 0);
            Add(Res.Glass, glass);
            Add(Res.Copper, mo * 2);
            Add(Res.Scrap, pl * 3 + mo * 2 + fScrap);
            if (Z3BioNeed && Available(Res.Amber) >= 2 && glass < 2) Add(Res.Glass, 2 - glass);
            return d;
        }

        IEnumerator Z3MakeParts()
        {
            if (Processor.I == null) { rpAbort = true; rpAbortWhy = "processor missing"; yield break; }
            var alloy = RecipeBook.Get("alloy"); var motor = RecipeBook.Get("motor"); var bio = RecipeBook.Get("biocell");
            int keepScrap = 0;
            if (!Progress.FilterFixed && World.Filter != null) foreach (var c in World.Filter.Costs) if (c.Type == Res.Scrap) keepScrap += c.Amount;
            int made = 0;
            while (!rpAbort && made < 20)
            {
                bool winchLeft = !Progress.Crafted.Contains("winch");
                if (winchLeft && Available(Res.AlloyPlate) >= 2 && Available(Res.PrecisionMotor) >= 1)
                {
                    yield return CraftAtPrinter("winch");
                    if (rpOk) { RpNote("winch printed (boat arm)"); continue; }
                    break;
                }
                string id = null;
                bool scrapOk3 = Available(Res.Scrap) - 3 >= keepScrap, scrapOk2 = Available(Res.Scrap) - 2 >= keepScrap;
                int plNeed = Z3PlatesNeed(), moNeed = Z3MotorsNeed();
                if (winchLeft && Available(Res.PrecisionMotor) < 1 && CanAfford(motor.Costs) && scrapOk2) id = "motor";
                else if (winchLeft && Available(Res.AlloyPlate) < 2 && CanAfford(alloy.Costs) && scrapOk3) id = "alloy";
                else if (Z3BioNeed && CanAfford(bio.Costs)) id = "biocell";
                else if (moNeed > 0 && CanAfford(motor.Costs) && scrapOk2) id = "motor";
                else if (plNeed > 0 && CanAfford(alloy.Costs) && scrapOk3) id = "alloy";
                if (id == null) break;
                yield return CraftAtProcessor(id);
                if (!rpOk) break;
                made++;
            }
            RpNote($"base: made {made} part(s): plates {Available(Res.AlloyPlate)}, motors {Available(Res.PrecisionMotor)}, biocell {Available(Res.BioCell)}, winch {Progress.Crafted.Contains("winch")}");
        }

        /// <summary>One trip: gather in Zone 3 (and Zone 2 on the way), go to the base, make parts, come back.</summary>
        IEnumerator Z3BaseTrip(string why)
        {
            rpZ3Trips++;
            RpNote($"base trip {rpZ3Trips} for {why}");
            var want = Z3TripWant();
            yield return EnsureMainland();
            yield return Gather(want, "Zone 3 haul (" + why + ")");
            yield return LeaveZ3();
            want = Z3TripWant();
            var still = new Dictionary<Res, int>();
            foreach (var kv in want) if (kv.Value > Available(kv.Key)) still[kv.Key] = kv.Value;
            if (still.Count > 0) yield return Gather(still, "Zone 2 haul (" + why + ")");
            yield return GoDown();
            yield return GoBaseUnload();
            yield return Z3MakeParts();
            want = Z3TripWant();
            bool missing = false;
            foreach (var kv in want) if (kv.Key != Res.Glass && kv.Value > Available(kv.Key)) missing = true;
            if (missing && (Z3PlatesNeed() > 0 || Z3MotorsNeed() > 0 || !Progress.Crafted.Contains("winch")))
            {
                var z1 = new Dictionary<Res, int>();
                foreach (var kv in want) if (kv.Key == Res.Scrap || kv.Key == Res.Glass) z1[kv.Key] = kv.Value;
                if (z1.Count > 0) { yield return Gather(z1, "Zone 1 top-up"); yield return Z3MakeParts(); }
            }
            yield return ChargeIfNeeded(0.85f, 0.97f);
            yield return GoUp();
            yield return BackToZ3();
        }
        int rpZ3Trips;

        // ------------------------------------------------------------------ dredging
        PondDeposit NextDredge()
        {
            int cuNeed = Mathf.Max(0, Z3MotorsNeed() * 2 - Available(Res.Copper));
            int amNeed = Z3BioNeed ? Mathf.Max(0, 2 - Available(Res.Amber)) : 0;
            Vector3 bp = Boat != null ? Boat.transform.position : Robot.transform.position;
            PondDeposit best = null; float bd = float.MaxValue;
            foreach (var d in World.Deposits)
            {
                if (d == null || d.Empty) continue;
                bool want = d.IsScreen ? !Progress.ScreenFound : d.Type == Res.Amber ? amNeed > 0 : d.Type == Res.Copper ? cuNeed > 0 : false;
                if (!want) continue;
                float dist = HDist(d.transform.position, bp) - (d.IsScreen ? 30f : 0f);
                if (dist < bd) { bd = dist; best = d; }
            }
            return best;
        }

        IEnumerator Z3BoatDredge()
        {
            yield return BoardBoat();
            if (!Riding) yield break;
            int guard = 0;
            while (!rpAbort && guard++ < 14)
            {
                var d = NextDredge();
                if (d == null) break;
                yield return SailTo(d.transform.position, 3.0f, d.IsScreen ? "round buoy (screen)" : ResInfo.Short(d.Type) + " buoy");
                float w = 0f;
                while (!BoatCanReach(d) && w < 4f) { SteerTo(Boat, d.transform.position, 0.35f); w += Time.deltaTime; RpTrack(); yield return null; }
                DebugMove = Vector2.zero;
                int grabs = 0;
                while (!rpAbort && d != null && !d.Empty && grabs < 6)
                {
                    if (!d.IsScreen && NextDredge() != d && !(d.Type == Res.Amber && Z3BioNeed && Available(Res.Amber) < 2) && !(d.Type == Res.Copper && Z3MotorsNeed() * 2 > Available(Res.Copper))) break;
                    yield return WaitPlay(0.25f);   // read the prompt
                    if (InteractTarget != d) RpNote($"WARN dredge: interact target is '{(InteractTarget != null ? InteractTarget.Label : "none")}'");
                    d.Interact();
                    yield return Frame();
                    while (Dredging) { DebugMove = Vector2.zero; RpTrack(); yield return null; }
                    yield return WaitPlay(0.3f);
                    grabs++;
                    if (d.IsScreen) break;
                }
                RpLog($"dredged x{grabs}: screen={Progress.ScreenFound} amber={Available(Res.Amber)} copper={Available(Res.Copper)} bag {Bag.TotalItems}/{Bag.Capacity}");
                rpLastThing = d != null ? d.transform : Boat.transform;
            }
        }

        // ------------------------------------------------------------------ the Zone 3 bot
        IEnumerator WaitUntilPlay(System.Func<bool> c, float max) { float t = 0f; while (!c() && t < max) { DebugMove = Vector2.zero; t += Time.deltaTime; RpTrack(); yield return null; } }

        IEnumerator Z3Logic(Progress.Step step)
        {
            switch (step)
            {
                case Progress.Step.FixStation:
                {
                    yield return EnsureMainland();
                    var s = World.Station;
                    yield return Gather(Want(s.Costs), "station");
                    if (!CanAfford(s.Costs)) { yield return GatherFallback(s.Costs, "station"); break; }
                    yield return UseTool(s, 3, () => Progress.StationFixed, 10f, "Zone 3 station");
                    break;
                }
                case Progress.Step.ClearDrain:
                    yield return EnsureMainland();
                    yield return ChargeIfNeeded(0.25f, 0.95f);
                    yield return UseTool(World.DrainCover, 1, () => Progress.DrainCleared, 10f, "drain cover (magnet)");
                    yield return WaitPlay(0.8f);
                    break;
                case Progress.Step.PatchHose:
                {
                    yield return EnsureMainland();
                    var c = RecipeBook.HosePatch;
                    yield return Gather(Want(c), "hose patch");
                    if (!CanAfford(c)) { yield return GatherFallback(c, "hose patch"); break; }
                    yield return UseTool(World.HoseSplit, 3, () => Progress.HosePatched, 10f, "hose split (repair)");
                    break;
                }
                case Progress.Step.OpenTap:
                    yield return EnsureMainland();
                    yield return PressE(World.HoseTap, "hose tap");
                    yield return WaitUntilPlay(() => Progress.HoseOpen, 5f);
                    break;
                case Progress.Step.ClearChannels:
                {
                    yield return EnsureMainland();
                    yield return ChargeIfNeeded(0.25f, 0.95f);
                    int i = !(Progress.ClogA && Progress.SeamA) ? 0 : 1;
                    bool clog = i == 0 ? Progress.ClogA : Progress.ClogB;
                    if (!clog)
                    {
                        var cl = World.Clogs[i];
                        yield return UseTool(cl, 1, () => i == 0 ? Progress.ClogA : Progress.ClogB, 12f, "can channel clog " + (i + 1));
                    }
                    else
                    {
                        var s = World.Seams[i];
                        yield return Gather(Want(s.Costs), "seam " + (i + 1));
                        if (!CanAfford(s.Costs)) { yield return GatherFallback(s.Costs, "seam"); break; }
                        yield return UseTool(s, 3, () => s.Done, 10f, "can seam " + (i + 1));
                    }
                    break;
                }
                case Progress.Step.OpenSluice:
                    yield return EnsureMainland();
                    yield return PressE(World.Sluice, "ruler sluice");
                    yield return WaitUntilPlay(() => Progress.SluiceOpen, 5f);
                    break;
                case Progress.Step.CraftWinch:
                    yield return Z3BaseTrip("the winch");
                    break;
                case Progress.Step.ClearDebris:
                {
                    yield return EnsureMainland();
                    yield return ChargeIfNeeded(0.25f, 0.95f);
                    FlowMagnetJunk next = null; float bd = float.MaxValue;
                    foreach (var d in World.Debris) if (d != null && !d.Done) { float dd = HDist(d.transform.position, Robot.transform.position); if (dd < bd) { bd = dd; next = d; } }
                    if (next == null) { yield return WaitPlay(0.5f); break; }
                    var nn = next;
                    yield return UseTool(next, 1, () => nn == null || nn.Done, 12f, "floating debris");
                    yield return WaitPlay(0.4f);
                    break;
                }
                case Progress.Step.FindScreen:
                    yield return Z3BoatDredge();
                    break;
                case Progress.Step.FixFilter:
                {
                    var f = World.Filter;
                    yield return EnsureMainland();
                    yield return Gather(Want(f.Costs), "filter");
                    if (!CanAfford(f.Costs)) { yield return GatherFallback(f.Costs, "filter"); break; }
                    yield return ChargeIfNeeded(0.3f, 0.95f);
                    yield return UseTool(f, 3, () => Progress.FilterFixed, 12f, "pond filter");
                    break;
                }
                case Progress.Step.PrimePump:
                    yield return ChargeIfNeeded(0.4f, 0.97f);
                    yield return EnsureIsland();
                    if (Tank.Amount < 6f) yield return UseTool(World.IslandCup, 1, () => Tank.Full, 8f, "island rain cup (water)");
                    yield return UseTool(World.Funnel, 2, () => Progress.PumpPrimed, 10f, "priming funnel (spray)");
                    break;
                case Progress.Step.PumpParts:
                    if ((Z3BioNeed && Available(Res.Amber) < 2) || Z3MotorsNeed() * 2 > Available(Res.Copper) + 4) { RpNote("dredge amber/copper before the trip"); yield return Z3BoatDredge(); }
                    yield return Z3BaseTrip("pump parts");
                    break;
                case Progress.Step.RepairPump:
                    yield return ChargeIfNeeded(0.45f, 0.97f);
                    yield return EnsureIsland();
                    if (Tank.Amount < 9.5f) yield return UseTool(World.IslandCup, 1, () => Tank.Full, 8f, "island rain cup (water)");
                    yield return UseTool(World.Z3Pump, 3, () => Progress.PumpRestored, 16f, "pond pump");
                    yield return WaitPlay(1.0f);
                    break;
                case Progress.Step.OpenMainValve:
                    yield return EnsureIsland();
                    yield return PressE(World.MainValve, "main valve");
                    yield return WaitUntilPlay(() => Progress.PondPurified, 6f);
                    break;
                default:
                    RpNote("WARN unhandled Zone 3 step " + step);
                    yield return WaitPlay(1f);
                    break;
            }
        }

        (Vector3 pos, Vector3 look) BankPose(int i)
        {
            var b = World.Banks[i];
            Vector3 c = b.Center;
            Vector3 away = c - World.PondC; away.y = 0f;
            if (away.sqrMagnitude < 0.1f) away = Vector3.forward;
            away.Normalize();
            float r = Mathf.Max(7f, b.Radius);
            Vector3 side = Vector3.Cross(Vector3.up, away);
            Vector3 pos = c - away * r * 1.35f + side * r * 0.45f + Vector3.up * r * 0.85f;
            if (i == 3) pos = c + (c - World.PumpIsland).normalized * r * 1.1f + side * r * 0.5f + Vector3.up * r * 0.8f;
            return (pos, c + Vector3.up * 0.5f);
        }

        IEnumerator Z3ShotsTick()
        {
            if (Progress.FlowSegments > rpZ3SegSeen)
            {
                for (int s = rpZ3SegSeen; s < Progress.FlowSegments; s++) rpBankShots.Add((s, Time.time + 5.5f));
                rpZ3SegSeen = Progress.FlowSegments;
            }
            for (int k = 0; k < rpBankShots.Count; k++)
            {
                if (rpBankShots[k].due > Time.time) continue;
                int b = rpBankShots[k].bank;
                rpBankShots.RemoveAt(k); k--;
                var (pos, look) = BankPose(b);
                yield return PosedShot($"z3_bank{b + 1}_after", pos, look);
                RpLog("bank " + (b + 1) + " after: " + World.BankInfo());
            }
        }

        IEnumerator Z3FlowLoop()
        {
            if (navZ3 == null) { navZ3 = BuildGridZ3(false); navZ3i = BuildGridZ3(true); }
            rpZ3EnterT = RpNow;
            rpZ3SegSeen = Progress.FlowSegments;
            AudioFX.LogPlays = true;
            RpLog("sfx clips: " + (AudioFX.I != null ? AudioFX.I.ClipReport() : "no AudioFX"));
            RpLog("=== ZONE 3 FLOW START === " + World.BankInfo());
            yield return PosedShot("z3_overview_before", World.Polar(150f, 66f) + Vector3.up * 18f, World.PondC);
            for (int b = 0; b < 4; b++) { var (pos, look) = BankPose(b); yield return PosedShot($"z3_bank{b + 1}_before", pos, look); }
            int loops = 0;
            while (!Progress.PondPurified && !rpAbort && loops++ < 400)
            {
                yield return FlushShots(true);
                yield return WaitPowerSave();
                yield return Z3ShotsTick();
                var step = lastStep;
                yield return Z3Logic(step);
                yield return Frame();
            }
            rpZ3EndT = RpNow;
            if (Progress.PondPurified)
            {
                RpLog($"=== POND PURIFIED === zone 3 time {rpZ3EndT - rpZ3EnterT:F1}s ({(rpZ3EndT - rpZ3EnterT) / 60f:F1} min)");
                yield return WaitPlay(2.5f);
                QueueShot("z3_purified_play", 0, 0f, null);
                yield return FlushShots(true);
                float w = 0f;
                while (w < 7f) { yield return Z3ShotsTick(); DebugMove = Vector2.zero; w += Time.deltaTime; RpTrack(); yield return null; }
                yield return Z3ShotsTick();
                yield return PosedShot("z3_overview_after", World.Polar(150f, 66f) + Vector3.up * 18f, World.PondC);
                yield return PosedShot("z3_pond_low_after", World.PondWorld(-16f, -14f) + Vector3.up * 5f, World.PumpIsland + Vector3.up * 1.5f);
            }
            else RpLog("Zone 3 flow STOPPED: " + (rpAbort ? rpAbortWhy : "loop limit") + " at step " + lastStep);
        }

        string Z3AuditLines()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"ZONE 3 FLOW: {(Progress.PondPurified ? "POND PURIFIED" : "NOT FINISHED")}  entered at {rpZ3EnterT:F1}s, finished at {rpZ3EndT:F1}s  => zone 3 play time {rpZ3EndT - rpZ3EnterT:F1}s = {(rpZ3EndT - rpZ3EnterT) / 60f:F1} min; base trips from Zone 3: {rpZ3Trips}");
            sb.AppendLine($"  pill {Progress.PondTasksDone}/{Progress.PondTasks}  segments {Progress.FlowSegments}/4  {World.BankInfo()}");
            sb.AppendLine($"  flags: station={Progress.StationFixed} drain={Progress.DrainCleared} patch={Progress.HosePatched} tap={Progress.HoseOpen} clogs={Progress.ClogA}/{Progress.ClogB} seams={Progress.SeamA}/{Progress.SeamB} sluice={Progress.SluiceOpen} winch={Progress.Crafted.Contains("winch")} debris={Progress.DebrisCleared} screen={Progress.ScreenFound} filter={Progress.FilterFixed} primed={Progress.PumpPrimed} pump={Progress.PumpRestored} purified={Progress.PondPurified}");
            sb.AppendLine($"  sfx: one-shots played {AudioFX.PlayedCount}, '+N' fly numbers shown {Hud.FlyNumbersShown}, water ambience now {(AudioFX.I != null ? AudioFX.I.WaterLevel : 0f):F2}");
            sb.AppendLine($"  clarity {World.PondClarity:F2} updraft {World.UpdraftOn}  recipes drone open={RecipeUnlocked(RecipeBook.Get("drone"))}");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ -mossz3flow (fast-forward to the door)
        IEnumerator Z3FlowCaptureRoutine(string dir)
        {
            rpZ3Mode = true; rpZ3FastStart = true;
            rpDir = dir;
            System.IO.Directory.CreateDirectory(dir);
            rpLog = new System.Text.StringBuilder(); rpErr = new System.Text.StringBuilder();
            Application.logMessageReceived += OnRpLog;
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            rpReal0 = Time.realtimeSinceStartup; rpT0 = Time.time;
            yield return new WaitForSeconds(2.0f);
            Time.captureFramerate = 30;
            StartPlay();
            Hud.SetHudVisible(true);
            yield return null;
            Z3FastForward();
            yield return new WaitForSeconds(1.0f);
            navLow = BuildGrid(false);
            navUp = BuildGrid(true);
            Vector3 doorStand = FloorAt(World.Z2(121.5f, 57f));
            Robot.Teleport(doorStand + Vector3.up * 0.4f, World.Bearing(doorStand.x, doorStand.z) + 90f);
            Cam.Snap();
            yield return null;
            rpT0 = Time.time; rpReal0 = Time.realtimeSinceStartup; rpBeat = Time.realtimeSinceStartup;
            RpLog("fast-forward: Zone 1/2 flags + boat given, robot at the Zone 3 door. captureFramerate 30, WalkSpeed " + Tuning.WalkSpeed);
            RpLog("census at start:\n" + NodeCensus());
            StartCoroutine(RpMonitor());
            yield return BackToZ3();
            yield return WaitPlay(1.0f);
            yield return Z3FlowLoop();
            yield return RpFinish();
        }

        void Z3FastForward()
        {
            DebugRepairPrinter();
            Progress.SprinklerPlaced = Progress.PotCared = Progress.MirrorFound = Progress.ReflectorFixed = true;
            Progress.Bloomed = Mathf.Max(1, Progress.Bloomed);
            Progress.FountainRestored = true;
            SpawnCart(World.PrinterFront + Printer.I.transform.right * 1.5f);
            Progress.Crafted.Add("cart"); Progress.Crafted.Add("sprinkler");
            Progress.EnteredZone2 = true;
            Progress.FuseMid = Progress.FuseBack = true;
            World.LightSection(1, true); World.LightSection(2, true);
            PlaceMachine("processor", World.BasePad.transform.position + new Vector3(-4.5f, 0f, 3.5f));
            Progress.ProcessorPlaced = true;
            Progress.Crafted.Add("processor");
            World.Skylight.ForceRepairedForCapture();
            OnSkylightRepaired();
            DebugGive(Res.AlloyPlate, 4); DebugGive(Res.PrecisionMotor, 2); DebugGive(Res.Glass, 4);
            var r = RecipeBook.Get("boat");
            Pay(r.Costs); FinishCraft(r);
            Battery.Fill(999f);
        }

        // ------------------------------------------------------------------ -mossz3flowart (posed art check, states forced)
        IEnumerator ForceBeam(Target t, int mode, System.Func<bool> done, float max = 20f)
        {
            float e = 0f;
            while (t != null && !done() && e < max) { t.OnBeam(mode, Time.deltaTime); e += Time.deltaTime; yield return null; }
            if (t != null) t.OnBeamEnd();
            ZLog($"forced {(t != null ? t.name : "?")} mode {mode}: {(done() ? "ok" : "NOT DONE")}");
        }

        IEnumerator ArtShot(string dir, string name, Vector3 pos, Vector3 look)
        {
            Hud.SetHudVisible(false);
            yield return HoldPose(pos, look, 0.15f);
            yield return Shot(dir, name);
            Hud.SetHudVisible(true);
        }

        IEnumerator Close(string dir, string name, Target t, float r, float yawOff, float up, Vector3? away = null)
        {
            Vector3 c = t.transform.position + Vector3.up * 1.0f;
            Vector3 from = c - (away ?? World.PondC); from.y = 0f; from = from.normalized;
            Vector3 pos = c + Quaternion.Euler(0, yawOff, 0) * from * r + Vector3.up * up;
            yield return ArtShot(dir, name, pos, c);
        }

        IEnumerator Z3FlowArtRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            zlog = new System.Text.StringBuilder();
            rpLog = new System.Text.StringBuilder(); rpErr = new System.Text.StringBuilder();
            Application.logMessageReceived += OnRpLog;
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            Mode = State.Play;
            Hud.ShowTitle(false);
            Hud.SetHudVisible(true);
            yield return WaitT(2.0f);
            Z3FastForward();
            Progress.Z3DoorOpen = true;
            yield return WaitT(0.5f);
            Robot.Teleport(World.Z3SlipFoot + Vector3.up * 0.4f, 200f);
            yield return WaitT(1.5f);
            ZLog("entered " + Progress.EnteredZone3 + " objective: " + LastObjective);
            yield return WaitT(4f);
            ZLog(World.BankInfo());
            yield return ArtShot(dir, "a00_overview_before", World.Polar(150f, 66f) + Vector3.up * 18f, World.PondC);
            for (int b = 0; b < 4; b++) { var (pos, look) = BankPose(b); yield return ArtShot(dir, $"a0{b + 1}_bank{b + 1}_before", pos, look); }
            yield return Close(dir, "c01_drain_cover", World.DrainCover, 5f, 30f, 2.5f);
            yield return Close(dir, "c02_hose_split", World.HoseSplit, 4.5f, -30f, 2.5f);
            yield return Close(dir, "c03_hose_tap", World.HoseTap, 5.5f, 25f, 1.6f, World.GiantCanPos);
            yield return Close(dir, "c04_sluice", World.Sluice, 6f, 40f, 3f);
            yield return Close(dir, "c05_debris", World.Debris[1], 6f, 0f, 3f);
            yield return Close(dir, "c06_funnel_valve", World.Funnel, 6f, 30f, 2.5f);

            // segment 1: hose
            Robot.Teleport(World.InletPit + Vector3.up * 0.5f + Vector3.right * 4f, 0f);
            yield return ForceBeam(World.DrainCover, 1, () => Progress.DrainCleared);
            yield return WaitT(1.2f);
            DebugGive(Res.Scrap, 4);
            yield return ForceBeam(World.HoseSplit, 3, () => Progress.HosePatched);
            ZLog("objective after patch: " + LastObjective);
            World.HoseTap.Interact();
            yield return WaitT(1.0f);
            yield return Close(dir, "c07_tap_opening", World.HoseTap, 5.5f, 25f, 1.6f, World.GiantCanPos);
            yield return WaitT(6f);
            ZLog("seg1 " + World.BankInfo() + " pill " + Progress.PondTasksDone + "/" + Progress.PondTasks + " objective: " + LastObjective);
            { var (pos, look) = BankPose(0); yield return ArtShot(dir, "b01_bank1_after", pos, look); }
            yield return Close(dir, "c08_hose_running", World.HoseSplit, 6f, -20f, 3f);

            // segment 2: can channel + sluice
            DebugGive(Res.Scrap, 8); DebugGive(Res.Glass, 4); DebugGive(Res.Copper, 4);
            for (int i = 0; i < 2; i++)
            {
                int ii = i;
                yield return ForceBeam(World.Clogs[i], 1, () => ii == 0 ? Progress.ClogA : Progress.ClogB);
                var s = World.Seams[i];
                yield return ForceBeam(s, 3, () => s.Done);
            }
            yield return WaitT(2f);
            ZLog("objective before sluice: " + LastObjective);
            World.Sluice.Interact();
            yield return WaitT(1.2f);
            yield return Close(dir, "c09_sluice_opening", World.Sluice, 6f, 40f, 3f);
            yield return WaitT(6f);
            ZLog("seg2 " + World.BankInfo() + " pill " + Progress.PondTasksDone + "/" + Progress.PondTasks + " objective: " + LastObjective);
            { var (pos, look) = BankPose(1); yield return ArtShot(dir, "b02_bank2_after", pos, look); }

            // segment 3: winch, debris, screen, filter
            DebugGive(Res.AlloyPlate, 2); DebugGive(Res.PrecisionMotor, 1);
            CraftDirect("winch");
            ZLog("objective after winch: " + LastObjective);
            foreach (var d in World.Debris) { var dd = d; yield return ForceBeam(d, 1, () => dd.Done); }
            yield return WaitT(1.5f);
            ZLog("objective after debris: " + LastObjective + " scrap=" + Available(Res.Scrap));
            foreach (var d in World.Deposits) if (d.IsScreen) { while (!d.Empty) d.TakeOne(); }
            Progress.ScreenFound = true;
            yield return WaitT(0.5f);
            DebugGive(Res.Scrap, 4); DebugGive(Res.Glass, 2);
            yield return ForceBeam(World.Filter, 3, () => Progress.FilterFixed);
            yield return WaitT(7f);
            ZLog("seg3 " + World.BankInfo() + " pill " + Progress.PondTasksDone + "/" + Progress.PondTasks + " objective: " + LastObjective);
            { var (pos, look) = BankPose(2); yield return ArtShot(dir, "b03_bank3_after", pos, look); }
            yield return ArtShot(dir, "a05_mid_overview", World.Polar(150f, 66f) + Vector3.up * 18f, World.PondC);

            // segment 4: prime, pump, main valve
            DebugGive(Res.Water, 10);
            yield return ForceBeam(World.Funnel, 2, () => Progress.PumpPrimed);
            yield return WaitT(1f);
            yield return Close(dir, "c10_funnel_primed", World.Funnel, 5f, 30f, 2.5f);
            DebugGive(Res.AlloyPlate, 5); DebugGive(Res.PrecisionMotor, 3); DebugGive(Res.BioCell, 1); DebugGive(Res.Water, 10);
            yield return ForceBeam(World.Z3Pump, 3, () => Progress.PumpRestored);
            yield return WaitT(2f);
            ZLog("objective after pump: " + LastObjective);
            World.MainValve.Interact();
            yield return WaitT(1.0f);
            yield return Close(dir, "c11_main_valve_opening", World.MainValve, 5f, -30f, 2.5f);
            yield return WaitT(9f);
            ZLog("seg4 " + World.BankInfo() + " pill " + Progress.PondTasksDone + "/" + Progress.PondTasks + " objective: " + LastObjective + " clarity " + World.PondClarity + " updraft " + World.UpdraftOn);
            { var (pos, look) = BankPose(3); yield return ArtShot(dir, "b04_bank4_after", pos, look); }
            for (int b = 0; b < 3; b++) { var (pos, look) = BankPose(b); yield return ArtShot(dir, $"b1{b + 1}_bank{b + 1}_final", pos, look); }
            yield return ArtShot(dir, "a09_overview_after", World.Polar(150f, 66f) + Vector3.up * 18f, World.PondC);
            yield return ArtShot(dir, "a10_pond_low_after", World.PondWorld(-16f, -14f) + Vector3.up * 5f, World.PumpIsland + Vector3.up * 1.5f);
            // gameplay camera with HUD (pill + objective)
            yield return PlayCamAt(FloorAt(World.PondWorld(-23.6f, 3f)), World.BoatDockYaw, 18f, 9f, 1.0f);
            yield return Shot(dir, "d01_hud_after");
            // every juice sound once, through its public trigger (log lines '[MossBot][sfx] <clip>')
            AudioFX.LogPlays = true;
            var a = AudioFX.I;
            ZLog("sfx clips: " + a.ClipReport());
            foreach (var r in new[] { Res.Scrap, Res.Glass, Res.Copper, Res.Seed, Res.Water, Res.Amber, Res.AlloyPlate }) { a.Pickup(r); yield return WaitT(0.15f); }
            a.SetLoops(true, false, false, false, 0f); yield return WaitT(0.3f); a.SetLoops(false, false, false, false, 0f); yield return WaitT(0.2f);
            a.SetLoops(false, true, false, false, 0f); yield return WaitT(0.3f); a.SetLoops(false, false, false, false, 0f); yield return WaitT(0.2f);
            a.SetLoops(false, false, true, false, 0f); yield return WaitT(0.3f); a.SetLoops(false, false, false, false, 0f); yield return WaitT(0.2f);
            a.CraftStart(); a.CraftDone(); a.Ghost(true); a.Ghost(false); a.Place(); a.RestoreWave(); a.PotWake(); a.PotBloom();
            a.BatteryTick(false); a.BatteryTick(true); a.UiClick(); a.UiOpen(); a.UiClose(); a.Step(); a.Step(); a.Valve(); a.Flow(); a.Bloom();
            a.SetWaterAmbience(0.15f);
            yield return WaitT(3f);
            ZLog($"sfx played {AudioFX.PlayedCount}, water ambience level {a.WaterLevel:F2}");
            // real pickup path: Receive -> sound + sparkle + '+1' flying to the bag line (HUD shot mid-flight)
            yield return PlayCamAt(FloorAt(World.PondWorld(-23.6f, 3f)), World.BoatDockYaw, 18f, 9f, 0.5f);
            ReserveReceive(Res.Copper); Receive(Res.Copper);
            yield return WaitT(0.2f);
            ReserveReceive(Res.Glass); Receive(Res.Glass);
            yield return WaitT(0.25f);
            yield return Shot(dir, "d02_pickup_numbers");
            ZLog($"fly numbers shown {Hud.FlyNumbersShown}");
            ZLog("errors: " + (rpErr.Length > 0 ? rpErr.ToString() : "none"));
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Application.logMessageReceived -= OnRpLog;
            Debug.Log("[MossBot] z3flowart capture done");
            yield return new WaitForSecondsRealtime(0.3f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
