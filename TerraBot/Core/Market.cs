using System;
using System.Linq;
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
        /// <summary>No need to go at all when this is true at the start.</summary>
        public Func<bool> Unless;
        int warp, holing;
        /// <summary>
        /// The spawn point is a bed in hell, and that is where a mirror leads. The game only looks at the moment itself whether the bedroom is whole, and remembers the bed:
        /// with a hole in the wall it goes home, and once that is mended the bed works again. Seen in a record run.
        /// </summary>
        bool LeaveBed(Player p, out Inputs io)
        {
            io = default; if (p.position.Y / 16f < Main.UnderworldLayer || holing > 60 * 60) return false;
            p.FindSpawn(); if (p.SpawnX < 0 || !Player.CheckSpawn(p.SpawnX, p.SpawnY)) return false;
            holing++; if (holing == 1) BotLog.Write($"the mirror leads to the bed at {p.SpawnX},{p.SpawnY}: a hole in the bedroom wall first", true);
            int row = p.SpawnY - 1; float off = p.Center.X / 16f - p.SpawnX;
            if (Math.Abs(off) > 9f || Math.Abs(p.Bottom.Y / 16f - p.SpawnY) > 4f)
            {
                if (Legs.Want is not SpotGoal g || g.Target.X != p.SpawnX || Legs.Finished) Legs.Begin(new SpotGoal(p.SpawnX, row, 7));
                io = Legs.Tick(p); return true;
            }
            // The first wall either way from the bed, whichever is closer to where it stands: it may be outside.
            int at = 0;
            foreach (int s in new[] { 1, -1 })
                for (int k = 2; k <= 12; k++)
                {
                    int c = p.SpawnX + s * k; if (!Grid.InBounds(c, row) || !Main.tile[c, row].HasTile || !Main.tileSolid[Main.tile[c, row].TileType]) continue;
                    if (at == 0 || Math.Abs(p.Center.X / 16f - c - 0.5f) < Math.Abs(p.Center.X / 16f - at - 0.5f)) at = c;
                    break;
                }
            if (holing % 120 == 1) BotLog.Write($"opening the bedroom at {at},{row}, bed {p.SpawnX},{p.SpawnY}, me {Runner.Where(p)}, tile {(at == 0 ? -1 : Main.tile[at, row].TileType)}, pick {Pack.BestPick(p)}, room {WorldGen.StartRoomCheck(p.SpawnX, row)} {WorldGen.numRoomTiles}");
            if (at == 0) return false;
            if (Math.Abs(p.Center.X / 16f - at) > 4f) { io.Dir = Math.Sign(at - p.Center.X / 16f); return true; }
            if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(at * 16 + 8, row * 16 + 8); io.Use = true; }
            return true;
        }
        /// <summary>A mirror or a recall potion does in a second what takes minutes on foot.</summary>
        public static int Mirror(Player p) { int m = Pack.Slot(p, i => i.type is ItemID.MagicMirror or ItemID.IceMirror); return m >= 0 ? m : Pack.Slot(p, i => i.type == ItemID.RecallPotion); }
        public Walk(Func<Goal> where, string why, int minutes = 12) { this.where = where; this.why = why; limit = minutes * 3600; }
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            Legs.Stats = stats; Legs.Synchronous = sync;
            if (ticks == 0 && Unless != null && Unless()) { Finished = true; return default; }
            int mirror = Mirror(p);
            if (Tune.Bed > 0f && mirror >= 0 && where() is SpotGoal { } top && Math.Abs(top.Target.X - Main.spawnTileX) < 30 && LeaveBed(p, out Inputs hole)) { ticks++; return hole; }
            if (mirror >= 0 && warp < 900 && Vector2.Distance(p.Center, new Vector2(Main.spawnTileX, Main.spawnTileY) * 16f) > 1600f && where() is SpotGoal home && Math.Abs(home.Target.X - Main.spawnTileX) < 30)
            {
                warp++; ticks++;
                if (warp == 1) BotLog.Write($"going home with the {p.inventory[mirror].Name}", true);
                var use = new Inputs();
                if (p.velocity.Y == 0f && Pack.Hold(p, mirror)) { use.Use = p.itemAnimation > 0 || p.releaseUseItem; use.Aim = p.Center + new Vector2(0, -40); }
                Legs.Forget();
                return use;
            }
            if (Legs.Want == null) Legs.Begin(where());
            var io = Legs.Tick(p);
            if (Legs.Finished || ++ticks > limit) Finished = true;
            return io;
        }
    }

    /// <summary>Chops trees until there is enough wood.</summary>
    public class Chop : IJob
    {
        readonly Gear gear; readonly int amount; int ticks;
        public Func<bool> Unless;
        public Runner Legs => gear.Legs;
        public bool Finished { get; private set; }
        public string Doing => gear.Doing;
        public Chop(int amount) { this.amount = amount; gear = Gear.ForWood(amount); }
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            if (ticks++ == 0 && Unless != null && Unless() || Gear.Wood(p) >= amount || gear.Finished) { Finished = true; return default; }
            return gear.Tick(p, stats, sync);
        }
    }

    /// <summary>At home until the Guide has moved back in. He dies every time the Wall wakes up, and it only wakes for a living one.</summary>
    public class AwaitGuide : IJob
    {
        int waited, ticks;
        /// <summary>The houses have been seen to already.</summary>
        public bool Repaired, Built;
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing => "waiting for the Guide to move back in";
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            // A hole in the wall, a torch gone: nobody lives there any more, and then he can be waited for until the end of days. The same when somebody else has taken his room.
            if ((ticks == 0 || waited == 60 * 60 * 3) && !(Repaired && (Built || Tune.Widow <= 0f)) && !NPC.AnyNPCs(NPCID.Guide) && Village.Site != default && !Village.Vacancy() && (Village.Count() < Village.Rooms || Tune.Widow > 0f))
            {
                bool mend = !Repaired && Village.Count() < Village.Rooms;
                var bot = p.GetModPlayer<BotPlayer>(); var rest = bot.Later.ToArray(); bot.Later.Clear();
                foreach (var j in mend ? new IJob[] { new DirtRun(120), new Chop(60), new Village { Repair = true }, Trips.WalkHome(), new AwaitGuide { Repaired = true, Built = Built } }
                    : new IJob[] { new DirtRun(200), new Chop(110), new Village { Limit = 2 }, Trips.WalkHome(), new AwaitGuide { Repaired = true, Built = true } }) bot.Later.Enqueue(j);
                foreach (var j in rest) bot.Later.Enqueue(j);
                BotLog.Write($"no room for the Guide to come back to, {Village.Count()} of {Village.Rooms} livable: {(mend ? "mending the houses" : "all taken, two more")}", true);
                Finished = true; return default;
            }
            if (Main.dayTime) waited++;
            if (NPC.AnyNPCs(NPCID.Guide) || waited > 60 * 60 * 9 || ++ticks > 60 * 60 * 18)
            {
                Finished = true;
                if (ticks > 0) BotLog.Write($"waited {ticks / 60}s for the Guide, {(NPC.AnyNPCs(NPCID.Guide) ? "he is back" : "he never came")}, rooms {Village.Scores()}", true);
            }
            return default;
        }
    }

    /// <summary>
    /// Finds the Demolitionist, sells him what the bot has no use for, and buys dynamite for the Wall of Flesh.
    /// Same prices and the same purse as the shop window: talk to him from arm's reach, pay the listed price.
    /// </summary>
    public class Market : IJob
    {
        /// <summary>Most lost fights ended with the Wall nearly dead and the dynamite gone.</summary>
        public static int Sticks => Main.hardMode && Tune.Bombard > 0f ? 90 : Tune.Beyond > 0f ? 75 : 40;   // the Destroyer takes 60 to 85
        readonly int patience; int ticks, waited, near, late, walking, idle; bool sticksDone;
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "going shopping";
        /// <summary>Enough of everything for the Wall already.</summary>
        public static bool Stocked() => Have(Main.LocalPlayer) >= HellRun.Sticks && Pack.Count(Main.LocalPlayer, i => i.healLife > 0 && i.potion) >= 6;
        public Func<bool> Unless;
        const long Drinks = 7000;
        /// <summary>Just potions and arrows, from the Merchant.</summary>
        public bool OnlyGroceries;
        public int CoinTrips, BombTrips; public bool Rebuilt, Repaired;
        /// <summary>Something else first, then home and here again, and then whatever was still to come.</summary>
        void Before(Market again, params IJob[] first)
        {
            var bot = Main.LocalPlayer.GetModPlayer<BotPlayer>(); var rest = bot.Later.ToArray(); bot.Later.Clear();
            foreach (var j in first) bot.Later.Enqueue(j);
            bot.Later.Enqueue(Trips.WalkHome()); bot.Later.Enqueue(again); foreach (var j in rest) bot.Later.Enqueue(j);
        }
        Market Again(int coins = 0, int bombs = 0) => new(patience / 3600) { CoinTrips = CoinTrips + coins, BombTrips = BombTrips + bombs, Rebuilt = Rebuilt, Repaired = Repaired };
        /// <param name="minutes">How long to wait for him to move in. 0 is only when he is already here.</param>
        public Market(int minutes) => patience = minutes * 3600;

        static NPC Seller() { foreach (NPC n in Main.ActiveNPCs) if (n.type == NPCID.Demolitionist) return n; return null; }
        static int Have(Player p) => Pack.Count(p, i => i.type == ItemID.Dynamite);
        /// <summary>What it could spend in town: the coins, and a fifth of the value of everything it has no use for.</summary>
        public static long Worth(Player p) { long all = Purse(p); for (int i = 0; i < 50; i++) if (Spare(p, p.inventory[i], i)) all += (long)p.inventory[i].value * p.inventory[i].stack / 5; return all; }
        public static long Purse(Player p) => Utils.CoinsCount(out _, p.inventory);

        Inputs End(string why) { Finished = true; BotLog.Write($"market: {why}, town: {Village.Town()}, rooms {Village.Scores()}, {Have(p: Main.LocalPlayer)} dynamite, {Purse(Main.LocalPlayer) / 10000f:0.0} gold", true); return default; }

        /// <summary>Loot the bot never uses. Weapons other than the best bow, spare tools, gems, herbs, statues, bars that make nothing.</summary>
        public static bool Spare(Player p, Item i, int slot)
        {
            if (i.IsAir || i.favorited || i.value <= 0 || i.IsACoin || Pack.IsFiller(i) || i.ammo > 0 || i.potion || i.healLife > 0 || i.buffType > 0) return false;
            if (Quest.Keep.Contains(i.type)) return false;
            if (Gear.IsWood(i) || Carpenter.Wants(i) || Stash.Explosive(i) || i.type is ItemID.Torch or ItemID.LifeCrystal or ItemID.MagicMirror or ItemID.IceMirror or ItemID.RecallPotion or ItemID.SuspiciousLookingEye or ItemID.GuideVoodooDoll or ItemID.Gel or ItemID.FallenStar) return false;
            if ((i.type == ItemID.Hook || Zip.IsGem(i.type)) && !Zip.IsHook(p.miscEquips[4])) return false;
            if (slot == Pack.BowSlot(p) || slot == Pack.BestPick(p) || i.axe > 0 && slot == Pack.Slot(p, k => k.axe > 0) || slot == Pack.MeleeSlot(p)) return false;
            if (p.GetModPlayer<BotPlayer>().Job is Village && (i.createWall > 0 || i.createTile is TileID.Platforms or TileID.Chairs)) return false;
            if (i.createTile is TileID.WorkBenches or TileID.Furnaces or TileID.Anvils or TileID.MythrilAnvil or TileID.Containers || i.type is ItemID.MechanicalWorm or ItemID.Pwnhammer or ItemID.SoulofNight or ItemID.SoulofLight or ItemID.RottenChunk or ItemID.Vertebrae) return false;
            if (Tune.Pails > 0f && i.type is ItemID.EmptyBucket or ItemID.WaterBucket) return false;
            if (Tune.Obsidian > 0f && i.type is ItemID.Obsidian or ItemID.Hellstone or ItemID.HellstoneBar) return false;
            if (Ore.IsOreOrBar(i.type) && Ore.EvilBow(p) > Gear.Shot(p)) return false;
            return true;
        }

        static long Price(Player p, NPC seller, int type)
        {
            p.currentShoppingSettings = Main.ShopHelper.GetShoppingSettings(p, seller);
            if (Terraria.ModLoader.NPCShopDatabase.TryGetNPCShop(Terraria.ModLoader.NPCShopDatabase.GetShopName(seller.type), out var shop))
                foreach (var e in shop.ActiveEntries)
                    if (e.Item.type == type && System.Linq.Enumerable.All(e.Conditions, c => c.IsMet())) { p.GetItemExpectedPrice(new Item(type), out _, out long price); return price; }
            return 0;
        }

        /// <summary>Healing potions and arrows from the Merchant, with whatever the dynamite left over. The hunt in hell can take an hour.</summary>
        Inputs Groceries(Player p)
        {
            NPC seller = null; foreach (NPC n in Main.ActiveNPCs) if (n.type == NPCID.Merchant) seller = n;
            if (seller == null || ++late > 60 * 90) return End(seller == null ? "done shopping, no Merchant" : "done shopping, could not get to the Merchant");
            Doing = "going to the Merchant";
            int x = (int)(seller.Center.X / 16f), y = (int)(seller.Bottom.Y / 16f) - 1;
            if (p.velocity.Y == 0f && Vector2.Distance(p.Center, seller.Center) < 80f)
            {
                if (++near <= 20) return default;
                p.SetTalkNPC(seller.whoAmI);
                long arrow = Price(p, seller, ItemID.WoodenArrow), drink = Price(p, seller, ItemID.LesserHealingPotion);
                int arrows = 0, drinks = 0;
                for (int i = 0; i < 50 && Purse(p) < Drinks + 3500 + (Tune.Shaft > 0f ? 9000 : 0); i++)
                    if (Spare(p, p.inventory[i], i)) { string n = p.inventory[i].Name; if (p.SellItem(p.inventory[i])) { BotLog.Write($"sold {n}"); p.inventory[i].TurnToAir(); } }
                void Buy(int type, long price, int upTo, Func<int> have, ref int count, int lot)
                {
                    while (price > 0 && have() < upTo && p.BuyItem(price * lot)) { p.GetItem(p.whoAmI, new Item(type, lot), GetItemSettings.NPCEntityToPlayerInventorySettings); count += lot; }
                }
                int ropes = 0; if (Tune.Shaft > 0f && Shaft.Bombs(p) >= 20 && WorldNotes.Bridge == null) { Buy(ItemID.Rope, Price(p, seller, ItemID.Rope), Math.Min(Main.UnderworldLayer - Main.spawnTileY, Shaft.Bombs(p) * 6 + 60), () => Shaft.Ropes(p), ref ropes, 10); BotLog.Write($"bought {ropes} rope", true); }
                Buy(ItemID.LesserHealingPotion, drink, 8, () => Pack.Count(p, i => i.healLife > 0 && i.potion), ref drinks, 1);
                Buy(ItemID.WoodenArrow, arrow, 700, () => Pack.Count(p, i => i.ammo == AmmoID.Arrow), ref arrows, 50);
                Buy(ItemID.LesserHealingPotion, drink, 20, () => Pack.Count(p, i => i.healLife > 0 && i.potion), ref drinks, 1);
                p.SetTalkNPC(-1); Main.playerInventory = false;
                BotLog.Write($"bought {drinks} healing potions and {arrows} arrows from the Merchant", true);
                return End("done shopping");
            }
            near = 0;
            if (Legs.Want is not SpotGoal g || Math.Abs(g.Target.X - x) > 4 || Math.Abs(g.Target.Y - y) > 4 || Legs.Finished) Legs.Begin(new SpotGoal(x, y, 3));
            return Legs.Tick(p);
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
            for (int i = 0; i < 50 && Purse(p) < price * (Sticks - Have(p)) + (Tune.Shaft > 0f ? 55000 : 0); i++)
                if (Spare(p, p.inventory[i], i)) { string n = p.inventory[i].Name; if (p.SellItem(p.inventory[i])) { sold++; BotLog.Write($"sold {n}"); p.inventory[i].TurnToAir(); } }
            // The way down first: with 20 sticks the Wall can be fought, and every bomb is three rows not dug by hand. Rope comes from the Merchant.
            if (Tune.Shaft > 0f && !Main.hardMode && WorldNotes.Bridge == null)
            {
                while (Have(p) < (int)Tune.Sticks && p.BuyItem(price)) { p.GetItem(p.whoAmI, new Item(ItemID.Dynamite), GetItemSettings.NPCEntityToPlayerInventorySettings); bought++; }
                p.GetItemExpectedPrice(new Item(ItemID.Bomb), out _, out long cheap); int more = 0;
                while (cheap > 0 && Shaft.Bombs(p) < 170 && Purse(p) > Math.Max(1500, 11 * (3 * Shaft.Bombs(p) + 90 - Shaft.Ropes(p))) + cheap && p.BuyItem(cheap)) { p.GetItem(p.whoAmI, new Item(ItemID.Bomb), GetItemSettings.NPCEntityToPlayerInventorySettings); more++; }
                BotLog.Write($"bought {more} bombs at {cheap / 100f:0.0} silver for the shaft, {Shaft.Bombs(p)} in the bag", true);
            }
            long spare = Tune.Shaft > 0f && Shaft.Bombs(p) >= 20 && Shaft.Ropes(p) < 700 && WorldNotes.Bridge == null ? Math.Max(1500, 11 * (Math.Min(700, 260 + 3 * Shaft.Bombs(p)) - Shaft.Ropes(p))) : 0;   // for the rope
            while (Have(p) < Sticks && Purse(p) >= price + spare && p.BuyItem(price)) { p.GetItem(p.whoAmI, new Item(ItemID.Dynamite), GetItemSettings.NPCEntityToPlayerInventorySettings); bought++; }
            // A handful of grenades against Bone Serpents, for the price of one stick.
            if (Tune.Grenades > 0f) { p.GetItemExpectedPrice(new Item(ItemID.Grenade), out _, out long small); while (small > 0 && Pack.Count(p, i => i.type == ItemID.Grenade) < 25 && Purse(p) >= small + spare && p.BuyItem(small)) p.GetItem(p.whoAmI, new Item(ItemID.Grenade), GetItemSettings.NPCEntityToPlayerInventorySettings); }
            p.SetTalkNPC(-1); Main.playerInventory = false;
            BotLog.Write($"sold {sold} things for {(Purse(p) + bought * price - before) / 10000f:0.0} gold, bought {bought} dynamite at {price / 100f:0} silver", true);
            if (Have(p) < HellRun.Sticks && CoinTrips < 3)
            {
                long need = price * (HellRun.Sticks + 8 - Have(p)) + 1500;
                Before(Again(1), new Caver { Strong = true, Coins = need, MaxTicks = 60 * 60 * 14 });
                End($"{Have(p)} sticks is all the money there was. Back down for {need / 100} silver"); return;
            }
            sticksDone = true; Legs.Forget();   // then on to the Merchant
        }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            if (ticks++ == 0 && Unless != null && Unless()) { Finished = true; return default; }
            Legs.Stats = stats; Legs.Synchronous = sync;
            if (Have(p) >= Sticks || OnlyGroceries) sticksDone = true;
            if (sticksDone) return Groceries(p);
            NPC seller = Seller();
            if (seller == null)
            {
                // No houses, or all of them taken before he could have one: build some more. Without him there is no dynamite.
                if (patience > 0 && !Rebuilt && !Village.Vacancy())
                {
                    int n = Village.Count();
                    if (Village.Site != default && n < Village.Rooms && !Repaired)
                    {
                        var mended = Again(); mended.Repaired = true; Before(mended, new DirtRun(120), new Chop(60), new Village { Repair = true });
                        return End($"{n} of {Village.Rooms} rooms livable and all taken, mending the rest");
                    }
                    int rooms = n == 0 ? 4 : 2; var next = Again(); next.Rebuilt = true;
                    Before(next, new DirtRun(260), new Chop(rooms * 45), new Village { Limit = rooms });
                    return End($"{Village.Count()} rooms, none that he would take, building more");
                }
                if (patience == 0 || Village.Count() == 0) return End("no Demolitionist in town");
                // People move in while it is away, and hell pays well: the bridge and the doll first, the dynamite on the way back.
                bool elsewhere = Tune.Idle > 0f && patience > 0 && p.GetModPlayer<BotPlayer>().FullRun && WorldNotes.Bridge == null && p.GetModPlayer<BotPlayer>().Later.Any(j => j is HellRun { Fresh: true }) && Pack.Count(p, Stash.Explosive) > 0;
                if (elsewhere && (++idle > 60 * Tune.Idle || !NPC.AnyNPCs(NPCID.Merchant) && Purse(p) < 5000)) return End("nobody to buy dynamite from yet: the bridge first, he can move in meanwhile");
                // The Merchant only comes to someone with 50 silver on them, and without him nobody sells dynamite. Dying costs coins.
                if (!NPC.AnyNPCs(NPCID.Merchant) && Purse(p) < 5000 && CoinTrips < 2)
                {
                    Before(Again(1), new Caver { Strong = true, Coins = 9000, MaxTicks = 60 * 60 * 14 });
                    return End($"only {Purse(p) / 100} silver, the Merchant wants to see 50. Back down for coins");
                }
                Doing = "waiting for the Demolitionist to move in";
                // Nobody moves in at night, so that doesn't count. Without anything explosive in the bag he never will.
                bool pointless = Pack.Count(p, Stash.Explosive) == 0;
                if (pointless && BombTrips < 3)
                {
                    Before(Again(0, 1), new Caver { Strong = true, Bombs = true, MaxTicks = 60 * 60 * 14 });
                    return End("nothing explosive in the bag, and he only comes to someone who has. Back down for bombs");
                }
                if (Main.dayTime || pointless) waited++;
                if (waited > patience + (NPC.AnyNPCs(NPCID.Merchant) && !pointless ? 60 * 60 * 9 : 0) || pointless && waited > 60 * 60 * 2 || ticks > patience + 60 * 60 * 12) return End($"he never came, bombs {Pack.Count(p, Stash.Explosive)}, Merchant {(NPC.AnyNPCs(NPCID.Merchant) ? "here" : "missing")}");
                return default;
            }
            if (++walking > 3600 * 5) return End("could not get to him");
            Doing = "going to the Demolitionist";
            int x = (int)(seller.Center.X / 16f), y = (int)(seller.Bottom.Y / 16f) - 1;
            if (p.velocity.Y == 0f && Vector2.Distance(p.Center, seller.Center) < 80f) { if (++near > 20) Trade(p, seller); return default; }
            near = 0;
            if (Legs.Want is not SpotGoal g || Math.Abs(g.Target.X - x) > 4 || Math.Abs(g.Target.Y - y) > 4 || Legs.Finished) Legs.Begin(new SpotGoal(x, y, 3));
            return Legs.Tick(p);
        }
    }
}
