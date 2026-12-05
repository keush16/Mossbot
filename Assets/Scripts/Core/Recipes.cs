using System.Collections.Generic;
using System.Text;

namespace MossBot
{
    public enum RecipeKind { Machine, Upgrade, Vehicle, Module, Part }

    public class Recipe
    {
        public string Id;
        public string Name;
        public string Desc;
        public RecipeKind Kind;
        public Cost[] Costs;
        public int Zone = 1;          // zone in which the recipe unlocks (prototype = Zone 1 only)
        public string NeedsFlag;      // extra unlock condition inside Zone 1 (e.g. "fountain")
        public string LockText;
        public float PrintTime = 1.6f;
        public bool OneShot;          // upgrades / vehicles can be made once

        public string CostText()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Costs.Length; i++)
            {
                if (i > 0) sb.Append("  ");
                sb.Append(Costs[i].ToString());
            }
            return sb.ToString();
        }
    }

    /// <summary>Every recipe from 상세 기획서 §1–2. Zone 2+ entries are shown locked in the prototype.</summary>
    public static class RecipeBook
    {
        public static readonly List<Recipe> All = new List<Recipe>();
        public static readonly Cost[] PrinterRepair = { new Cost(Res.Scrap, 2) };
        public static readonly Cost[] FountainValve =
            { new Cost(Res.Scrap, 6), new Cost(Res.Glass, 2), new Cost(Res.Water, 4), new Cost(Res.Seed, 3) };
        /// <summary>Zone 3 central water pump (GDD: 강화 판금×5, 정밀 모터×3, 이슬×8, 바이오 셀×1).</summary>
        public static readonly Cost[] PondPump =
            { new Cost(Res.AlloyPlate, 5), new Cost(Res.PrecisionMotor, 3), new Cost(Res.Water, 8), new Cost(Res.BioCell, 1) };
        // Zone 3 small repairs (staged, cheap: the pump is the big one)
        public static readonly Cost[] Z3Station = { new Cost(Res.Scrap, 3), new Cost(Res.Glass, 2) };
        public static readonly Cost[] ChannelSeam = { new Cost(Res.Scrap, 1), new Cost(Res.Glass, 1) };
        public static readonly Cost[] PondFilter = { new Cost(Res.Scrap, 2), new Cost(Res.Glass, 1) };
        public static readonly Cost[] HosePatch = { new Cost(Res.Scrap, 2) };

        static RecipeBook()
        {
            // 2-2. 거점 및 야외 기계
            Add("sprinkler", "자동 스프링클러", "반경 8m 토양 영구 복원 + 꽃 개화", RecipeKind.Machine, 1,
                C(Res.Scrap, 3), C(Res.Glass, 2), C(Res.Water, 2));
            Add("pad", "태양광 충전 패드", "로봇 고속 충전 (+25/초), 귀환 지점", RecipeKind.Machine, 1,
                C(Res.Scrap, 4), C(Res.Glass, 3));
            Add("beacon", "야외 충전 비콘", "야외 소형 충전소 (+12/초), 귀환 지점", RecipeKind.Machine, 1,
                C(Res.Scrap, 3), C(Res.Glass, 1));
            Add("dew", "빗물 집수기", "45초마다 이슬 1 자동 생산 (최대 5)", RecipeKind.Machine, 1,
                C(Res.Scrap, 4), C(Res.Glass, 2));
            Add("processor", "부품 가공기", "원자재 → 가공품 3종 제작", RecipeKind.Machine, 2,
                C(Res.Scrap, 6), C(Res.Glass, 3), C(Res.Copper, 2)).OneShot = true;
            var inc = Add("incubator", "씨앗 배양기", "이슬을 소비해 건조 씨앗 2배 증식", RecipeKind.Machine, 3,
                C(Res.Glass, 4), C(Res.Water, 3), C(Res.Seed, 2));
            inc.NeedsFlag = Later;
            inc.LockText = "아직 준비 중";

            // 2-1. 로봇 본체 업그레이드
            Add("bag1", "배낭 확장 Lv.1", "화물 슬롯 4 → 8칸", RecipeKind.Upgrade, 1, C(Res.Scrap, 4), C(Res.Glass, 2)).OneShot = true;
            Add("bat1", "배터리 팩 Lv.1", "배터리 용량 100 → 180", RecipeKind.Upgrade, 1, C(Res.Scrap, 3), C(Res.Glass, 3)).OneShot = true;
            Add("tank", "대용량 물탱크", "물 저장량 10 → 25", RecipeKind.Upgrade, 1, C(Res.Glass, 4), C(Res.Water, 3)).OneShot = true;
            Add("magnet", "자석 멀티툴 강화", "채집 속도 2배 + 대형 고철 분해", RecipeKind.Upgrade, 2, C(Res.Scrap, 5), C(Res.Copper, 1)).OneShot = true;
            Add("bag2", "배낭 확장 Lv.2", "화물 슬롯 8 → 12칸", RecipeKind.Upgrade, 2, C(Res.AlloyPlate, 2), C(Res.Copper, 2)).OneShot = true;
            Add("bat2", "배터리 팩 Lv.2", "배터리 용량 180 → 300", RecipeKind.Upgrade, 3, C(Res.PrecisionMotor, 1), C(Res.BioCell, 1)).OneShot = true;

            // 2-3. 탈것 3단계 & 모듈
            var cart = Add("cart", "Tier 1 태엽 화물 카트", "속도 2배, 적재함 8칸, 자갈길·경사로 돌파", RecipeKind.Vehicle, 1,
                C(Res.Scrap, 10), C(Res.Glass, 4), C(Res.Seed, 2));
            cart.OneShot = true;
            cart.NeedsFlag = "fountain";
            cart.LockText = "분수대 복원 후 해금";
            cart.PrintTime = 2.6f;
            Add("cartbed", "카트 확장 적재함", "카트 적재함 8 → 16칸", RecipeKind.Module, 2, C(Res.AlloyPlate, 3), C(Res.Copper, 2)).OneShot = true;
            var boat = Add("boat", "Tier 2 나뭇잎 수륙양용 보트", "지상+수면 주행, 연못 횡단", RecipeKind.Vehicle, 2,
                C(Res.AlloyPlate, 4), C(Res.PrecisionMotor, 2), C(Res.Glass, 4));
            boat.OneShot = true;
            boat.NeedsFlag = "skylight";
            boat.LockText = "천창 복원 후 해금";
            boat.PrintTime = 3f;
            var winch = Add("winch", "수중 인양 집게", "연못 바닥 호박 수지·구리 채집", RecipeKind.Module, 3, C(Res.AlloyPlate, 2), C(Res.PrecisionMotor, 1));
            winch.OneShot = true;
            winch.NeedsFlag = "boat";
            winch.LockText = "보트가 있어야 해요";
            var drone = Add("drone", "Tier 3 잠자리 호버 드론", "수직 부양 + 활공, 상승기류 탑승", RecipeKind.Vehicle, 3,
                C(Res.AlloyPlate, 4), C(Res.PrecisionMotor, 3), C(Res.BioCell, 3));
            drone.OneShot = true;
            drone.NeedsFlag = Zone4;
            drone.LockText = "Zone 4 — 아직 잠겨 있어요";

            // 가공품 (부품 가공기)
            Add("alloy", "강화 판금", "중·후반 기계, 탈것 차체", RecipeKind.Part, 2, C(Res.Scrap, 3)).PrintTime = 3f;
            Add("motor", "정밀 모터", "보트·호버 엔진, 대형 설비 수리", RecipeKind.Part, 2, C(Res.Scrap, 2), C(Res.Copper, 2)).PrintTime = 5f;
            Add("biocell", "바이오 셀", "대용량 배터리, 호버 코어, 최종 나무", RecipeKind.Part, 3, C(Res.Glass, 2), C(Res.Amber, 2)).PrintTime = 6f;
        }

        /// <summary>Flag for Zone 2 recipes that belong to the later part of the zone (not in this build yet).</summary>
        public const string Later = "z2late";
        /// <summary>Flag for Zone 4 content (hover drone): never set in this build.</summary>
        public const string Zone4 = "z4";

        /// <summary>Recipe is listed as available (it may still wait on its NeedsFlag, shown as 잠김).</summary>
        public static bool Open(Recipe r, Progress p) => r.Zone <= p.UnlockedZone && r.NeedsFlag != Later && r.NeedsFlag != Zone4;

        /// <summary>Item made by a part recipe (부품 가공기).</summary>
        public static Res Product(Recipe r)
        {
            switch (r.Id)
            {
                case "alloy": return Res.AlloyPlate;
                case "motor": return Res.PrecisionMotor;
                default: return Res.BioCell;
            }
        }

        static Cost C(Res r, int n) => new Cost(r, n);

        static Recipe Add(string id, string name, string desc, RecipeKind kind, int zone, params Cost[] costs)
        {
            var r = new Recipe { Id = id, Name = name, Desc = desc, Kind = kind, Zone = zone, Costs = costs };
            if (zone > 1) r.LockText = "Zone " + zone + "에서 해금";
            All.Add(r);
            return r;
        }

        public static Recipe Get(string id)
        {
            foreach (var r in All) if (r.Id == id) return r;
            return null;
        }
    }

    /// <summary>Pays costs from base storage, then the cart, then the backpack; water comes from the tank.</summary>
    public static class Crafting
    {
        public static int Available(Res r, ResBag storage, SlotInventory bag, SlotInventory cart, WaterTank tank, SlotInventory cart2 = null)
        {
            if (r == Res.Water) return tank != null ? tank.Whole : 0;
            int n = 0;
            if (storage != null) n += storage.Get(r);
            if (bag != null) n += bag.Count(r);
            if (cart != null) n += cart.Count(r);
            if (cart2 != null) n += cart2.Count(r);
            return n;
        }

        public static List<Cost> Missing(Cost[] costs, ResBag storage, SlotInventory bag, SlotInventory cart, WaterTank tank, SlotInventory cart2 = null)
        {
            var miss = new List<Cost>();
            foreach (var c in costs)
            {
                int have = Available(c.Type, storage, bag, cart, tank, cart2);
                if (have < c.Amount) miss.Add(new Cost(c.Type, c.Amount - have));
            }
            return miss;
        }

        public static bool CanAfford(Cost[] costs, ResBag storage, SlotInventory bag, SlotInventory cart, WaterTank tank, SlotInventory cart2 = null)
            => Missing(costs, storage, bag, cart, tank, cart2).Count == 0;

        public static bool Pay(Cost[] costs, ResBag storage, SlotInventory bag, SlotInventory cart, WaterTank tank, SlotInventory cart2 = null)
        {
            if (!CanAfford(costs, storage, bag, cart, tank, cart2)) return false;
            foreach (var c in costs)
            {
                if (c.Type == Res.Water)
                {
                    tank.TryUse(c.Amount);
                    continue;
                }
                int left = c.Amount;
                if (storage != null) left -= storage.Take(c.Type, left);
                if (left > 0 && cart != null) left -= cart.Take(c.Type, left);
                if (left > 0 && cart2 != null) left -= cart2.Take(c.Type, left);
                if (left > 0 && bag != null) left -= bag.Take(c.Type, left);
            }
            return true;
        }

        public static string MissingText(List<Cost> miss)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < miss.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(ResInfo.Short(miss[i].Type)).Append(' ').Append(miss[i].Amount).Append("개");
            }
            return sb.ToString();
        }
    }
}
