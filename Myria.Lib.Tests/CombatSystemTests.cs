using Myria.Lib.Core.Systems;
using Xunit;

namespace Myria.Lib.Tests;

public class CombatSystemTests
{
    /// <summary>v0.3 revamp: damage = raw x K / (K + DEF), K = the attacker's attack value.</summary>
    [Fact]
    public void Mitigate_DefenseEqualToTheAttack_HalvesTheRawDamage()
    {
        Assert.Equal(100f, CombatSystem.Mitigate(200f, 100f, 100f), precision: 3);
        Assert.Equal(150f, CombatSystem.Mitigate(200f, 300f, 100f), precision: 3);   // DEF a third of the attack: -25%
    }

    [Fact]
    public void TryHit_AimEqualToEvasion_IsGuaranteedHit()
    {
        var attacker = new TestCombatant { TotalAim = 50 };
        var defender = new TestCombatant { TotalEvasion = 50 };

        // aim >= evasion is a guaranteed hit — repeat many times to prove it's not
        // merely a high-probability roll that happened to pass once.
        for (int i = 0; i < 100; i++)
            Assert.True(CombatSystem.TryHit(attacker, defender));
    }

    [Fact]
    public void TryHit_AimHigherThanEvasion_IsGuaranteedHit()
    {
        var attacker = new TestCombatant { TotalAim = 200 };
        var defender = new TestCombatant { TotalEvasion = 10 };

        for (int i = 0; i < 100; i++)
            Assert.True(CombatSystem.TryHit(attacker, defender));
    }

    [Fact]
    public void Mitigate_HugeDefense_NeverReachesZero()
    {
        Assert.True(CombatSystem.Mitigate(100f, 100f, 1_000_000f) > 0f);
    }

    [Fact]
    public void Mitigate_ZeroAttack_IsZeroRegardlessOfDefense()
    {
        Assert.Equal(0f, CombatSystem.Mitigate(100f, 0f, 100f));
    }

    [Fact]
    public void Mitigate_ZeroDefense_IsTheFullRawDamage()
    {
        Assert.Equal(150f, CombatSystem.Mitigate(150f, 100f, 0f), precision: 3);
    }

    [Fact]
    public void Mitigate_NothingAtAll_ReturnsZeroInsteadOfDividingByZero()
    {
        Assert.Equal(0f, CombatSystem.Mitigate(0f, 0f, 0f));
    }

    [Fact]
    public void CalculateDamage_GuaranteedHitNoBlockNoMagic_ReturnsTheFormula()
    {
        var attacker = new TestCombatant
        {
            TotalAim = 100,
            TotalPhysicalAttack = 100,
            TotalMagicAttack = 0,
        };
        var defender = new TestCombatant
        {
            TotalEvasion = 0,          // attacker's aim >= this, so always hits
            TotalPhysicalDefense = 100,
            TotalMagicDefense = 100,
            BlockChance = 0f,          // never blocks
        };

        // No weapon: raw = ATK + 1 = 101, K = ATK = 100, DEF 100 -> 101 x 100 / 200 = 50.5; the magic
        // side (no MATK) is 0; CalculateDamage takes the max of the two, then floors to int.
        int dmg = CombatSystem.CalculateDamage(attacker, defender);

        Assert.Equal(50, dmg);
    }

    [Fact]
    public void CalculateDamage_MissedAttack_ReturnsZero()
    {
        var attacker = new TestCombatant { TotalAim = 0, TotalPhysicalAttack = 999 };
        var defender = new TestCombatant { TotalEvasion = int.MaxValue, TotalPhysicalDefense = 1 };

        // aim (0) is never >= evasion (huge), and the resulting hitChance (0/huge) rounds to
        // ~0, so across many attempts this should never register as a hit.
        for (int i = 0; i < 50; i++)
            Assert.Equal(0, CombatSystem.CalculateDamage(attacker, defender));
    }

    [Fact]
    public void CalculateDamage_NeverReturnsLessThanOne_OnAHit()
    {
        // Guaranteed hit, but attack is tiny relative to defense — CalculateDamage still
        // floors at 1 rather than returning 0 for a landed hit.
        var attacker = new TestCombatant { TotalAim = 100, TotalPhysicalAttack = 1, TotalMagicAttack = 0 };
        var defender = new TestCombatant { TotalEvasion = 0, TotalPhysicalDefense = 1000, TotalMagicDefense = 1000, BlockChance = 0f };

        int dmg = CombatSystem.CalculateDamage(attacker, defender);
        Assert.True(dmg >= 1);
    }
}
