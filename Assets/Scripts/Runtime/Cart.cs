using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Tier 1 태엽 화물 카트: simple arcade movement on a CharacterController (no WheelCollider, per the GDD risk note),
    /// 2× walking speed, climbs the 30° gravel slope, 8-slot cargo bed with a visible stack of resource blocks.
    /// </summary>
    public class CartVehicle : Target
    {
        public CharacterController CC;
        public SlotInventory Cargo = new SlotInventory(8, Tuning.StackSize);
        public Transform Seat, Visual;
        Transform[] wheels;
        Transform key;
        float speed, yaw, vy, wheelSpin;
        public bool Occupied;
        /// <summary>Tier 2 나뭇잎 보트: same arcade drive, floats on Zone 3 pond water.</summary>
        public bool IsBoat;
        bool afloat;
        public bool Afloat => afloat;
        Transform prop, winchRoot, claw, rope;
        Vector3 cargoBase = new Vector3(-0.6f, 0.95f, -1.25f);
        public Transform Claw => claw;
        public Transform Rope => rope;
        public bool HasWinch => winchRoot != null && winchRoot.gameObject.activeSelf;
        readonly List<GameObject> stackCubes = new List<GameObject>();
        int lastStackHash = -1;
        static Mesh cubeMesh;

        public static CartVehicle Create(Transform parent, Vector3 pos, float yaw) => Make(parent, pos, yaw, false);
        public static CartVehicle CreateBoat(Transform parent, Vector3 pos, float yaw) => Make(parent, pos, yaw, true);

        static CartVehicle Make(Transform parent, Vector3 pos, float yaw, bool boat)
        {
            var go = new GameObject(boat ? "LeafBoat" : "Cart");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.layer = 8;
            var cc = go.AddComponent<CharacterController>();
            cc.radius = 1.1f;
            cc.height = 2.2f;
            cc.center = new Vector3(0, 1.15f, 0);
            cc.slopeLimit = 42f;
            cc.stepOffset = 0.5f;
            var c = go.AddComponent<CartVehicle>();
            c.CC = cc;
            c.yaw = yaw;
            c.IsBoat = boat;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            c.Visual = vis.transform;
            if (boat) { c.BuildBoat(); return c; }
            var body = new MeshBuilder();
            Props.CartBody(body);
            Props.Spawn("Body", body, vis.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var wm = new MeshBuilder();
            Props.Wheel(wm);
            c.wheels = new Transform[4];
            int k = 0;
            foreach (float z in new[] { 1.0f, -1.0f })
            foreach (float x in new[] { -1.12f, 1.12f })
            {
                var w = Props.Spawn("Wheel", wm, vis.transform, new Vector3(x, 0.45f, z), Quaternion.Euler(0, x < 0 ? 180 : 0, 0), MatLib.VLitSpec, false);
                c.wheels[k++] = w.transform;
            }
            var km = new MeshBuilder();
            Props.WindKey(km);
            c.key = Props.Spawn("WindKey", km, vis.transform, new Vector3(0, 1.2f, -1.55f), Quaternion.identity, MatLib.VLitSpec, false).transform;
            var seat = new GameObject("Seat");
            seat.transform.SetParent(vis.transform, false);
            seat.transform.localPosition = new Vector3(0, 0.98f, 0.95f);
            c.Seat = seat.transform;
            foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.layer = 8;
            // a trigger-free collider for aiming / E prompt (on Ignore Raycast? no: on a child in default layer)
            var aim = new GameObject("AimCollider");
            aim.transform.SetParent(go.transform, false);
            var bc = aim.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(2f, 1.4f, 3.1f);
            bc.center = new Vector3(0, 1f, 0);
            c.AimOffset = Vector3.up * 1.2f;
            c.InteractRadius = 3.2f;
            return c;
        }

        /// <summary>
        /// Leaf hull (a big curled leaf with veins), tin-can outboard with a propeller, cork seat, twig mast + flag,
        /// four small wheels so it can roll on land, and a folded winch arm that appears once the winch is printed.
        /// </summary>
        void BuildBoat()
        {
            var go = gameObject;
            var vis = Visual;
            var hull = new MeshBuilder();
            BoatMeshes.LeafHull(hull);
            BoatMeshes.Deck(hull);
            Props.Spawn("Hull", hull, vis, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var wm = new MeshBuilder();
            Props.Wheel(wm);
            wheels = new Transform[4];
            int k = 0;
            foreach (float z in new[] { 1.05f, -1.05f })
            foreach (float x in new[] { -0.92f, 0.92f })
            {
                var w = Props.Spawn("Wheel", wm, vis, new Vector3(x, 0.3f, z), Quaternion.Euler(0, x < 0 ? 180 : 0, 0), MatLib.VLitSpec, false);
                w.transform.localScale = Vector3.one * 0.62f;
                wheels[k++] = w.transform;
            }
            var pm = new MeshBuilder();
            BoatMeshes.Propeller(pm);
            prop = Props.Spawn("Propeller", pm, vis, new Vector3(0, 0.42f, -2.62f), Quaternion.identity, MatLib.VLitSpec, false).transform;
            // winch arm (hidden until crafted)
            winchRoot = new GameObject("Winch").transform;
            winchRoot.SetParent(vis, false);
            var am = new MeshBuilder();
            BoatMeshes.WinchArm(am);
            Props.Spawn("Arm", am, winchRoot, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var rm = new MeshBuilder();
            rm.Cylinder(Vector3.zero, 0.035f, 0.035f, 1f, 5, Quaternion.Euler(180, 0, 0), new Color(0.85f, 0.8f, 0.68f));
            rope = Props.Spawn("Rope", rm, winchRoot, BoatMeshes.ArmTip, Quaternion.identity, MatLib.VLit, false).transform;
            rope.localScale = new Vector3(1f, 0.5f, 1f);
            var cm = new MeshBuilder();
            BoatMeshes.Claw(cm);
            claw = Props.Spawn("Claw", cm, winchRoot, BoatMeshes.ArmTip + Vector3.down * 0.5f, Quaternion.identity, MatLib.VLitSpec, false).transform;
            winchRoot.gameObject.SetActive(false);
            var seat = new GameObject("Seat");
            seat.transform.SetParent(vis, false);
            seat.transform.localPosition = new Vector3(0, 0.62f, 0.55f);
            Seat = seat.transform;
            cargoBase = new Vector3(-0.55f, 0.5f, -1.45f);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 8;
            var aim = new GameObject("AimCollider");
            aim.transform.SetParent(go.transform, false);
            var bc = aim.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(2.3f, 1.3f, 4.4f);
            bc.center = new Vector3(0, 0.8f, 0);
            AimOffset = Vector3.up * 1.0f;
            InteractRadius = 3.4f;
        }

        public void SetWinch(bool on) { if (winchRoot != null) winchRoot.gameObject.SetActive(on); }

        public override string Label => IsBoat
            ? "나뭇잎 보트 (적재 " + Cargo.TotalItems + "/" + Cargo.Capacity + ")"
            : "태엽 화물 카트 (적재 " + Cargo.TotalItems + "/" + Cargo.Capacity + ")";
        public override string InteractPrompt => IsBoat
            ? (Occupied ? (afloat ? "물가에 대면 내릴 수 있어요" : "[E] 내리기") : "[E] 보트 타기")
            : (Occupied ? "[E] 내리기" : "[E] 카트 타기");
        public override void Interact() => Game.I.ToggleRide(this);

        public float Speed01 => Mathf.Clamp01(Mathf.Abs(speed) / Tuning.CartSpeed);

        public void Drive(Vector2 input, bool brake, float dt)
        {
            float top = Tuning.CartSpeed * (IsBoat ? (afloat ? 0.95f : 0.75f) : 1f);
            float targetSpeed = input.y * top * (input.y < 0 ? 0.5f : 1f);
            float accel = Mathf.Abs(targetSpeed) > Mathf.Abs(speed) ? 9f : 14f;
            if (brake) targetSpeed = 0f;
            speed = Mathf.MoveTowards(speed, targetSpeed, accel * dt);
            float steer = input.x * Mathf.Lerp(40f, 95f, 1f - Speed01 * 0.6f) * Mathf.Clamp(Mathf.Abs(speed) / 3f, 0.25f, 1f);
            yaw += steer * dt * (speed >= 0f ? 1f : -1f);
            Integrate(dt);
        }

        void Integrate(float dt)
        {
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 pos = transform.position;
            afloat = IsBoat && World.IsWater(pos.x, pos.z) && pos.y < World.WaterY + 0.35f;
            if (afloat)
            {
                // buoyancy: settle the keel a little below the surface, no gravity
                float keelY = World.BoatFloatY;
                vy = Mathf.Clamp((keelY - pos.y) * 5f, -3f, 3f);
            }
            else
            {
                if (CC.isGrounded && vy < 0f) vy = -3f;
                vy -= Tuning.Gravity * dt;
            }
            CC.Move((fwd * speed + Vector3.up * vy) * dt);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (prop != null) prop.localRotation = Quaternion.Euler(0, 0, Time.time * (Occupied ? 200f + Mathf.Abs(speed) * 140f : 0f));
            if (afloat)
            {
                float t = Time.time;
                Quaternion bob = Quaternion.Euler(Mathf.Sin(t * 1.7f) * 2.2f - speed * 0.35f, 0, Mathf.Sin(t * 1.3f + 1f) * 2.8f);
                Visual.localRotation = Quaternion.Slerp(Visual.localRotation, bob, 1f - Mathf.Exp(-6f * dt));
                Visual.localPosition = new Vector3(0, Mathf.Sin(t * 2.1f) * 0.05f, 0);
                return;
            }
            Visual.localPosition = Vector3.zero;
            // align visual to the ground
            Vector3 n = Vector3.up;
            int hits = 0;
            Vector3 acc = Vector3.zero;
            foreach (var off in new[] { new Vector3(0.8f, 0, 1.1f), new Vector3(-0.8f, 0, 1.1f), new Vector3(0.8f, 0, -1.1f), new Vector3(-0.8f, 0, -1.1f) })
            {
                Vector3 p = transform.TransformPoint(off) + Vector3.up * 1.5f;
                if (Physics.Raycast(p, Vector3.down, out RaycastHit h, 3f, ~((1 << 8) | (1 << 2) | (1 << 9)), QueryTriggerInteraction.Ignore))
                {
                    acc += h.normal;
                    hits++;
                }
            }
            if (hits > 0) n = (acc / hits).normalized;
            Quaternion want = Quaternion.FromToRotation(transform.up, n) * transform.rotation;
            Visual.rotation = Quaternion.Slerp(Visual.rotation, want, 1f - Mathf.Exp(-10f * dt));
            wheelSpin += speed * dt / 0.45f * Mathf.Rad2Deg;
            for (int i = 0; i < wheels.Length; i++)
            {
                float steerVis = i < 2 ? InputWrap.Move.x * 20f * (Occupied ? 1f : 0f) : 0f;
                bool left = i % 2 == 0;
                wheels[i].localRotation = Quaternion.Euler(0, (left ? 180f : 0f) + steerVis, 0) * Quaternion.Euler(left ? -wheelSpin : wheelSpin, 0, 0);
            }
            if (key != null) key.localRotation = Quaternion.Euler(0, 0, wheelSpin * 0.25f);
        }

        void Update()
        {
            if (!Occupied)
            {
                speed = Mathf.MoveTowards(speed, 0f, 10f * Time.deltaTime);
                Integrate(Time.deltaTime);
            }
            UpdateStack();
        }

        /// <summary>Rebuilds the visible cargo blocks when the contents change ("VisualCargoStack").</summary>
        void UpdateStack()
        {
            int hash = Cargo.TotalItems * 31 + Cargo.Slots.Count;
            foreach (var s in Cargo.Slots) hash = hash * 17 + (int)s.Type * 7 + s.Count;
            if (hash == lastStackHash) return;
            lastStackHash = hash;
            foreach (var c in stackCubes) Destroy(c);
            stackCubes.Clear();
            if (cubeMesh == null)
            {
                var mb = new MeshBuilder();
                mb.ChamferBox(Vector3.zero, new Vector3(0.36f, 0.2f, 0.36f), 0.04f, Quaternion.identity, Color.white);
                cubeMesh = mb.ToMesh("CargoCube");
            }
            for (int i = 0; i < Cargo.Slots.Count; i++)
            {
                var s = Cargo.Slots[i];
                int col = i % 4, row = i / 4;
                Vector3 basePos = cargoBase + new Vector3(col * 0.4f, 0f, row * 0.45f);
                for (int k = 0; k < s.Count; k++)
                {
                    var go = new GameObject("Cargo");
                    go.layer = 8;
                    go.transform.SetParent(Visual, false);
                    go.transform.localPosition = basePos + Vector3.up * (0.21f * k);
                    go.transform.localRotation = Quaternion.Euler(0, (k * 23 + i * 11) % 20 - 10, 0);
                    go.AddComponent<MeshFilter>().sharedMesh = cubeMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = MatLib.VLitSpec;
                    MatLib.Tint(mr, ResInfo.Color(s.Type));
                    stackCubes.Add(go);
                }
            }
        }

        public void SnapTo(Vector3 p, float y)
        {
            CC.enabled = false;
            transform.position = p;
            yaw = y;
            vy = 0f;
            speed = 0f;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            CC.enabled = true;
        }
    }
}
