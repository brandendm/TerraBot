using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>Walks somewhere and stops.</summary>
    public class Walk : IJob
    {
        readonly Func<Goal> where; readonly string why; readonly int limit; int ticks;
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing => why;
        public Walk(Func<Goal> where, string why, int minutes = 12) { this.where = where; this.why = why; limit = minutes * 3600; }
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            Legs.Stats = stats; Legs.Synchronous = sync;
            if (Legs.Want == null) Legs.Begin(where());
            var io = Legs.Tick(p);
            if (Legs.Finished || ++ticks > limit) Finished = true;
            return io;
        }
    }

    /// <summary>Chops trees until there is enough wood.</summary>
    public class Chop : IJob
    {
        readonly Gear gear; readonly int amount;
        public Runner Legs => gear.Legs;
        public bool Finished { get; private set; }
        public string Doing => gear.Doing;
        public Chop(int amount) { this.amount = amount; gear = Gear.ForWood(amount); }
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            if (Gear.Wood(p) >= amount || gear.Finished) { Finished = true; return default; }
            return gear.Tick(p, stats, sync);
        }
    }

    /// <summary>
    /// Finds the Demolitionist, sells him what the bot has no use for, and buys dynamite for the Wall of Flesh.
    /// Same prices and the same purse as the shop window: talk to him from arm's reach, pay the listed price.
    /// </summary>
    public class Market : IJob
    {
        public const int Sticks = 34;
        readonly int patience; int ticks, waited, near;
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "going shopping";
        /// <param name="minutes">How long to wait for him to move in. 0 is only when he is already here.</param>
        public Market(int minutes) => patience = minutes * 3600;

        static NPC Seller() { foreach (NPC n in Main.ActiveNPCs) if (n.type == NPCID.Demolitionist) return n; return null; }
        static int Have(Player p) => Pack.Count(p, i => i.type == ItemID.Dynamite);
        static long Purse(Player p) => Utils.CoinsCount(out _, p.inventory);

        Inputs End(string why) { Finished = true; BotLog.Write($"market: {why}, town: {Village.Town()}, {Have(p: Main.LocalPlayer)} dynamite, {Purse(Main.LocalPlayer) / 10000f:0.0} gold", true); return default; }

        /// <summary>Loot the bot never uses. Weapons other than the best bow, spare tools, gems, herbs, statues, bars that make nothing.</summary>
        static bool Spare(Player p, Item i, int slot)
        {
            if (i.IsAir || i.favorited || i.value <= 0 || i.IsACoin || Pack.IsFiller(i) || i.ammo > 0 || i.potion || i.healLife > 0 || i.buffType > 0) return false;
            if (Gear.IsWood(i) || Stash.Explosive(i) || i.type is ItemID.Torch or ItemID.LifeCrystal or ItemID.MagicMirror or ItemID.IceMirror or ItemID.RecallPotion or ItemID.SuspiciousLookingEye or ItemID.GuideVoodooDoll or ItemID.Gel or ItemID.FallenStar) return false;
            if (slot == Pack.BowSlot(p) || slot == Pack.BestPick(p) || i.axe > 0 && slot == Pack.Slot(p, k => k.axe > 0) || slot == Pack.MeleeSlot(p)) return false;
            if (i.createTile is TileID.WorkBenches or TileID.Furnaces or TileID.Anvils) return false;
            if (Ore.IsOreOrBar(i.type) && Ore.EvilBow(p) > Gear.Shot(p)) return false;
            return true;
        }

        void Trade(Player p, NPC seller)
        {
            p.SetTalkNPC(seller.whoAmI);
            p.currentShoppingSettings = Main.ShopHelper.GetShoppingSettings(p, seller);
            var stick = new Item(ItemID.Dynamite);
            bool sells = false;
            if (Terraria.ModLoader.NPCShopDatabase.TryGetNPCShop(Terraria.ModLoader.NPCShopDatabase.GetShopName(seller.type), out var shop))
                foreach (var e in shop.ActiveEntries) sells |= e.Item.type == ItemID.Dynamite && System.Linq.Enumerable.All(e.Conditions, c => c.IsMet());
            p.GetItemExpectedPrice(stick, out _, out long price);
            if (!sells || price <= 0) { p.SetTalkNPC(-1); End("no dynamite for sale"); return; }
            int sold = 0, bought = 0; long before = Purse(p);
            for (int i = 0; i < 50 && Purse(p) < price * (Sticks - Have(p)); i++)
                if (Spare(p, p.inventory[i], i)) { string n = p.inventory[i].Name; if (p.SellItem(p.inventory[i])) { sold++; BotLog.Write($"sold {n}"); p.inventory[i].TurnToAir(); } }
            while (Have(p) < Sticks && p.BuyItem(price)) { p.GetItem(p.whoAmI, new Item(ItemID.Dynamite), GetItemSettings.NPCEntityToPlayerInventorySettings); bought++; }
            p.SetTalkNPC(-1); Main.playerInventory = false;
            BotLog.Write($"sold {sold} things for {(Purse(p) + bought * price - before) / 10000f:0.0} gold, bought {bought} dynamite at {price / 100f:0} silver", true);
            End("done shopping");
        }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            ticks++;
            Legs.Stats = stats; Legs.Synchronous = sync;
            if (Have(p) >= Sticks) return End("already stocked up");
            NPC seller = Seller();
            if (seller == null)
            {
                if (patience == 0 || Village.Count() == 0) return End("no Demolitionist in town");
                Doing = "waiting for the Demolitionist to move in";
                if (++waited > patience) return End($"he never came, bombs {Pack.Count(p, Stash.Explosive)}, Merchant {(NPC.AnyNPCs(NPCID.Merchant) ? "here" : "missing")}");
                return default;
            }
            if (ticks > patience + 3600 * 6) return End("could not get to him");
            Doing = "going to the Demolitionist";
            int x = (int)(seller.Center.X / 16f), y = (int)(seller.Bottom.Y / 16f) - 1;
            if (p.velocity.Y == 0f && Vector2.Distance(p.Center, seller.Center) < 80f) { if (++near > 20) Trade(p, seller); return default; }
            near = 0;
            if (Legs.Want is not SpotGoal g || Math.Abs(g.Target.X - x) > 4 || Math.Abs(g.Target.Y - y) > 4 || Legs.Finished) Legs.Begin(new SpotGoal(x, y, 3));
            return Legs.Tick(p);
        }
    }
}
