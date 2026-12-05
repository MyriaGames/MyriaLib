using Myria.Lib.Core.Entities.Characters;
using Myria.Lib.Core.Entities.Items;
using Myria.Lib.Core.Services.Builder;
using Myria.Lib.Core.Systems.Enums;
using Xunit;

namespace Myria.Lib.Tests;

/// <summary>
/// v0.3 class rework: weapons have a kind (sword, shield, tome, ...) and each class lists the kinds it may
/// hold in the main hand and in the off hand. A one-handed kind allowed in the off hand can be dual wielded.
/// </summary>
public class WeaponTypeTests
{
    private const string Tank  = "WeaponTestTank";    // sword or hammer + shield
    private const string Duals = "WeaponTestDuals";   // a sword in each hand
    private const string Axes  = "WeaponTestAxes";    // axe or greataxe, axe in the off hand
    private const string Plain = "WeaponTestPlain";   // no weapon rules: AllowedClasses decide

    private static void WithClasses(Action test)
    {
        var snapshot = ClassProfile.All.Values.ToList();
        var extra = new List<ClassProfile>
        {
            new() { Class = Tank,  MainHand = { "sword", "hammer" }, OffHand = { "shield" } },
            new() { Class = Duals, MainHand = { "sword" },           OffHand = { "sword" } },
            new() { Class = Axes,  MainHand = { "axe", "greataxe" }, OffHand = { "axe" } },
            new() { Class = Plain },
        };
        try
        {
            ClassProfile.Load(snapshot.Where(p => extra.All(e => e.Class != p.Class)).Concat(extra).ToList());
            test();
        }
        finally
        {
            ClassProfile.Load(snapshot);
        }
    }

    private static Character Make(string cls)
    {
        var c = TestHelpers.CreateCharacter();
        c.Class = cls;
        return c;
    }

    private static EquipmentItem Piece(string id, string slot, string? kind, bool twoHanded = false, params string[] allowed) => new()
    {
        Id = id, Name = id, SlotType = slot, WeaponType = kind, TwoHanded = twoHanded, AllowedClasses = allowed.ToList(),
    };

    private static EquipmentItem InBag(Character c, EquipmentItem item)
    {
        c.Inventory.AddItem(item, c);
        return item;
    }

    [Fact]
    public void WeaponRules_DecideFit_NotAllowedClasses()
    {
        WithClasses(() =>
        {
            var tank = Make(Tank);
            Assert.True(Piece("s", EquipmentType.Weapon, "sword").FitsClass(tank));
            Assert.True(Piece("h", EquipmentType.Weapon, "hammer").FitsClass(tank));
            Assert.True(Piece("sh", EquipmentType.OffHand, "shield").FitsClass(tank));
            // Listed in AllowedClasses, but the class doesn't hold daggers or tomes.
            Assert.False(Piece("d", EquipmentType.Weapon, "dagger", false, Tank).FitsClass(tank));
            Assert.False(Piece("t", EquipmentType.OffHand, "tome", false, Tank).FitsClass(tank));
        });
    }

    [Fact]
    public void ClassWithoutRules_FallsBackToAllowedClasses()
    {
        WithClasses(() =>
        {
            var plain = Make(Plain);
            Assert.True(Piece("d", EquipmentType.Weapon, "dagger", false, Plain).FitsClass(plain));
            Assert.False(Piece("d2", EquipmentType.Weapon, "dagger", false, "Other").FitsClass(plain));
        });
    }

    [Fact]
    public void DualWield_SecondSwordGoesIntoTheOffHand()
    {
        WithClasses(() =>
        {
            var c = Make(Duals);
            var first = InBag(c, Piece("sword_a", EquipmentType.Weapon, "sword"));
            var second = InBag(c, Piece("sword_b", EquipmentType.Weapon, "sword"));
            Assert.Equal(new[] { EquipmentType.Weapon, EquipmentType.OffHand }, c.EquipSlotsFor(first));

            Assert.True(c.Inventory.SwapEquipment(first, c, out _));
            Assert.True(c.Inventory.SwapEquipment(second, c, out _));
            Assert.Same(first, c.WeaponSlot);
            Assert.Same(second, c.OffHandSlot);
        });
    }

    [Fact]
    public void TankCantDualWield_ASecondSwordReplacesTheFirst()
    {
        WithClasses(() =>
        {
            var c = Make(Tank);
            var first = InBag(c, Piece("sword_a", EquipmentType.Weapon, "sword"));
            var second = InBag(c, Piece("sword_b", EquipmentType.Weapon, "sword"));
            Assert.Equal(new[] { EquipmentType.Weapon }, c.EquipSlotsFor(second));

            Assert.True(c.Inventory.SwapEquipment(first, c, out _));
            Assert.True(c.Inventory.SwapEquipment(second, c, out _));
            Assert.Same(second, c.WeaponSlot);
            Assert.Null(c.OffHandSlot);
            Assert.Contains(first, c.Inventory.Items);
            Assert.False(c.Inventory.SwapEquipment(first, c, EquipmentType.OffHand, out _));
        });
    }

    [Fact]
    public void TwoHander_BlocksAnOffHandWeapon_AndPushesItOut()
    {
        WithClasses(() =>
        {
            var c = Make(Axes);
            var axeA = InBag(c, Piece("axe_a", EquipmentType.Weapon, "axe"));
            var axeB = InBag(c, Piece("axe_b", EquipmentType.Weapon, "axe"));
            var great = InBag(c, Piece("great", EquipmentType.Weapon, "greataxe", twoHanded: true));
            Assert.Equal(new[] { EquipmentType.Weapon }, c.EquipSlotsFor(great));

            Assert.True(c.Inventory.SwapEquipment(axeA, c, out _));
            Assert.True(c.Inventory.SwapEquipment(axeB, c, out _));
            Assert.Same(axeB, c.OffHandSlot);

            Assert.True(c.Inventory.SwapEquipment(great, c, out _));
            Assert.Same(great, c.WeaponSlot);
            Assert.Null(c.OffHandSlot);
            Assert.Contains(axeA, c.Inventory.Items);
            Assert.Contains(axeB, c.Inventory.Items);

            Assert.False(c.Inventory.SwapEquipment(axeA, c, EquipmentType.OffHand, out var reason));
            Assert.NotNull(reason);
        });
    }
}

[Collection("GameData")]
public class WeaponTypeDataTests
{
    public WeaponTypeDataTests(GameDataFixture _) { }

    [Fact]
    public void ItemData_WeaponsAndOffHands_HaveKnownKinds()
    {
        var untyped = new List<string>();
        foreach (var id in ItemFactory.AllItemIds())
        {
            if (ItemFactory.CreateItem(id) is not EquipmentItem e) continue;
            if (e.SlotType != EquipmentType.Weapon && e.SlotType != EquipmentType.OffHand) continue;
            if (e.WeaponType is null) { untyped.Add(id); continue; }
            Assert.Contains(e.WeaponType, WeaponType.All);
        }
        // Left for the item pass of the class rework.
        Assert.Equal(new[] { "mages_tome", "starter_gauntlets" }, untyped.OrderBy(x => x));
    }
}
