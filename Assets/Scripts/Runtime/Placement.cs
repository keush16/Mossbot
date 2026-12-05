using UnityEngine;

namespace MossBot
{
    /// <summary>Ghost preview for placing a printed machine on flat ground (LMB place / RMB cancel).</summary>
    public class Placement : MonoBehaviour
    {
        public Recipe Recipe;
        GameObject ghost;
        Renderer[] rends;
        public bool Valid;
        bool lastValid, ghostSeen;
        float ghostSoundT;
        public Vector3 Point;
        Camera cam;
        System.Action<Vector3> onPlace;
        System.Action onCancel;

        /// <summary>Flat, free ground inside Zone 1 or up on the warehouse level, not under the robot.</summary>
        public static bool SpotOk(Vector3 p, Vector3 normal, Vector3 robot)
        {
            float slope = Vector3.Angle(normal, Vector3.up);
            bool clear = !Physics.CheckSphere(p + Vector3.up * 0.9f, 0.75f, ~((1 << 10) | (1 << 2) | (1 << 8) | (1 << 9)), QueryTriggerInteraction.Ignore);
            bool inside = World.InZ1(p.x, p.z, -1.5f) || World.OnUpperLevel(p);
            bool notOnRobot = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(robot.x, 0, robot.z)) > 1.1f;
            return slope < 14f && clear && inside && notOnRobot;
        }

        public static Placement Begin(Recipe r, Camera cam, System.Action<Vector3> onPlace, System.Action onCancel)
        {
            var go = new GameObject("Placement");
            var p = go.AddComponent<Placement>();
            p.Recipe = r;
            p.cam = cam;
            p.onPlace = onPlace;
            p.onCancel = onCancel;
            p.ghost = new GameObject("Ghost");
            p.ghost.transform.SetParent(go.transform, false);
            var mb = new MeshBuilder();
            var extra = new MeshBuilder();
            switch (r.Id)
            {
                case "sprinkler": Props.SprinklerMesh(mb, extra); break;
                case "pad": Props.ChargePadMesh(mb, out _); break;
                case "beacon": Props.BeaconMesh(mb); break;
                case "dew": Props.DewCollectorMesh(mb, extra); break;
                case "processor": Processor.Mesh(mb, extra, new MeshBuilder()); break;
                default: mb.ChamferBox(Vector3.up * 0.5f, Vector3.one, 0.1f, Quaternion.identity, Color.white); break;
            }
            var g1 = Props.Spawn("G", mb, p.ghost.transform, Vector3.zero, Quaternion.identity, MatLib.Ghost, false, false);
            if (extra.VertexCount > 0)
                Props.Spawn("G2", extra, p.ghost.transform, r.Id == "sprinkler" ? new Vector3(0, 1.25f, 0) : r.Id == "processor" ? new Vector3(0.35f, 1.75f, 0) : Vector3.zero, Quaternion.identity, MatLib.Ghost, false, false);
            // radius ring for the sprinkler
            if (r.Id == "sprinkler")
            {
                var ring = new MeshBuilder();
                ring.Ring(Vector3.zero, Tuning.SprinklerRadius - 0.15f, Tuning.SprinklerRadius, 0.06f, 48, Color.white);
                Props.Spawn("Radius", ring, p.ghost.transform, Vector3.up * 0.1f, Quaternion.identity, MatLib.Ghost, false, false);
            }
            p.rends = p.ghost.GetComponentsInChildren<Renderer>();
            foreach (var t in p.ghost.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2;
            return p;
        }

        void Update()
        {
            var g = Game.I;
            Vector3 robot = g.Robot.transform.position;
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.45f, 0));
            Valid = false;
            if (Physics.Raycast(ray, out RaycastHit hit, 40f, 1 << 10, QueryTriggerInteraction.Ignore))
            {
                Vector3 p = hit.point;
                Vector3 flat = p - robot;
                flat.y = 0f;
                if (flat.magnitude > 7f)
                {
                    p = robot + flat.normalized * 7f;
                    if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out RaycastHit h2, 40f, 1 << 10)) { p = h2.point; hit = h2; }
                }
                Point = p;
                Valid = SpotOk(p, hit.normal, robot);
            }
            else
            {
                Point = robot + Quaternion.Euler(0, g.Cam.Yaw, 0) * Vector3.forward * 3f;
            }
            ghost.transform.position = Point;
            ghost.transform.rotation = Quaternion.Euler(0, g.Cam.Yaw + 180f, 0);
            foreach (var r in rends) r.sharedMaterial = Valid ? MatLib.Ghost : MatLib.GhostBad;
            if (ghostSeen && Valid != lastValid && Time.time - ghostSoundT > 0.15f) { AudioFX.I?.Ghost(Valid); ghostSoundT = Time.time; }
            if (!ghostSeen || Valid != lastValid) { lastValid = Valid; ghostSeen = true; }

            if (InputWrap.FireDown)
            {
                if (Valid)
                {
                    var cb = onPlace;
                    Destroy(gameObject);
                    cb?.Invoke(Point);
                }
                else
                {
                    AudioFX.I?.Deny();
                    g.Hud.Toast("여기에는 설치할 수 없어요 (평평하고 빈 땅에 설치)", true);
                }
            }
            else if (InputWrap.CancelDown)
            {
                var cc = onCancel;
                Destroy(gameObject);
                cc?.Invoke();
            }
        }
    }
}
