using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>Finding and holding items. Items are swapped into the hotbar the way a player would.</summary>
    public static class Pack
    {
        public static bool IsFiller(Item i)
        {
            if (i.IsAir || i.createTile < 0) return false;
            switch (i.type)
            {
                case ItemID.DirtBlock: case ItemID.StoneBlock: case ItemID.MudBlock: case ItemID.ClayBlock:
                case ItemID.EbonstoneBlock: case ItemID.CrimstoneBlock: case ItemID.SnowBlock: case ItemID.IceBlock:
                case ItemID.HardenedSand: case ItemID.Sandstone: case ItemID.AshBlock: case ItemID.Granite: case ItemID.Marble:
                    return true;
            }
            return false;
        }

        public static int FillerCount(Player p)
        {
            int n = 0;
            for (int i = 0; i < 50; i++) if (IsFiller(p.inventory[i])) n += p.inventory[i].stack;
            return n - Kept(p);
        }

        /// <summary>
        /// On the way through hell a bit of stone is not for building. One piece and one wood make 25 arrows, down there is no other stone,
        /// and every third death in hell was with an empty quiver.
        /// </summary>
        static int Kept(Player p) => Tune.Quiver > 0f && p.whoAmI == Main.myPlayer && p.GetModPlayer<BotPlayer>().Job is HellRun ? System.Math.Min((int)Tune.Quiver, Count(p, ArrowStone)) : 0;
        static bool ArrowStone(Item i) => i.type is ItemID.StoneBlock or ItemID.EbonstoneBlock or ItemID.CrimstoneBlock;

        public static int BestPick(Player p)
        {
            int best = -1;
            for (int i = 0; i < 50; i++)
            {
                Item it = p.inventory[i];
                if (it.IsAir || it.pick <= 0) continue;
                if (best < 0 || it.pick > p.inventory[best].pick) best = i;
            }
            return best;
        }

        public static int FillerSlot(Player p)
        {
            int best = -1, kept = Kept(p); bool spare = kept == 0 || Count(p, ArrowStone) > kept;
            for (int i = 0; i < 50; i++)
                if (IsFiller(p.inventory[i]) && (spare || !ArrowStone(p.inventory[i])) && (best < 0 || (i < 10 && best >= 10))) best = i;
            return best;
        }

        /// <summary>Best thing to swing at something close. Tools only count if there is no real weapon.</summary>
        public static int MeleeSlot(Player p)
        {
            int best = -1; float score = 0f;
            for (int i = 0; i < 50; i++)
            {
                Item it = p.inventory[i];
                if (it.IsAir || it.damage <= 0 || it.useAmmo > 0 || it.mana > 0 || it.consumable || !it.CountsAsClass(Terraria.ModLoader.DamageClass.Melee)) continue;
                float s = it.damage * 60f / System.Math.Max(1, it.useAnimation);
                if (it.pick > 0 || it.axe > 0) s *= 0.6f;
                if (it.useStyle == ItemUseStyleID.Rapier) s *= 0.6f;   // pokes in a line, easy to miss with
                if (s > score) { score = s; best = i; }
            }
            return best;
        }

        /// <summary>Best bow or gun there is ammo for.</summary>
        public static int BowSlot(Player p)
        {
            int best = -1; float top = 0f;
            for (int i = 0; i < 50; i++)
            {
                Item it = p.inventory[i];
                if (it.IsAir || it.damage <= 0 || (it.useAmmo != AmmoID.Arrow && it.useAmmo != AmmoID.Bullet)) continue;
                int ammo = 0;
                for (int k = 0; k < 58; k++) if (!p.inventory[k].IsAir && p.inventory[k].ammo == it.useAmmo) ammo = System.Math.Max(ammo, p.inventory[k].damage);
                if (ammo == 0) continue;
                float dps = (it.damage + ammo) * 60f / System.Math.Max(1, it.useTime);
                if (dps > top) { top = dps; best = i; }
            }
            return best;
        }

        public static int Slot(Player p, System.Predicate<Item> want)
        {
            for (int i = 0; i < 50; i++) if (!p.inventory[i].IsAir && want(p.inventory[i])) return i;
            return -1;
        }

        public static int Count(Player p, System.Predicate<Item> want)
        {
            int n = 0;
            for (int i = 0; i < 58; i++) if (!p.inventory[i].IsAir && want(p.inventory[i])) n += p.inventory[i].stack;
            return n;
        }

        /// <summary>Hold the item in this slot. Returns true once it is in hand and usable.</summary>
        public static bool Hold(Player p, int slot)
        {
            if (slot < 0) return false;
            if (p.selectedItem == slot) return true;
            if (p.itemAnimation > 0 || p.reuseDelay > 0) return false;
            if (slot >= 10)
            {
                int free = 9;
                for (int i = 0; i < 10; i++) if (p.inventory[i].IsAir) { free = i; break; }
                Utils.Swap(ref p.inventory[slot], ref p.inventory[free]);
                slot = free;
            }
            p.selectedItem = slot;
            return true;
        }
    }
}
