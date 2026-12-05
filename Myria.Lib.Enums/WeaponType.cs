namespace Myria.Lib.Core.Systems.Enums
{
    /// <summary>
    /// Weapon kinds (v0.3 class rework, user decision 2026-12-05). A weapon or off-hand piece names its
    /// kind in item data (<c>"WeaponType": "sword"</c>); each class lists the kinds it may hold in the
    /// main hand and in the off hand (ClassProfile.MainHand/OffHand). A one-handed weapon whose kind a
    /// class may hold in the off hand can be worn there too - that is dual wielding (two swords, two
    /// daggers, two axes). Stored and compared as lower-case strings; mods may add their own kinds.
    /// </summary>
    public static class WeaponType
    {
        public const string Sword      = "sword";       // 1H
        /// <summary>A one-handed sword that channels the wielder's magic (MATK/INT): the Souls Knight's, one in each hand.</summary>
        public const string Soulblade  = "soulblade";   // 1H
        public const string Hammer     = "hammer";      // 1H
        public const string Greatsword = "greatsword";  // 2H
        public const string Dagger     = "dagger";      // 1H
        public const string Katana     = "katana";      // 2H
        public const string Bow        = "bow";         // 2H
        public const string Crossbow   = "crossbow";    // 2H
        public const string Axe        = "axe";         // 1H
        public const string Greataxe   = "greataxe";    // 2H
        public const string Lance      = "lance";       // 1H, with a shield
        public const string Slingshot  = "slingshot";   // 2H
        public const string Spear      = "spear";       // 2H
        public const string Staff      = "staff";       // 2H
        public const string Wand       = "wand";        // 1H, with a tome
        // Off-hand only
        public const string Shield     = "shield";
        public const string Tome       = "tome";

        public static readonly IReadOnlyList<string> All = new[]
        {
            Sword, Soulblade, Hammer, Greatsword, Dagger, Katana, Bow, Crossbow, Axe, Greataxe,
            Lance, Slingshot, Spear, Staff, Wand, Shield, Tome,
        };
    }
}
