using MossBot;
using NUnit.Framework;
using UnityEngine;

public class CoreTests
{
    [Test]
    public void Inventory_StacksAndSlots()
    {
        var inv = new SlotInventory(4, 5);
        Assert.AreEqual(20, inv.Capacity);
        Assert.AreEqual(7, inv.Add(Res.Scrap, 7));
        Assert.AreEqual(7, inv.Count(Res.Scrap));
        Assert.AreEqual(10, inv.Add(Res.Glass, 50)); // scrap uses 2 slots (5+2), glass fills the other 2
        Assert.AreEqual(17, inv.TotalItems);
        Assert.IsFalse(inv.CanAdd(Res.Seed));
        Assert.AreEqual(3, inv.SpaceFor(Res.Scrap));
        inv.SetSlotCount(8);
        Assert.IsTrue(inv.CanAdd(Res.Seed));
    }

    [Test]
    public void Inventory_DumpIntoStorage()
    {
        var inv = new SlotInventory(4, 5);
        inv.Add(Res.Scrap, 3);
        inv.Add(Res.Seed, 2);
        var bag = new ResBag();
        Assert.AreEqual(5, inv.DumpInto(bag));
        Assert.AreEqual(0, inv.TotalItems);
        Assert.AreEqual(3, bag.Get(Res.Scrap));
        Assert.AreEqual(2, bag.Get(Res.Seed));
    }

    [Test]
    public void Crafting_PaysFromStorageCartBagAndTank()
    {
        var storage = new ResBag();
        storage.Add(Res.Scrap, 1);
        var bag = new SlotInventory(4, 5);
        bag.Add(Res.Scrap, 1);
        bag.Add(Res.Glass, 2);
        var cart = new SlotInventory(8, 5);
        cart.Add(Res.Scrap, 1);
        var tank = new WaterTank(10);
        tank.Add(3);
        var sprinkler = RecipeBook.Get("sprinkler");
        Assert.IsTrue(Crafting.CanAfford(sprinkler.Costs, storage, bag, cart, tank));
        Assert.IsTrue(Crafting.Pay(sprinkler.Costs, storage, bag, cart, tank));
        Assert.AreEqual(0, Crafting.Available(Res.Scrap, storage, bag, cart, tank));
        Assert.AreEqual(1, tank.Whole);
        Assert.IsFalse(Crafting.Pay(sprinkler.Costs, storage, bag, cart, tank));
    }

    [Test]
    public void Recipes_MatchDesignDoc()
    {
        void Check(string id, params int[] amounts)
        {
            var r = RecipeBook.Get(id);
            Assert.IsNotNull(r, id);
            Assert.AreEqual(amounts.Length, r.Costs.Length, id);
            for (int i = 0; i < amounts.Length; i++) Assert.AreEqual(amounts[i], r.Costs[i].Amount, id);
        }
        Check("sprinkler", 3, 2, 2);
        Check("pad", 4, 3);
        Check("beacon", 3, 1);
        Check("dew", 4, 2);
        Check("bag1", 4, 2);
        Check("bat1", 3, 3);
        Check("tank", 4, 3);
        Check("cart", 10, 4, 2);
        Assert.AreEqual(4, RecipeBook.FountainValve.Length);
        Assert.AreEqual("fountain", RecipeBook.Get("cart").NeedsFlag);
    }

    [Test]
    public void Zone2_StepChainAndLocks()
    {
        var p = new Progress { PrinterRepaired = true, SprinklerPlaced = true };
        Assert.AreEqual(Progress.Step.TendPot, p.Current(0, 0, false));
        p.PotCared = true;
        Assert.AreEqual(Progress.Step.FindMirror, p.Current(0, 0, false));
        p.MirrorFound = true;
        Assert.AreEqual(Progress.Step.FixReflector, p.Current(0, 0, false));
        p.ReflectorFixed = true;
        Assert.AreEqual(Progress.Step.WakePot, p.Current(0, 0, false));
        p.Bloomed = 1;
        Assert.AreEqual(Progress.Step.RestoreFountain, p.Current(0, 0, false));
        p.FountainRestored = true; p.CartBuilt = true;
        Assert.AreEqual(Progress.Step.ClimbSlope, p.Current(0, 0, false, 0, false, 0, 0));
        Assert.AreEqual(1, p.UnlockedZone);
        p.EnteredZone2 = true;
        Assert.AreEqual(2, p.UnlockedZone);
        Assert.AreEqual(Progress.Step.LightSections, p.Current(0, 0, false, 5, false, 0, 0));
        p.FuseMid = true;
        Assert.AreEqual(Progress.Step.LightSections, p.Current(0, 0, false, 5, false, 0, 0));
        p.FuseBack = true;
        Assert.AreEqual(Progress.Step.CollectCopper, p.Current(0, 0, false, 1, false, 0, 0));
        Assert.AreEqual(Progress.Step.BuildProcessor, p.Current(0, 0, false, 2, false, 0, 0));
        p.ProcessorPlaced = true;
        Assert.AreEqual(Progress.Step.MakeParts, p.Current(0, 0, false, 0, false, 4, 1));
        Assert.AreEqual(Progress.Step.RepairSkylight, p.Current(0, 0, false, 0, false, 4, 2));
        Assert.IsFalse(p.Has(RecipeBook.Get("boat").NeedsFlag));
        p.SkylightRepaired = true;
        Assert.AreEqual(Progress.Step.CraftBoat, p.Current(0, 0, false, 0, false, 0, 0));
        Assert.AreEqual(2, RecipeBook.Get("processor").Zone);
        Assert.AreEqual("skylight", RecipeBook.Get("boat").NeedsFlag);
        Assert.AreEqual("boat", RecipeBook.Get("winch").NeedsFlag);
        Assert.AreEqual(Res.AlloyPlate, RecipeBook.Product(RecipeBook.Get("alloy")));
        Assert.AreEqual(Res.PrecisionMotor, RecipeBook.Product(RecipeBook.Get("motor")));
    }

    [Test]
    public void Zone3_LockChain()
    {
        var p = new Progress
        {
            PrinterRepaired = true, SprinklerPlaced = true, PotCared = true, MirrorFound = true, ReflectorFixed = true,
            Bloomed = 1, FountainRestored = true, CartBuilt = true, EnteredZone2 = true, FuseMid = true, FuseBack = true,
            ProcessorPlaced = true
        };
        var boat = RecipeBook.Get("boat");
        var winch = RecipeBook.Get("winch");
        // boat: zone-2 recipe, but needs the skylight
        Assert.IsTrue(RecipeBook.Open(boat, p));
        Assert.IsFalse(p.Has(boat.NeedsFlag));
        Assert.IsFalse(p.Z3DoorMayOpen);
        p.SkylightRepaired = true;
        Assert.IsTrue(p.Has(boat.NeedsFlag));
        Assert.IsFalse(p.Z3DoorMayOpen, "door must stay shut without a boat");
        Assert.AreEqual(Progress.Step.CraftBoat, p.Current(0, 0, false, 0, false, 9, 9, 9));
        // zone-3 recipes stay hidden until Zone 3 is entered
        Assert.IsFalse(RecipeBook.Open(winch, p));
        Assert.IsFalse(RecipeBook.Open(RecipeBook.Get("biocell"), p));
        Assert.IsFalse(RecipeBook.Open(RecipeBook.Get("bat2"), p));
        p.Crafted.Add("boat");
        Assert.IsTrue(p.Z3DoorMayOpen);
        Assert.AreEqual(Progress.Step.EnterZone3, p.Current(0, 0, false, 0, false, 0, 0));
        p.EnteredZone3 = true;
        Assert.AreEqual(3, p.UnlockedZone);
        Assert.IsTrue(RecipeBook.Open(winch, p));
        Assert.IsTrue(p.Has(winch.NeedsFlag));
        Assert.IsTrue(RecipeBook.Open(RecipeBook.Get("biocell"), p));
        Assert.IsTrue(RecipeBook.Open(RecipeBook.Get("bat2"), p));
        // Zone 4 content stays locked, incubator not in this build
        Assert.IsFalse(RecipeBook.Open(RecipeBook.Get("drone"), p));
        Assert.IsFalse(p.Has(RecipeBook.Get("drone").NeedsFlag));
        Assert.IsFalse(RecipeBook.Open(RecipeBook.Get("incubator"), p));
        Assert.AreEqual(Progress.Step.FixStation, p.Current(0, 0, false, 0, false, 0, 0));
        p.StationFixed = true;
        // ① hose
        Assert.AreEqual(Progress.Step.ClearDrain, p.Current(0, 0, false, 0, false, 0, 0));
        p.DrainCleared = true;
        Assert.AreEqual(Progress.Step.PatchHose, p.Current(0, 0, false, 0, false, 0, 0));
        p.HosePatched = true;
        Assert.AreEqual(Progress.Step.OpenTap, p.Current(0, 0, false, 0, false, 0, 0));
        p.HoseOpen = true;
        // ② can channel
        Assert.AreEqual(Progress.Step.ClearChannels, p.Current(0, 0, false, 0, false, 0, 0));
        p.ClogA = p.SeamA = true;
        Assert.AreEqual(Progress.Step.ClearChannels, p.Current(0, 0, false, 0, false, 0, 0));
        p.ClogB = p.SeamB = true;
        Assert.AreEqual(Progress.Step.OpenSluice, p.Current(0, 0, false, 0, false, 0, 0));
        p.SluiceOpen = true;
        Assert.IsFalse(p.PumpPrepared);
        // ③ filter (winch first)
        Assert.AreEqual(Progress.Step.CraftWinch, p.Current(0, 0, false, 0, false, 0, 0));
        p.Crafted.Add("winch");
        Assert.AreEqual(Progress.Step.ClearDebris, p.Current(0, 0, false, 0, false, 0, 0));
        p.DebrisCleared = 3;
        Assert.AreEqual(Progress.Step.FindScreen, p.Current(0, 0, false, 0, false, 0, 0));
        p.ScreenFound = true;
        Assert.AreEqual(Progress.Step.FixFilter, p.Current(0, 0, false, 0, false, 0, 0));
        p.FilterFixed = true;
        Assert.IsTrue(p.PumpPrepared);
        // ④ pump
        Assert.AreEqual(Progress.Step.PrimePump, p.Current(0, 0, false, 0, false, 5, 3, 1));
        p.PumpPrimed = true;
        Assert.AreEqual(Progress.Step.PumpParts, p.Current(0, 0, false, 0, false, 5, 3, 0));
        Assert.AreEqual(Progress.Step.RepairPump, p.Current(0, 0, false, 0, false, 5, 3, 1));
        p.PumpRestored = true;
        Assert.AreEqual(Progress.Step.OpenMainValve, p.Current(0, 0, false, 0, false, 0, 0));
        p.PondPurified = true;
        Assert.AreEqual(Progress.Step.Done, p.Current(0, 0, false, 0, false, 0, 0));
        Assert.AreEqual(Progress.PondTasks, p.PondTasksDone);
        Assert.IsFalse(RecipeBook.Open(RecipeBook.Get("drone"), p), "Zone 4 stays locked after the pump");
        // exact pump cost from the design doc
        var pc = RecipeBook.PondPump;
        Assert.AreEqual(4, pc.Length);
        Assert.AreEqual(Res.AlloyPlate, pc[0].Type); Assert.AreEqual(5, pc[0].Amount);
        Assert.AreEqual(Res.PrecisionMotor, pc[1].Type); Assert.AreEqual(3, pc[1].Amount);
        Assert.AreEqual(Res.Water, pc[2].Type); Assert.AreEqual(8, pc[2].Amount);
        Assert.AreEqual(Res.BioCell, pc[3].Type); Assert.AreEqual(1, pc[3].Amount);
    }

    [Test]
    public void Battery_DrainFillCapacity()
    {
        var b = new Battery(100f);
        b.Drain(2.5f * 10f);
        Assert.AreEqual(0.75f, b.Fraction, 1e-4f);
        b.Fill(1000f);
        Assert.AreEqual(1f, b.Fraction, 1e-4f);
        b.SetCapacity(180f);
        Assert.AreEqual(180f, b.Capacity, 1e-4f);
        b.Drain(500f);
        Assert.IsTrue(b.Empty);
        var t = new WaterTank(10);
        t.Add(12f);
        Assert.IsTrue(t.Full);
        Assert.IsTrue(t.TryUse(4f));
        Assert.AreEqual(6, t.Whole);
    }

    [Test]
    public void RestoreGrid_ScheduleAndTick()
    {
        var g = new RestoreGrid(40, 2f, new Vector2(-40f, -40f));
        var tiles = g.Schedule(Vector3.zero, 8f, 2.5f, 0f);
        Assert.Greater(tiles.Count, 40);
        Assert.Less(tiles.Count, 70);
        var dirty = new System.Collections.Generic.HashSet<int>();
        g.Tick(0.7f, dirty);
        Assert.Greater(g.LevelAt(new Vector3(0.5f, 0, 0.5f)), 0f);
        g.Tick(10f, dirty);
        Assert.AreEqual(1f, g.LevelAt(new Vector3(0.5f, 0, 0.5f)), 1e-4f);
        Assert.AreEqual(0f, g.LevelAt(new Vector3(30f, 0, 30f)), 1e-4f);
        Assert.Greater(dirty.Count, 0);
        // already restored tiles are not rescheduled
        Assert.AreEqual(0, g.Schedule(Vector3.zero, 4f, 1f, 11f).Count);
        g.SetAll(1f);
        Assert.AreEqual(1f, g.RestoredFraction, 1e-4f);
    }
}
