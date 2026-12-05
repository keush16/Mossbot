using System.Collections.Generic;

namespace MossBot
{
    /// <summary>
    /// Progress flags and the objective chain.
    /// Zone 1: 나사 → 프린터 → 물 → 스프링클러 → 화분 돌보기(물·흙/가지/그늘) → 협곡의 거울 조각 → 햇빛 반사판 → 화분 깨우기
    ///         → 분수대 → 카트 → 경사로.
    /// Zone 2 〈공구 창고〉: 구역 불 켜기(퓨즈함 2) → 구리 → 부품 가공기 → 판금·모터 → 천창.
    /// Zone 3 〈물뿌리개 연못〉 물길 복원: 나뭇잎 보트 → 문 열림·진입 → 충전소
    ///         → ① 정원 호스(배수구 거름망 자석 · 호스 수리 · 수도꼭지 [E]) → ② 깡통 수로(찌꺼기 + 이음매 ×2 · 자 수문 [E])
    ///         → ③ 여과기(인양 집게 · 부유물 3 자석 · 바닥의 거름망 · 여과기 수리)
    ///         → ④ 펌프(마중물 물뿌리개 · 판금5·모터3·바이오셀1 · 펌프 수리 · 메인 밸브 [E]) → 연못 정화.
    /// </summary>
    public class Progress
    {
        public bool PrinterRepaired, SprinklerPlaced, FountainRestored, CartBuilt, ReachedExit;
        public bool VisitedCanyon, GotWater;
        // staged pot care (Zone 1)
        public bool PotCared, MirrorFound, ReflectorFixed, CompostFixed, PumpFixed;
        // Zone 2
        public bool EnteredZone2, ProcessorPlaced, SkylightRepaired;
        public bool FuseMid, FuseBack, WorkbenchFixed, CraneLowered, ShelfMoved, ChainOiled;
        // Zone 3
        public bool Z3DoorOpen, EnteredZone3, StationFixed, ScreenFound, ClogA, ClogB, SeamA, SeamB, FilterFixed, PumpRestored;
        // Zone 3 water-flow restoration
        public bool DrainCleared, HosePatched, HoseOpen, SluiceOpen, PumpPrimed, PondPurified;
        public int DebrisCleared;
        public int AmberDredged;
        public readonly HashSet<string> Crafted = new HashSet<string>();
        /// <summary>Pots in full bloom / pots that bloomed late and small (big pots left half-cared).</summary>
        public int Bloomed, BloomedSmall;

        public int BloomedAny => Bloomed + BloomedSmall;
        public bool PotWoken => BloomedAny > 0;
        public int SectionsLit => (FuseMid ? 1 : 0) + (FuseBack ? 1 : 0);
        public int GardenFacilities => (ReflectorFixed ? 1 : 0) + (CompostFixed ? 1 : 0) + (PumpFixed ? 1 : 0);
        public int ChannelsFixed => (SeamA ? 1 : 0) + (SeamB ? 1 : 0);
        /// <summary>GDD: Zone 3 opens after the skylight, once the leaf boat exists.</summary>
        public bool Z3DoorMayOpen => SkylightRepaired && Crafted.Contains("boat");
        /// <summary>The pump runs only with water able to flow: the hose, both can channels through the sluice, and the filter.</summary>
        public bool PumpPrepared => HoseOpen && ChannelsFixed >= 2 && SluiceOpen && FilterFixed;
        /// <summary>Flow segments done (0..4) and the pond restoration count for the HUD pill.</summary>
        public int FlowSegments => (HoseOpen ? 1 : 0) + (SluiceOpen ? 1 : 0) + (FilterFixed ? 1 : 0) + (PondPurified ? 1 : 0);
        public const int PondTasks = 17;
        public int PondTasksDone => (StationFixed ? 1 : 0) + (DrainCleared ? 1 : 0) + (HosePatched ? 1 : 0) + (HoseOpen ? 1 : 0)
            + (ClogA ? 1 : 0) + (ClogB ? 1 : 0) + (SeamA ? 1 : 0) + (SeamB ? 1 : 0) + (SluiceOpen ? 1 : 0)
            + System.Math.Min(3, DebrisCleared) + (ScreenFound ? 1 : 0) + (FilterFixed ? 1 : 0) + (PumpPrimed ? 1 : 0) + (PumpRestored ? 1 : 0) + (PondPurified ? 1 : 0);

        /// <summary>Highest zone whose printer recipes are unlocked.</summary>
        public int UnlockedZone => EnteredZone3 ? 3 : EnteredZone2 ? 2 : 1;

        public bool Has(string flag)
        {
            if (string.IsNullOrEmpty(flag)) return true;
            if (flag == "fountain") return FountainRestored;
            if (flag == "printer") return PrinterRepaired;
            if (flag == "zone2") return EnteredZone2;
            if (flag == "processor") return ProcessorPlaced;
            if (flag == "skylight") return SkylightRepaired;
            if (flag == "zone3") return EnteredZone3;
            if (flag == "pump") return PumpRestored;
            return Crafted.Contains(flag);
        }

        public enum Step
        {
            CollectScrap, RepairPrinter, GetWater, CraftSprinkler,
            TendPot, FindMirror, FixReflector, WakePot,
            RestoreFountain, CraftCart, ClimbSlope,
            LightSections, CollectCopper, BuildProcessor, MakeParts, RepairSkylight,
            CraftBoat, EnterZone3, FixStation,
            ClearDrain, PatchHose, OpenTap,
            ClearChannels, OpenSluice,
            CraftWinch, ClearDebris, FindScreen, FixFilter,
            PrimePump, PumpParts, RepairPump, OpenMainValve, Done
        }

        public Step Current(int scrapHave, int waterHave, bool sprinklerInHand)
            => Current(scrapHave, waterHave, sprinklerInHand, 0, false, 0, 0);

        public Step Current(int scrapHave, int waterHave, bool sprinklerInHand, int copperHave, bool processorPending, int plates, int motors, int bioCells = 0)
        {
            if (!PrinterRepaired) return scrapHave >= 2 ? Step.RepairPrinter : Step.CollectScrap;
            if (!SprinklerPlaced) return (waterHave >= 2 || sprinklerInHand) ? Step.CraftSprinkler : Step.GetWater;
            if (!PotWoken)
            {
                if (!PotCared) return Step.TendPot;
                if (!MirrorFound && !ReflectorFixed) return Step.FindMirror;
                if (!ReflectorFixed) return Step.FixReflector;
                return Step.WakePot;
            }
            if (!FountainRestored) return Step.RestoreFountain;
            if (!CartBuilt) return Step.CraftCart;
            if (!EnteredZone2) return Step.ClimbSlope;
            if (SectionsLit < 2) return Step.LightSections;
            if (!ProcessorPlaced) return (copperHave >= 2 || processorPending) ? Step.BuildProcessor : Step.CollectCopper;
            if (!SkylightRepaired) return (plates >= 4 && motors >= 2) ? Step.RepairSkylight : Step.MakeParts;
            if (!Crafted.Contains("boat")) return Step.CraftBoat;
            if (!EnteredZone3) return Step.EnterZone3;
            if (!StationFixed && !Crafted.Contains("winch")) return Step.FixStation;
            // ① hose
            if (!HoseOpen)
            {
                if (!DrainCleared) return Step.ClearDrain;
                if (!HosePatched) return Step.PatchHose;
                return Step.OpenTap;
            }
            // ② can channel
            if (ChannelsFixed < 2) return Step.ClearChannels;
            if (!SluiceOpen) return Step.OpenSluice;
            // ③ filter
            if (!FilterFixed)
            {
                if (!Crafted.Contains("winch")) return Step.CraftWinch;
                if (DebrisCleared < 3) return Step.ClearDebris;
                if (!ScreenFound) return Step.FindScreen;
                return Step.FixFilter;
            }
            // ④ pump
            if (!PumpPrimed) return Step.PrimePump;
            if (!PumpRestored) return (plates >= 5 && motors >= 3 && bioCells >= 1) ? Step.RepairPump : Step.PumpParts;
            if (!PondPurified) return Step.OpenMainValve;
            return Step.Done;
        }
    }
}
