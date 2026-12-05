using System.Collections;
using UnityEngine;

namespace MossBot
{
    /// <summary>Garden care, facilities, core tree growth and the Zone 2 sections (hooks called from the world objects).</summary>
    public partial class Game
    {
        float treeT;
        bool z2Widened;

        // ------------------------------------------------------------------ pots
        public void OnPotStage(DryPot pot)
        {
            AudioFX.I?.Pop();
            if (pot.Stage == 1)
            {
                Hud.Toast(pot.Care == PotCare.Soil ? "흙이 딱딱해요 — 수리 빔(3)" : pot.Care == PotCare.Prune ? "마른 가지 — 수리 빔(3)" : "잎이 가려요 — [E]");
                return;
            }
            if (pot.Stage == 2)
            {
                Progress.PotCared = true;
                Hud.Toast(pot.FeedReady ? "새싹! [E]로 꽃 깨우기" : pot.Big ? "새싹! 퇴비 상자가 필요해요" : "새싹! 햇빛이 더 필요해요");
            }
        }

        public void OnPotWake(DryPot pot)
        {
            AudioFX.I?.PotWake();
            var src = pot.Big ? World.Compost : World.Reflector;
            if (src != null)
                ItemFly.Launch(src.AimPoint + Vector3.up, pot.PlantRoot, pot.Big ? Pal.Grass3 : new Color(1f, 0.95f, 0.7f), null);
        }

        public void OnPotBloomed(DryPot pot)
        {
            if (pot.SmallBloom) Progress.BloomedSmall++;
            else Progress.Bloomed++;
            AudioFX.I?.PotBloom();
            Fx.Burst(pot.AimPoint + Vector3.up * 0.6f, new Color(1f, 0.85f, 0.9f), new Color(1f, 0.97f, 0.75f), 14, 1.8f, 0.13f, 0.9f, -0.08f);
            int seeds = pot.Big && !pot.SmallBloom ? 2 : 1;
            Hud.Toast((pot.SmallBloom ? "작게 피었어요 (" : "꽃이 피었어요 (") + Progress.BloomedAny + "/" + World.Pots.Count + ")  씨앗 +" + seeds);
            for (int i = 0; i < seeds; i++)
            {
                ReserveReceive(Res.Seed);
                ItemFly.Launch(pot.AimPoint + Vector3.up * (1f + i * 0.4f), Robot.transform, ResInfo.Color(Res.Seed), () => Receive(Res.Seed));
            }
            RestoreWave(pot.transform.position, pot.SmallBloom ? 1.6f : (pot.Big ? 3.4f : 2.5f), 0.6f, false);
        }

        // ------------------------------------------------------------------ garden facilities
        public void OnFacilityFixed(GardenFacility f)
        {
            AudioFX.I?.Build();
            switch (f.Type)
            {
                case GardenFacility.Kind.Reflector:
                    Progress.ReflectorFixed = true;
                    Hud.Toast("반사판이 작은 화분에 햇빛을 모아요");
                    break;
                case GardenFacility.Kind.Compost:
                    Progress.CompostFixed = true;
                    Hud.Toast("퇴비 상자 수리 — 큰 화분을 깨울 수 있어요");
                    break;
                default:
                    Progress.PumpFixed = true;
                    Hud.Toast("손 펌프 수리 — [E]로 물 채우기");
                    break;
            }
            RestoreWave(f.transform.position, 2.2f, 0.5f, false);
        }

        // ------------------------------------------------------------------ zone 2 sections
        public void OnFuseFixed(FuseBox f)
        {
            if (f.Section == 1) Progress.FuseMid = true; else Progress.FuseBack = true;
            World.LightSection(f.Section);
            AudioFX.I?.Chime();
            Hud.Toast(f.Section == 1 ? "가운데 불이 켜졌어요 — 크레인에 전기!" : "안쪽 불이 켜졌어요 — 선반이 움직여요!");
            Cam.Widen(3.2f, 2.5f, 6f);
        }

        public void OnWorkbenchOpened(Z2Workbench w, Vector3 drawerPos)
        {
            Progress.WorkbenchFixed = true;
            Vector3 right = w.transform.rotation * Vector3.forward;
            var a = World.CopperNode(drawerPos + right * 0.45f + Vector3.up * 0.05f, 1, 831);
            var b = World.CopperNode(drawerPos - right * 0.5f + Vector3.up * 0.05f, 1, 832);
            Popper.Pop(a.gameObject, 0.05f, true);
            Popper.Pop(b.gameObject, 0.2f);
            Hud.Toast("서랍 속에 구리 코일 2개!");
        }

        public void OnHiddenRevealed(string what)
        {
            AudioFX.I?.Chime();
            if (what == "crane") { Progress.CraneLowered = true; Hud.Toast("상자 안에 구리 코일!"); }
            else if (what == "shelf") { Progress.ShelfMoved = true; Hud.Toast("선반 뒤 숨은 공간이 드러났어요"); }
        }

        // ------------------------------------------------------------------ the core tree
        /// <summary>Restore "points" → tree stage 0..4. Everything the player brings back counts a little.</summary>
        public float TreePoints()
        {
            float pts = Progress.Bloomed + 0.5f * Progress.BloomedSmall + Progress.GardenFacilities
                        + (Progress.FountainRestored ? 2f : 0f) + 0.5f * Progress.SectionsLit + (Progress.SkylightRepaired ? 3f : 0f)
                        + 4f * World.Ground.Grid.RestoredFraction;
            return pts;
        }

        static readonly float[] TreeSteps = { 1.5f, 4f, 7f, 11f };

        public static int TreeStageFor(float pts)
        {
            int s = 0;
            while (s < TreeSteps.Length && pts >= TreeSteps[s]) s++;
            return s;
        }

        void TickTree(float dt)
        {
            if (World.Tree == null) return;
            treeT -= dt;
            if (treeT > 0f) return;
            treeT = 1f;
            int want = TreeStageFor(TreePoints());
            if (want > World.Tree.Stage && World.Tree.SetStage(want, capture))
            {
                if (!capture)
                {
                    AudioFX.I?.Chime();
                    Hud.Toast(want >= 4 ? "큰 나무에 씨앗 등불이 켜졌어요" : "큰 나무가 조금 더 푸르러졌어요");
                }
            }
        }

        // ------------------------------------------------------------------ helpers for the objective box
        /// <summary>"고철 2개 더 · 유리 1개 더" — only what is still missing (the bottom bar shows what you hold).</summary>
        string MoreText(Cost[] costs)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var m in Missing(costs))
            {
                if (sb.Length > 0) sb.Append(" · ");
                sb.Append(ResInfo.Short(m.Type)).Append(' ').Append(m.Amount).Append("개 더");
            }
            return sb.ToString();
        }

        DryPot NextPotToTend(bool needFeed)
        {
            DryPot best = null;
            float bd = float.MaxValue;
            foreach (var p in World.Pots)
            {
                if (p.Done) continue;
                if (needFeed && !(p.Stage == 2 && p.FeedReady)) continue;
                if (!needFeed && p.Stage >= 2) continue;
                float d = Vector3.Distance(p.transform.position, Robot.transform.position) + (p.Big ? 25f : 0f);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        void FirstZone2Look()
        {
            if (z2Widened) return;
            z2Widened = true;
            Cam.Widen(4.2f, 4f, 8f);
        }
    }
}
