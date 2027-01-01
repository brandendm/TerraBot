using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core.Bosses
{
    /// <summary>
    /// A way to fight the Twins that nobody thought of: a kit out of everything that can be had at that stage (Stages.cs, with its price in minutes), and habits. Plans are made at random, the good ones have children (drill "discover").
    /// Ammunition and mana potions never run out, for that is not the question here.
    /// </summary>
    public sealed class Plan
    {
        public const int Stage = 4; public static readonly string[] Firsts = { "Spazmatism first", "Retinazer first", "the weaker one first", "whoever is nearer" }, Styles = { "moves like the network", "runs from end to end", "stays close", "keeps its distance" };
        /// <summary>Near: the weapon up close. Far: the one from Reach blocks on. Late: once one of the two is dead or both have changed. Helper: called once at the beginning and again when it is gone. 0: none.</summary>
        public int Near, Far, Late, Helper, Reach = 25, First, Style, Drink = 45; public int[] Armor = new int[3], Worn = new int[5], Potions = new int[4];
        public IEnumerable<int> Items => new[] { Near, Far, Late, Helper }.Concat(Armor).Concat(Worn).Concat(Potions).Where(i => i > 0).Distinct();
        static List<int> arms, helpers, wings, worn, potions; static List<int>[] suits; static Dictionary<int, float> price; public static float Most = 45f;
        static bool Calls(Item i) => i.CountsAsClass(DamageClass.Summon) && !ProjectileID.Sets.IsAWhip[Math.Max(0, i.shoot)];
        static void Shop()
        {
            if (arms != null) return; var all = Stages.Offers(Stage).Where(o => o.Work <= Most).ToList(); price = new(); for (int i = 1; i < ItemID.Count; i++) { float w = Worth.At(i, Stages.All[Stage].Step); if (w < Worth.Impossible) price[i] = w; }
            Item S(int i) => ContentSamples.ItemsByType[i]; var guns = Own.All(2).Where(i => price.TryGetValue(i, out float w) && w <= Most && S(i).damage >= 20 && !S(i).consumable).ToList(); arms = guns.Where(i => !Calls(S(i))).ToList(); helpers = Own.All(2).Where(i => price.TryGetValue(i, out float w) && w <= Most && S(i).damage >= 8 && Calls(S(i))).ToList();
            suits = new List<int>[3]; for (int k = 0; k < 3; k++) { int q = k; suits[k] = Own.All(1).Where(i => price.TryGetValue(i, out float w) && w <= Most && S(i).defense >= 4 && (q == 0 ? S(i).headSlot >= 0 : q == 1 ? S(i).bodySlot >= 0 : S(i).legSlot >= 0)).ToList(); }
            worn = Own.All(4).Where(i => price.TryGetValue(i, out float w) && w <= Most && S(i).wingSlot <= 0).ToList(); wings = Own.All(4).Where(i => price.TryGetValue(i, out float w) && w <= Most && S(i).wingSlot > 0).ToList(); potions = Own.All(5).Where(i => price.TryGetValue(i, out float w) && w <= Most && S(i).buffType > 0 && S(i).healLife <= 0 && !Main.vanityPet[S(i).buffType] && !Main.lightPet[S(i).buffType] && S(i).mountType < 0 && S(i).consumable).ToList();
        }
        public static string Counts { get { Shop(); return $"{arms.Count} weapons, {helpers.Count} summons, {suits[0].Count}/{suits[1].Count}/{suits[2].Count} armor, {wings.Count} wings, {worn.Count} accessories, {potions.Count} potions"; } }
        /// <summary>Minutes of work for all of it together.</summary>
        public float Work { get { Shop(); return Items.Sum(i => price.GetValueOrDefault(i)); } }
        static int One(Random r, List<int> l) => l.Count == 0 ? 0 : l[r.Next(l.Count)];
        public static Plan Any(Random r)
        {
            Shop(); var p = new Plan { Near = One(r, arms), First = r.Next(4), Style = r.Next(3) == 0 ? r.Next(1, 4) : 0, Reach = r.Next(8, 45), Drink = r.Next(25, 75) }; p.Far = r.Next(2) == 0 ? p.Near : One(r, arms); p.Late = r.Next(3) > 0 ? p.Near : One(r, arms); p.Helper = r.Next(2) == 0 ? One(r, helpers) : 0;
            for (int k = 0; k < 3; k++) p.Armor[k] = One(r, suits[k]); if (r.Next(2) == 0) p.Suit(r); p.Worn[0] = r.Next(5) > 0 ? One(r, wings) : One(r, worn); for (int k = 1; k < 5; k++) p.Worn[k] = One(r, worn); for (int k = 0; k < 4; k++) p.Potions[k] = One(r, potions); p.Tidy(); return p;
        }
        /// <summary>Three pieces that belong together: the same first word.</summary>
        void Suit(Random r) { string w = First_(Armor[r.Next(3)]); for (int k = 0; k < 3; k++) { var l = suits[k].Where(i => First_(i) == w).ToList(); if (l.Count > 0) Armor[k] = One(r, l); } }
        static string First_(int i) { if (i <= 0) return ""; string n = ItemID.Search.GetName(i); int k = 1; while (k < n.Length && !char.IsUpper(n[k])) k++; return n[..k]; }
        void Tidy() { for (int k = 0; k < 5; k++) for (int j = 0; j < k; j++) if (Worn[k] == Worn[j]) Worn[k] = 0; for (int k = 0; k < 4; k++) for (int j = 0; j < k; j++) if (Potions[k] == Potions[j]) Potions[k] = 0; }
        public Plan Copy() { var p = (Plan)MemberwiseClone(); p.Armor = (int[])Armor.Clone(); p.Worn = (int[])Worn.Clone(); p.Potions = (int[])Potions.Clone(); return p; }
        /// <summary>A child of two, with a change or two of its own.</summary>
        public static Plan Child(Plan a, Plan b, Random r)
        {
            Shop(); var p = a.Copy(); bool H() => r.Next(3) == 0; if (H()) { p.Near = b.Near; p.Far = b.Far; p.Late = b.Late; p.Reach = b.Reach; } if (H()) p.Helper = b.Helper; if (H()) p.First = b.First; if (H()) { p.Style = b.Style; p.Drink = b.Drink; } if (H()) p.Armor = (int[])b.Armor.Clone(); for (int k = 0; k < 5; k++) if (H()) p.Worn[k] = b.Worn[k]; for (int k = 0; k < 4; k++) if (H()) p.Potions[k] = b.Potions[k];
            for (int n = r.Next(1, 4); n > 0; n--) switch (r.Next(12))
                {
                    case 0: p.Near = One(r, arms); break; case 1: p.Far = r.Next(2) == 0 ? p.Near : One(r, arms); break; case 2: p.Late = r.Next(2) == 0 ? p.Far : One(r, arms); break; case 3: p.Helper = r.Next(4) == 0 ? 0 : One(r, helpers); break; case 4: { int k = r.Next(3); p.Armor[k] = One(r, suits[k]); break; } case 5: { int k = r.Next(3); p.Armor[k] = One(r, suits[k]); p.Suit(r); break; }
                    case 6: case 7: { int k = r.Next(5); p.Worn[k] = k == 0 && r.Next(4) > 0 ? One(r, wings) : One(r, worn); break; } case 8: p.Potions[r.Next(4)] = One(r, potions); break; case 9: p.First = r.Next(4); break; case 10: p.Style = r.Next(4); break; default: p.Reach = Math.Clamp(p.Reach + r.Next(-12, 13), 5, 60); p.Drink = Math.Clamp(p.Drink + r.Next(-15, 16), 20, 80); break;
                }
            p.Tidy(); return p;
        }
        public override string ToString() => string.Join(",", new[] { Near, Far, Late, Helper, Reach, First, Style, Drink }.Concat(Armor).Concat(Worn).Concat(Potions).Select(v => v.ToString(CultureInfo.InvariantCulture)));
        public static Plan Parse(string s) { var v = s.Split(',').Select(int.Parse).ToArray(); if (v.Length != 20) return null; return new Plan { Near = v[0], Far = v[1], Late = v[2], Helper = v[3], Reach = v[4], First = v[5], Style = v[6], Drink = v[7], Armor = v[8..11], Worn = v[11..16], Potions = v[16..20] }; }
        public string Say() { string N(int i) => i > 0 ? Lang.GetItemNameValue(i) : "-"; return $"{N(Near)}{(Far != Near ? $", from {Reach} blocks {N(Far)}" : "")}{(Late != Near ? $", at the end {N(Late)}" : "")}{(Helper > 0 ? $", with {N(Helper)}" : "")}; {string.Join(", ", Armor.Select(N))}; {string.Join(", ", Worn.Where(i => i > 0).Select(N))}; drinks {string.Join(", ", Potions.Where(i => i > 0).Select(N))}; {Firsts[First]}, {Styles[Style]}"; }

        /// <summary>Everything into the bag and onto the body.</summary>
        public void Fill(Player p)
        {
            for (int k = 0; k < 3; k++) if (Armor[k] > 0) p.armor[k].SetDefaults(Armor[k]); for (int k = 0; k < 5; k++) if (Worn[k] > 0) p.armor[3 + k].SetDefaults(Worn[k]); int at = 0; foreach (int w in new[] { Near, Far, Late, Helper }.Where(i => i > 0).Distinct()) { p.inventory[at] = new Item(w); at++; }
            p.inventory[9] = new Item(ItemID.GreaterHealingPotion) { stack = 30 }; p.inventory[8] = new Item(ItemID.GreaterManaPotion) { stack = 99 }; foreach (int i in Potions) if (i > 0) p.inventory[10 + at++] = new Item(i) { stack = 30 }; p.statManaMax = 200; p.ConsumedManaCrystals = 9; p.statMana = 200; int slot = 54; foreach (int kind in new[] { Near, Far, Late, Helper }.Where(i => i > 0).Select(i => ContentSamples.ItemsByType[i].useAmmo).Where(a => a > 0).Distinct()) if (slot < 58) { int b = Best(kind); if (b > 0) p.inventory[slot++] = new Item(b) { stack = 999 }; }
        }
        /// <summary>The hardest hitting ammunition one has by then.</summary>
        static int Best(int kind) { Shop(); return Own.All(3).Where(i => ContentSamples.ItemsByType[i].ammo == kind && price.ContainsKey(i) && price[i] * 400 < 120).OrderByDescending(i => ContentSamples.ItemsByType[i].damage).FirstOrDefault(); }
    }

    /// <summary>Plays a plan.</summary>
    public sealed class Scout : IRaw
    {
        public Runner Legs { get; } = new(); public bool Finished => false; public string Doing => "trying out a plan"; readonly Plan plan; readonly NetFight feet; readonly float mid, half; int run = 1, tick; bool let;
        public Scout(Plan plan, Net net, int center, int row, int half, int floors, int gap) { this.plan = plan; feet = new NetFight(net, center, row, half, floors, gap) { Mute = true }; mid = center * 16f + 8f; this.half = half * 16f; }
        static NPC Find(int type) { foreach (NPC n in Main.ActiveNPCs) if (n.type == type) return n; return null; }
        static int Slot(Player p, int item) { for (int i = 0; i < 10; i++) if (p.inventory[i].type == item) return i; return -1; }
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            if (p.dead) return default; tick++; NPC s = Find(NPCID.Spazmatism), r = Find(NPCID.Retinazer); NPC foe = s == null ? r : r == null ? s : plan.First switch { 0 => s, 1 => r, 2 => s.life < r.life ? s : r, _ => Vector2.Distance(s.Center, p.Center) < Vector2.Distance(r.Center, p.Center) ? s : r };
            var io = feet.Tick(p, stats, sync); io.Use = false; io.Aim = null; io.Heal = p.statLife < p.statLifeMax2 * plan.Drink / 100f && p.potionDelay == 0;
            for (int i = 54; i < 58; i++) if (!p.inventory[i].IsAir) p.inventory[i].stack = 999; if (tick % 120 == 5) foreach (int b in plan.Potions) if (b > 0) { Item it = ContentSamples.ItemsByType[b]; if (!p.HasBuff(it.buffType)) p.AddBuff(it.buffType, it.buffTime); }
            if (foe == null) return io; Vector2 d = foe.Center - p.Center; float far = d.Length() / 16f, x = p.Center.X - mid;
            if (plan.Style > 0)
            {
                int dir; if (plan.Style == 1) { if (x > half - 60f) run = -1; else if (x < -half + 60f) run = 1; dir = run; } else { int to = d.X > 0f ? 1 : -1; dir = plan.Style == 2 ? far > 8f ? to : 0 : far < plan.Reach ? -to : far > plan.Reach + 12f ? to : 0; if (x > half - 20f && dir > 0 || x < -half + 20f && dir < 0) dir = -dir; }
                io.Dir = dir; bool low = foe.velocity.Length() > 11f && far < 30f || d.Y < -140f && plan.Style == 2; io.Jump = low || p.wingTime > 0f && p.velocity.Y != 0f && d.Y < -60f; io.Down = !io.Jump && d.Y > 120f;
            }
            bool late = s == null || r == null || s.ai[0] >= 3f && r.ai[0] >= 3f; int want = late ? plan.Late : far >= plan.Reach ? plan.Far : plan.Near;
            if (plan.Helper > 0) { Item h = ContentSamples.ItemsByType[plan.Helper]; bool there = h.sentry ? tick % 900 > 40 : p.slotsMinions + 0.9f > p.maxMinions || tick % 600 > 90 && p.slotsMinions > 0f; if (!there && p.itemAnimation == 0 || !there && p.HeldItem.type == plan.Helper) want = plan.Helper; }
            int slot = Slot(p, want); if (slot < 0 || !Pack.Hold(p, slot)) return io; Item w = p.inventory[slot]; if (w.mana > 0 && p.statMana < w.mana * p.manaCost + 1 && p.itemAnimation == 0) p.QuickMana();
            float fly = Math.Max(4f, w.shootSpeed + (w.useAmmo > 0 ? 3f : 0f)); Vector2 at = foe.Center; if (w.shoot > 0) for (int k = 0; k < 3; k++) at = foe.Center + foe.velocity * Math.Min(60f, Vector2.Distance(at, p.Center) / fly) * 0.8f; if (w.useAmmo == AmmoID.Arrow) { float t = Vector2.Distance(at, p.Center) / fly; at.Y -= Math.Max(0f, t - 15f) * Math.Max(0f, t - 15f) * 0.05f; }
            io.Aim = at; let = !let; io.Use = far < 75f && (w.autoReuse || w.channel || p.autoReuseGlove || let && p.itemAnimation == 0); return io;
        }
    }
}
