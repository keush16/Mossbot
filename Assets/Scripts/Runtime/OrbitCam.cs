using UnityEngine;

namespace MossBot
{
    /// <summary>Free 360° orbit camera (Cinemachine FreeLook substitute) with collision and shoulder offset.</summary>
    public class OrbitCam : MonoBehaviour
    {
        public Transform Target;
        public float Yaw = 20f, Pitch = 16f;
        public float Distance = 6f, MinDistance = 2.6f, MaxDistance = 14f;
        public float Sensitivity = 2.4f;
        public float Shoulder = 0.95f;
        public float Height = 1.35f;
        public LayerMask CollisionMask = ~((1 << 2) | (1 << 8));
        float currentDist, shakeAmount;
        Vector3 smoothPivot;
        bool hasPivot;

        public void AddShake(float amount) => shakeAmount = Mathf.Max(shakeAmount, amount);

        // brief "look how big this place is" pull-back; Distance itself (the player's zoom) never changes
        float widenT = -1f, widenDur, widenDist, widenPitch;
        public float WidenWeight { get; private set; }
        public float CurrentDistance => currentDist;
        public bool Widening => widenT >= 0f;

        /// <summary>Ease out by extraDist / tilt up by extraPitch, hold, then ease back to the player's own distance.</summary>
        public void Widen(float seconds, float extraDist, float extraPitch)
        {
            if (Widening && widenDist >= extraDist) return;
            widenT = 0f;
            widenDur = Mathf.Max(2f, seconds);
            widenDist = extraDist;
            widenPitch = extraPitch;
        }

        void TickWiden(float dt)
        {
            if (widenT < 0f) { WidenWeight = 0f; return; }
            widenT += dt;
            float inT = 1.1f, outT = 1.6f;
            float w = widenT < inT ? Mathf.SmoothStep(0f, 1f, widenT / inT)
                : widenT > widenDur - outT ? Mathf.SmoothStep(0f, 1f, (widenDur - widenT) / outT) : 1f;
            WidenWeight = Mathf.Clamp01(w);
            if (widenT >= widenDur) { widenT = -1f; WidenWeight = 0f; }
        }

        public void TickInput(Vector2 look, float zoom)
        {
            Yaw += look.x * Sensitivity;
            Pitch = Mathf.Clamp(Pitch - look.y * Sensitivity, -30f, 78f);
            Distance = Mathf.Clamp(Distance - zoom * 1.1f, MinDistance, MaxDistance);
        }

        public Vector3 Pivot => Target == null ? Vector3.zero : Target.position + Vector3.up * Height;

        public void TickFollow(float dt, bool collide = true)
        {
            if (Target == null) return;
            Vector3 want = Pivot;
            if (!hasPivot) { smoothPivot = want; hasPivot = true; }
            smoothPivot = Vector3.Lerp(smoothPivot, want, 1f - Mathf.Exp(-18f * dt));
            TickWiden(dt);
            float pitch = Mathf.Clamp(Pitch + widenPitch * WidenWeight, -30f, 78f);
            Quaternion rot = Quaternion.Euler(pitch, Yaw, 0f);
            Vector3 pivot = smoothPivot + rot * new Vector3(Shoulder, 0f, 0f);
            Vector3 dir = rot * Vector3.back;
            float wantDist = Distance + widenDist * WidenWeight;
            float castDist = wantDist;
            if (collide && Physics.SphereCast(pivot, 0.3f, dir, out RaycastHit hit, castDist, CollisionMask, QueryTriggerInteraction.Ignore))
                wantDist = Mathf.Max(0.8f, hit.distance - 0.1f);
            if (currentDist <= 0f) currentDist = wantDist;
            currentDist = wantDist < currentDist ? wantDist : Mathf.Lerp(currentDist, wantDist, 1f - Mathf.Exp(-4f * dt));
            shakeAmount = Mathf.MoveTowards(shakeAmount, 0f, dt * 2f);
            Vector3 shake = Random.insideUnitSphere * shakeAmount * 0.06f;
            transform.position = pivot + dir * currentDist + shake;
            transform.rotation = rot;
        }

        public void Snap()
        {
            hasPivot = false;
            currentDist = Distance;
            TickFollow(1f, true);
        }
    }
}
