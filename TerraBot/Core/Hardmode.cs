using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace TerraBot.Core
{
    /// <summary>Post-Wall expedition. No world searches: every resource target is first seen in the viewport.
    /// Walking, mining, smashing, throwing, recalling and collecting use the ordinary player controls.
    /// Crafting and inventory management use the same paid recipes and inventory operations as Gear.</summary>
    public sealed class Hardmode : IJob
    {
        public enum Stage { Hammer, Molten, Altars, FirstPick, Repeater, RangerArmor, Worm, Complete }
        public Stage Current { get; private set; }
        public bool Finished { get; private set; }
        public bool Succeeded { get; private set; }
        public bool WallDefeated { get; private set; }
        public string Failure { get; private set; }
        public Runner Legs { get; } = new();
        public string Doing { get; private set; } = "collecting the Pwnhammer";
        public int Altars { get; private set; }
        public int ActiveTicks { get; private set; }
        public readonly Dictionary<Stage,int> CompletedAt = new();
        readonly record struct Metal(int Tile, int Ore, int Bar, int Pick, int Anvil, int Repeater, int Head, int Body, int Legs);
        static readonly Metal[] First = {
            new(TileID.Cobalt,ItemID.CobaltOre,ItemID.CobaltBar,ItemID.CobaltPickaxe,0,0,0,0,0),
            new(TileID.Palladium,ItemID.PalladiumOre,ItemID.PalladiumBar,ItemID.PalladiumPickaxe,0,0,0,0,0)
        };
        static readonly Metal[] Second = {
            new(TileID.Mythril,ItemID.MythrilOre,ItemID.MythrilBar,0,ItemID.MythrilAnvil,ItemID.MythrilRepeater,ItemID.MythrilHat,ItemID.MythrilChainmail,ItemID.MythrilGreaves),
            new(TileID.Orichalcum,ItemID.OrichalcumOre,ItemID.OrichalcumBar,0,ItemID.OrichalcumAnvil,ItemID.OrichalcumRepeater,ItemID.OrichalcumHelmet,ItemID.OrichalcumBreastplate,ItemID.OrichalcumLeggings)
        };
        static readonly Metal[] Soft = {
            new(TileID.Iron,ItemID.IronOre,ItemID.IronBar,0,ItemID.IronAnvil,0,0,0,0),
            new(TileID.Lead,ItemID.LeadOre,ItemID.LeadBar,0,ItemID.LeadAnvil,0,0,0,0)
        };

        int first = -1, second = -1, soft = -1, cooldown, heading, exploreTicks, exploreLeg, stageTicks, recallTicks;
        int lastSeenEvil = -1, supplyTicks, lootTicks, lootIndex = -1, targetTicks, blastTicks, placeTicks;
        int targetType, targetPurpose, stageStarted;
        bool swungAltar;
        Point? target, placement, evil;
        int placementType = -1;
        int lootDeadline;
        int blastDir;
        Point blastAt;
        readonly Dictionary<Point,int> skip = new();
        readonly Dictionary<(int, int, int),int> skippedDrops = new();
        readonly HashSet<Item> protectedItems = new();
        readonly HashSet<Point> smashed = new();
        readonly Dictionary<Point,int> portable = new();

        static Point TileAt(Vector2 p) => new((int)(p.X / 16), (int)(p.Y / 16));
        static Vector2 Center(Point p) => new(p.X * 16 + 8, p.Y * 16 + 8);
        static int Count(Player p,int type) => Pack.Count(p,i=>i.type==type);
        static bool Has(Player p,int type) => Count(p,type)>0;
        static bool Own(Player p,int type) => type>0 && (Has(p,type) || p.armor.Take(3).Any(i=>i.type==type));
        static int PickPower(Player p) { int s=Pack.BestPick(p); return s<0?0:p.inventory[s].pick; }
        static int BarCost(int output,int bar)
        {
            for(int i=0;i<Recipe.numRecipes;i++)
            {
                Recipe r=Main.recipe[i];
                if(!r.Disabled && r.createItem.type==output)
                    foreach(Item need in r.requiredItem) if(need.type==bar) return need.stack;
            }
            return 0;
        }
        static int OreCost(int bar,int ore) => Math.Max(1,BarCost(bar,ore));
        static int Bars(Player p,Metal m) => Count(p,m.Bar);
        static int Potential(Player p,Metal m) => Bars(p,m)+Count(p,m.Ore)/OreCost(m.Bar,m.Ore);
        static bool EvilTile(int t) => t is TileID.Ebonstone or TileID.Crimstone or TileID.CorruptGrass or TileID.CrimsonGrass or TileID.Ebonsand or TileID.Crimsand;
        static bool Explosive(int t) => t is ItemID.Bomb or ItemID.StickyBomb or ItemID.BouncyBomb or ItemID.Dynamite or ItemID.StickyDynamite or ItemID.BouncyDynamite;
        static bool BigBomb(int t) => t is ItemID.Dynamite or ItemID.StickyDynamite or ItemID.BouncyDynamite;
        static int BombSlot(Player p) { int s=Pack.Slot(p,i=>i.type is ItemID.StickyBomb or ItemID.StickyDynamite); return s>=0?s:Pack.Slot(p,i=>Explosive(i.type)); }
        static bool InView(Player p,Point q)
        {
            Vector2 delta=Center(q)-p.Center;
            return Math.Abs(delta.X)<Math.Min(940,Main.screenWidth*.5f-16) &&
                   Math.Abs(delta.Y)<Math.Min(520,Main.screenHeight*.5f-16) &&
                   Center(q).X>=Main.screenPosition.X && Center(q).X<Main.screenPosition.X+Main.screenWidth &&
                   Center(q).Y>=Main.screenPosition.Y && Center(q).Y<Main.screenPosition.Y+Main.screenHeight;
        }
        static bool Visible(Player p,Point q)
        {
            if(!Grid.InBounds(q.X,q.Y) || !InView(p,q))return false;
            Color light=Lighting.GetColor(q.X,q.Y);
            return Math.Max(light.R,Math.Max(light.G,light.B))>=20;
        }
        static bool TileIs(Point q,int t) => Grid.InBounds(q.X,q.Y)&&Main.tile[q.X,q.Y].HasTile&&Main.tile[q.X,q.Y].TileType==t;
        static bool Unsafe(Point q) => Grid.BadLiquid(q.X,q.Y)||Grid.BadLiquid(q.X,q.Y-1)||Grid.BadLiquid(q.X-1,q.Y)||Grid.BadLiquid(q.X+1,q.Y);
        static bool EvilHere(Player p) => p.ZoneCorrupt||p.ZoneCrimson;

        void Next(Stage stage)
        {
            CompletedAt[Current]=ActiveTicks;
            BotLog.Write($"hardmode stage {Current} finished in {(ActiveTicks-stageStarted)/60.0:0.0}s, total {ActiveTicks/60.0:0.0}s",true);
            Current=stage; stageStarted=ActiveTicks; stageTicks=0; exploreLeg=0; exploreTicks=1201;
            recallTicks=0; target=null; placement=null; lootIndex=-1; Legs.Forget(); skip.Clear();
        }
        void End(string reason=null)
        {
            Finished=true; Succeeded=reason==null; Failure=reason;
            foreach(Item i in protectedItems) if(!i.IsAir)i.favorited=false;
            protectedItems.Clear();
            BotLog.Write(Succeeded?"hardmode SUCCESS: matching repeater, equipped ranger armor and mechanical worm":$"hardmode FAILED at {Current}: {reason}",true);
        }
        bool RouteItem(Item i)
        {
            int t=i.type;
            if(t is ItemID.Pwnhammer or ItemID.MoltenPickaxe or ItemID.Hellstone or ItemID.HellstoneBar or ItemID.Obsidian
                or ItemID.SoulofNight or ItemID.RottenChunk or ItemID.Vertebrae or ItemID.MechanicalWorm
                or ItemID.Hellforge or ItemID.StoneBlock or ItemID.Torch || Explosive(t) || Gear.IsWood(i))return true;
            if(Current==Stage.Molten && (t is ItemID.EmptyBucket or ItemID.WaterBucket or ItemID.ClockworkAssaultRifle
                or ItemID.GoldBar or ItemID.GoldOre or ItemID.PlatinumBar or ItemID.PlatinumOre
                or ItemID.SilverBar or ItemID.SilverOre or ItemID.TungstenBar or ItemID.TungstenOre))return true;
            if(i.createTile is TileID.WorkBenches or TileID.Furnaces or TileID.Anvils or TileID.MythrilAnvil)return true;
            foreach(Metal m in First.Concat(Second).Concat(Soft))
                if(t==m.Ore||t==m.Bar||t==m.Pick||t==m.Anvil||t==m.Repeater||t==m.Head||t==m.Body||t==m.Legs)return true;
            return false;
        }
        void Protect(Player p)
        {
            // Same UI action as favoriting crafting materials; the common inventory cleanup must not trash them.
            foreach(Item i in p.inventory)
                if(!i.IsAir && !i.favorited && RouteItem(i)) { i.favorited=true; protectedItems.Add(i); }
            if(Stash.FreeSlots(p)<6)Stash.MakeRoom(p);
        }
        bool Make(Player p,int type)
        {
            if(cooldown>0)return false;
            p.AdjTiles();
            if(!Gear.Make(p,r=>r.createItem.type==type))return false;
            cooldown=6; Protect(p); return true;
        }

        public Inputs Tick(Player p,in MoveStats stats,bool sync)
        {
            if(Finished)return default;
            ActiveTicks++; stageTicks++;
            if(cooldown>0)cooldown--;
            Legs.Stats=stats; Legs.Synchronous=sync;
            if(!Main.hardMode)
            {
                // A genuine Wall win is reported before conversion has necessarily completed.
                if(Current==Stage.Hammer&&WallDefeated&&stageTicks<3600){Doing="waiting for the world to enter Hardmode";return default;}
                End("world is not in Hardmode");return default;
            }
            if(ActiveTicks>3600*180){End("route time limit");return default;}
            if(stageTicks>3600*(Current==Stage.Hammer?15:Current==Stage.Molten?60:Current==Stage.Altars?35:50))
            {End("stage time limit");return default;}
            if(ActiveTicks%60==1)Protect(p);
            if(ActiveTicks%3600==1)BotLog.Write($"hardmode inventory: stage={Current} pick={PickPower(p)} hellstone={Count(p,ItemID.Hellstone)} obsidian={Count(p,ItemID.Obsidian)} hellbars={Count(p,ItemID.HellstoneBar)} explosives={Pack.Count(p,i=>Explosive(i.type))} arrows={Pack.Count(p,i=>i.ammo==AmmoID.Arrow)}");
            if(heading==0)heading=Runner.Where(p).X<Main.maxTilesX/2?1:-1;
            if(ActiveTicks%90==1)RememberEvil(p);
            if(Current==Stage.Hammer)return Hammer(p);
            if(Current==Stage.Molten)
            {
                if(Has(p,ItemID.MoltenPickaxe)){Next(Stage.Altars);return default;}
                if(cooldown>0)return default;
                return Molten(p);
            }
            if(blastTicks>0)return Retreat(p);
            if(p.ConsumedLifeCrystals<Player.LifeCrystalMax && Has(p,ItemID.LifeCrystal))
            {
                if(Pack.Hold(p,Pack.Slot(p,i=>i.type==ItemID.LifeCrystal)))return new Inputs{Use=p.releaseUseItem};
                return default;
            }
            if(TryLoot(p,out Inputs loot))return loot;
            if(cooldown>0)return default;
            switch(Current)
            {
                case Stage.Altars:
                    if(Altars>=3){Next(Stage.FirstPick);return default;}
                    return Altar(p);
                case Stage.FirstPick:
                    if(first<0)first=Choose(p,First);
                    if(first>=0 && Has(p,First[first].Pick)){Next(Stage.Repeater);return default;}
                    if(first<0)return SeekMetal(p,First,"tier-one ore",out first);
                    Doing="making "+new Item(First[first].Pick).Name;
                    return Forge(p,First[first],First[first].Pick,false);
                case Stage.Repeater:
                    if(second<0)second=Choose(p,Second);
                    if(second<0)return SeekMetal(p,Second,"tier-two ore",out second);
                    if(Has(p,Second[second].Repeater)){Next(Stage.RangerArmor);return default;}
                    Doing="making "+new Item(Second[second].Repeater).Name;
                    return Forge(p,Second[second],Second[second].Repeater,true);
                case Stage.RangerArmor:
                    Metal m=Second[second];
                    foreach(var piece in new[]{(m.Body,1),(m.Legs,2),(m.Head,0)})
                    {
                        if(p.armor[piece.Item2].type==piece.Item1)continue;
                        int slot=Pack.Slot(p,i=>i.type==piece.Item1);
                        if(slot>=0){Utils.Swap(ref p.inventory[slot],ref p.armor[piece.Item2]);return default;}
                        Doing="making "+new Item(piece.Item1).Name;
                        return Forge(p,m,piece.Item1,true);
                    }
                    Next(Stage.Worm);return default;
                case Stage.Worm:
                    if(Has(p,ItemID.MechanicalWorm))
                    {
                        Metal set=Second[second];
                        if(Has(p,ItemID.Pwnhammer)&&Has(p,ItemID.MoltenPickaxe)&&Has(p,set.Repeater)
                           &&p.armor[0].type==set.Head&&p.armor[1].type==set.Body&&p.armor[2].type==set.Legs)
                        {Next(Stage.Complete);End();}
                        else End("final gear verification failed");
                        return default;
                    }
                    return Worm(p);
                default:return default;
            }
        }

        // Post-Wall handoff: remember only the boss's last on-screen position,
        // and the already-built bridge. A death does not erase this memory.
        Point? wallSeen, wallApproach, hammerSeen, wallDropTarget;
        uint wallClearUntil;
        int wallEscapeDir;
        Bosses.WallBridge wallDeck;
        int wallLootQuiet, wallLootAge, wallSweep, wallDropAge, wallDropId=-1;
        readonly HashSet<int> ignoredWallDrops=new();
        internal void ObserveWall(Player p,NPC n,Bosses.WallFight fight,bool killed)
        {
            Point at=TileAt(n.Center);
            if(InView(p,at))
            {
                wallSeen=at;
                if(fight.Deck is {} b && at.X>=Math.Min(b.From,b.To) && at.X<=Math.Max(b.From,b.To))
                    wallApproach=new Point(at.X,b.DeckAt(at.X)-1);
                else wallApproach=new Point(at.X,Runner.Where(p).Y);
            }
            if(killed)
            {
                WallDefeated=true;
                // The winning shot is not necessarily the last live explosive.
                // In five of six observed wins, turning back immediately killed
                // the bot with its own dynamite. Remain on the known dry deck.
                wallClearUntil=Main.GameUpdateCount+360;
                wallEscapeDir=fight.Direction;
                wallDeck=fight.Deck;
                BotLog.Write($"hardmode Wall loot handoff: seen={wallSeen?.ToString()??"unknown"}, approach={wallApproach?.ToString()??"unknown"}",true);
            }
        }
        static bool WallReward(Item i) => i.type is ItemID.Pwnhammer or ItemID.BreakerBlade or ItemID.ClockworkAssaultRifle or ItemID.LaserRifle
            or ItemID.WarriorEmblem or ItemID.RangerEmblem or ItemID.SorcererEmblem or ItemID.SummonerEmblem;
        Inputs Hammer(Player p)
        {
            if(wallClearUntil!=0)
            {
                // Observe only on-screen projectiles. Wait a complete fuse
                // even when the last projectile went off-screen behind us.
                Projectile danger=null;float distance=320*320;
                foreach(Projectile q in Main.ActiveProjectiles)
                {
                    if(q.owner!=p.whoAmI || !(q.type is ProjectileID.Dynamite or ProjectileID.StickyDynamite or ProjectileID.BouncyDynamite or ProjectileID.Bomb or ProjectileID.StickyBomb or ProjectileID.BouncyBomb)
                       || !InView(p,TileAt(q.Center)))continue;
                    float d=Vector2.DistanceSquared(p.Center,q.Center);
                    if(d<distance){danger=q;distance=d;}
                }
                if(Main.GameUpdateCount<wallClearUntil||danger!=null)
                {
                    Doing="waiting for remaining Wall explosives to detonate";
                    if(danger!=null&&distance<250*250)
                    {
                        Spot h=Runner.Where(p);
                        int dir=p.Center.X>danger.Center.X?1:-1;
                        // Never run off the end of the known bridge in the
                        // name of escaping a bomb. Limit to verified dry deck.
                        if(dir==0)dir=wallEscapeDir;
                        if(wallDeck!=null)
                        {
                            int x=Math.Clamp(h.X+dir*12,Math.Min(wallDeck.From,wallDeck.To)+1,Math.Max(wallDeck.From,wallDeck.To)-2);
                            int y=wallDeck.DeckAt(x)-1;
                            if(Math.Abs(x-h.X)>=3&&InView(p,new Point(x,y))&&MoltenDry(p,new Point(x,y-1),2))
                            {
                                if(Legs.Want is not SpotGoal g||g.Target.X!=x||g.Target.Y!=y||Legs.Finished)
                                    Legs.Begin(new SpotGoal(x,y,2));
                                return Legs.Tick(p);
                            }
                        }
                    }
                    return default;
                }
                wallClearUntil=0;Legs.Forget();
                BotLog.Write("hardmode Wall explosives clear; recovering earned loot",true);
            }
            bool has=Has(p,ItemID.Pwnhammer);
            if(has&&++wallLootAge==1)
            {
                Protect(p);Legs.Forget();
                BotLog.Write($"hardmode earned Pwnhammer at {Runner.Where(p)}",true);
            }
            // Stop chasing other drops once the essential loot is in the bag and
            // the remaining nearby Wall rewards are no longer safe/reachable.
            if(has&&(wallLootAge>1800||p.statLife<p.statLifeMax2*.5f))
            {Next(Stage.Molten);return default;}
            Item best=null;float score=float.MaxValue;
            foreach(Item i in Main.ActiveItems)
            {
                Point q=TileAt(i.Center);
                if(!Visible(p,q))continue;
                if(i.type==ItemID.Pwnhammer&&!has)hammerSeen=q;
                if(!WallReward(i)&&!(has&&i.IsACoin&&wallSeen is Point ws&&Math.Abs(q.X-ws.X)<18&&Math.Abs(q.Y-ws.Y)<18))continue;
                if(i.type!=ItemID.Pwnhammer&&!has)continue; // no distractions until the hammer is earned
                if(Unsafe(q)||ignoredWallDrops.Contains(i.whoAmI))continue;
                float d=Vector2.DistanceSquared(p.Center,i.Center);
                if(d<score){best=i;score=d;}
            }
            if(best!=null)
            {
                Point at=TileAt(best.Center);
                if(wallDropId!=best.whoAmI)
                {
                    wallDropId=best.whoAmI;wallDropAge=0;wallDropTarget=null;Legs.Forget();
                    BotLog.Write($"hardmode Wall drop: {best.Name} at {at}",true);
                }
                if(++wallDropAge>1800)
                {
                    BotLog.Write($"hardmode could not reach {best.Name} at {at}, retrying from the last seen Wall position",true);
                    if(has)ignoredWallDrops.Add(best.whoAmI);
                    wallDropId=-1;wallDropTarget=null;Legs.Forget();wallSweep++;
                    return default;
                }
                wallLootQuiet=0;Doing="collecting Wall loot: "+best.Name;
                if(Stash.FreeSlots(p)==0 && ActiveTicks%60==0)Stash.TossOne(p);
                if(score<36*36&&Collision.CanHitLine(p.position,p.width,p.height,best.position,best.width,best.height))return default;
                // Item position is its centre; the standing goal is the row of
                // the feet. Demand actual pickup rather than accepting a nearby
                // ledge on the far side of a solid loot-box wall.
                Point goal=new(at.X,at.Y);
                if(wallDropTarget!=goal || Legs.Want is not SpotGoal || Legs.Finished)
                {wallDropTarget=goal;Legs.Begin(new SpotGoal(goal.X,goal.Y,0));}
                // When the planner considers us arrived but the loot is behind
                // a solid reachable block, mine that block using ordinary inputs.
                if(score<80*80&&!Collision.CanHitLine(p.position,p.width,p.height,best.position,best.width,best.height))
                {
                    Vector2 diff=best.Center-p.Center;float length=diff.Length();
                    if(length>1)
                    {
                        for(float d=16;d<length;d+=8)
                        {
                            Point q=TileAt(p.Center+diff*d/length);
                            if(!Visible(p,q)||!Grid.Blocks(q.X,q.Y))continue;
                            if(Reach(p,q)&&!Unsafe(q)&&Grid.DigTicks(q.X,q.Y,PickPower(p),15)>0&&Pack.Hold(p,Pack.BestPick(p)))
                                return new Inputs{Use=true,Aim=Center(q)};
                            break;
                        }
                    }
                }
                return Legs.Tick(p);
            }
            wallDropId=-1;wallDropTarget=null;
            if(has)
            {
                Doing="checking nearby Wall rewards";
                if(++wallLootQuiet>=90){Next(Stage.Molten);return default;}
                return default;
            }
            // If the loot isn't currently visible, do not wander around spawn.
            // Go back to the previously seen Wall/hammer on the known bridge.
            Point? remembered=hammerSeen is Point lastHammer?new Point(lastHammer.X,wallApproach?.Y??lastHammer.Y):wallApproach??wallSeen;
            if(remembered is Point near)
            {
                Spot here=Runner.Where(p);
                int[] sweep={0,20,-20,40,-40,60,-60};
                int x=Math.Clamp(near.X+sweep[wallSweep%sweep.Length],60,Main.maxTilesX-61);
                Doing=$"returning to the seen Wall loot at ({x},{near.Y})";
                if(Math.Abs(here.X-x)<=3&&Math.Abs(here.Y-near.Y)<=7)
                {wallSweep++;Legs.Forget();return default;}
                if(Legs.Want is not SpotGoal g||g.Target.X!=x||g.Target.Y!=near.Y||Legs.Finished)
                    Legs.Begin(new SpotGoal(x,near.Y,3));
                return Legs.Tick(p);
            }
            Doing="looking for the Wall loot in the underworld";
            return Explore(p,Main.UnderworldLayer+18);
        }

        // The nearest visible useful drop, never the world item list outside the viewport.
        bool TryLoot(Player p,out Inputs io)
        {
            io=default;
            bool Want(Item i)
            {
                if(Current==Stage.Hammer)return i.type==ItemID.Pwnhammer;
                if(i.type is ItemID.Pwnhammer or ItemID.LifeCrystal or ItemID.MechanicalWorm)return true;
                if(i.IsACoin||i.healLife>0||i.type==ItemID.Heart||i.ammo==AmmoID.Arrow)
                    return Vector2.Distance(p.Center,i.Center)<80;
                if(i.type==ItemID.StoneBlock||Gear.IsWood(i))return Vector2.Distance(p.Center,i.Center)<96;
                if(i.type==ItemID.Hellstone && Current!=Stage.Molten || i.type==ItemID.Obsidian && Current!=Stage.Molten)return false;
                return RouteItem(i);
            }
            Item best=null;float score=float.MaxValue;
            foreach(Item i in Main.ActiveItems)
            {
                Point q=TileAt(i.Center);
                if(!Visible(p,q)||!Want(i)||Unsafe(q))continue;
                if(skippedDrops.TryGetValue((i.type,q.X,q.Y),out int until)&&until>ActiveTicks)continue;
                float distance=Vector2.Distance(p.Center,i.Center);
                float s=distance+(i.IsACoin?180:i.healLife>0?50:0);
                if(s<score){best=i;score=s;}
            }
            if(best==null){lootIndex=-1;return false;}
            if(best.whoAmI!=lootIndex){lootIndex=best.whoAmI;lootTicks=0;lootDeadline=ActiveTicks+900;Legs.Forget();}
            if(ActiveTicks>lootDeadline||++lootTicks>900)
            {
                Point b=TileAt(best.Center);skippedDrops[(best.type,b.X,b.Y)]=ActiveTicks+3600;lootIndex=-1;
                Legs.Forget();return false;
            }
            if(Stash.FreeSlots(p)<2)Protect(p);
            Point at=TileAt(best.Center);
            Doing="collecting "+best.Name;
            if(Vector2.Distance(p.Center,best.Center)<36)return true; // let vanilla pickup finish
            if(Legs.Want is not SpotGoal goal || Math.Abs(goal.Target.X-at.X)>1 || Math.Abs(goal.Target.Y-at.Y)>1 || Legs.Finished)
                Legs.Begin(new SpotGoal(at.X,at.Y,1));
            io=Legs.Tick(p);return true;
        }

        Point? Find(Player p,Func<Point,Tile,bool> want,Func<Point,float> bonus=null)
        {
            Spot s=Runner.Where(p); Point here=new(s.X,s.Y);
            Point? best=null;float score=float.MaxValue;
            for(int x=Math.Max(46,here.X-58);x<=Math.Min(Main.maxTilesX-46,here.X+58);x++)
                for(int y=Math.Max(46,here.Y-32);y<=Math.Min(Main.maxTilesY-46,here.Y+32);y++)
                {
                    Point q=new(x,y);
                    if(!InView(p,q)||skip.TryGetValue(q,out int until)&&until>ActiveTicks)continue;
                    Tile t=Main.tile[x,y];
                    if(!t.HasTile||!want(q,t)||!Visible(p,q))continue;
                    float d=Math.Abs(x-here.X)+1.5f*Math.Abs(y-here.Y)-(bonus?.Invoke(q)??0);
                    if(d<score){score=d;best=q;}
                }
            return best;
        }
        void RememberEvil(Player p)
        {
            if(EvilHere(p)){evil=TileAt(p.Center);lastSeenEvil=ActiveTicks;return;}
            Point? q=Find(p,(a,t)=>EvilTile(t.TileType));
            if(q.HasValue){evil=q;lastSeenEvil=ActiveTicks;}
        }
        void ForgetTarget(bool failed=false)
        {
            if(failed&&target is Point q)skip[q]=ActiveTicks+3600*2;
            target=null;targetTicks=0;Legs.Forget();
        }
        Inputs WalkTo(Player p,Point q)
        {
            if(Legs.Want is not ReachGoal g||g.At!=q||Legs.Finished)Legs.Begin(new ReachGoal(q));
            return Legs.Tick(p);
        }
        bool Reach(Player p,Point q) => p.velocity.Y==0f && new ReachGoal(q).Done(Runner.Where(p)) && InView(p,q);

        Inputs Explore(Player p,int depth,bool surface=false)
        {
            Spot s=Runner.Where(p);
            if(surface && s.Y>Main.worldSurface+50 && recallTicks<180)
            {
                int slot=Pack.Slot(p,i=>i.type is ItemID.MagicMirror or ItemID.IceMirror or ItemID.RecallPotion);
                if(slot>=0){recallTicks++;if(Pack.Hold(p,slot))return new Inputs{Use=p.releaseUseItem||p.itemAnimation>0,Aim=p.Center};return default;}
            }
            if(s.X<250)heading=1;else if(s.X>Main.maxTilesX-250)heading=-1;
            if(Legs.Want==null||Legs.Finished||++exploreTicks>1200||Legs.Want is ReachGoal)
            {
                if(exploreTicks>1200 && Legs.Current==null)heading=-heading;
                exploreTicks=0;exploreLeg++;
                int x=Math.Clamp(s.X+heading*48,100,Main.maxTilesX-101);
                int y=Math.Clamp(depth+(surface?0:(exploreLeg%3-1)*24),65,Main.maxTilesY-75);
                Legs.Begin(new SpotGoal(x,y,surface?12:8));
            }
            // A torch is a real light source, not an ore radar. Only put it down on a nearby surface.
            if(!surface&&ActiveTicks%180==0&&p.velocity.Y==0f&&Pack.Slot(p,i=>i.type==ItemID.Torch)>=0)
            {
                Point q=new(s.X-1,s.Y);
                if(Grid.InBounds(q.X,q.Y)&&!Main.tile[q.X,q.Y].HasTile&&Grid.Support(q.X,q.Y+1)&&Pack.Hold(p,Pack.Slot(p,i=>i.type==ItemID.Torch)))
                    return new Inputs{Use=true,Aim=Center(q)};
            }
            return Legs.Tick(p);
        }

        Inputs Mine(Player p,int[] types,int depth,bool bombs=false)
        {
            if(target.HasValue&&targetPurpose!=1)ForgetTarget();
            if(target is Point old)
            {
                if(InView(p,old)&&!TileIs(old,targetType)){ForgetTarget();return default;}
                if(++targetTicks>1500){ForgetTarget(true);return default;}
            }
            if(!target.HasValue)
            {
                int power=PickPower(p);
                bool blast=bombs&&BombSlot(p)>=0&&power<(types.Contains((int)TileID.Hellstone)?65:55);
                // One scarce bomb should hit a vein, not a lone block. Score only tiles actually visible.
                float Vein(Point q)
                {
                    float n=0;
                    for(int x=q.X-3;x<=q.X+3;x++)for(int y=q.Y-3;y<=q.Y+3;y++)
                        if(Visible(p,new Point(x,y)) && Main.tile[x,y].HasTile && types.Contains((int)Main.tile[x,y].TileType))n++;
                    return n*2.5f;
                }
                target=Find(p,(q,t)=>types.Contains((int)t.TileType)&&!Unsafe(q)&&
                    (Grid.DigTicks(q.X,q.Y,power,15)>0 || blast),blast?Vein:null);
                if(target is Point found){targetType=Main.tile[found.X,found.Y].TileType;targetTicks=0;targetPurpose=1;}
            }
            if(target is not Point at)
            {
                if(TryPackStation(p,out Inputs packed))return packed;
                return Explore(p,depth);
            }
            if(!Reach(p,at))return WalkTo(p,at);
            int pick=Pack.BestPick(p), pow=PickPower(p);
            if(Grid.DigTicks(at.X,at.Y,pow,15)>0)
            {
                if(Pack.Hold(p,pick))return new Inputs{Use=true,Aim=Center(at)};
                return default;
            }
            if(bombs && BombSlot(p)>=0)
            {
                // Hellstone becomes blastable in Hardmode. Never invoke WorldGen mining or blast routines.
                // Stick the explosive to the deposit if possible, then retreat before the fuse expires.
                int slot=BombSlot(p);
                if(Has(p,ItemID.Gel)&&p.inventory[slot].type==ItemID.Bomb&&Make(p,ItemID.StickyBomb))return default;
                if(Has(p,ItemID.Gel)&&p.inventory[slot].type==ItemID.Dynamite&&Make(p,ItemID.StickyDynamite))return default;
                int explosive=p.inventory[slot].type;
                if(Pack.Hold(p,slot)&&p.releaseUseItem&&p.itemAnimation==0)
                {
                    blastAt=at;blastTicks=BigBomb(explosive)?230:200;
                    blastDir=p.Center.X<Center(at).X?-1:1;
                    BotLog.Write($"hardmode: throwing {new Item(explosive).Name} at {at}",true);
                    return new Inputs{Use=true,Aim=Center(at)};
                }
                return default;
            }
            ForgetTarget(true);return default;
        }
        Inputs Retreat(Player p)
        {
            blastTicks--;Doing="retreating from mining explosive";
            if(blastTicks==0){ForgetTarget();return default;}
            float dx=Math.Abs(p.Center.X-Center(blastAt).X);
            if(dx>260 || Vector2.Distance(p.Center,Center(blastAt))>290)return default;
            Spot s=Runner.Where(p);
            if(Legs.Want is not SpotGoal g||Math.Sign(g.Target.X-s.X)!=blastDir||Legs.Finished)
                Legs.Begin(new SpotGoal(Math.Clamp(s.X+blastDir*22,60,Main.maxTilesX-61),s.Y,2));
            return Legs.Tick(p);
        }

        // Station helpers. The normal recipe list determines ingredients and actual adjacency.
        // A portable station is put down with use-item, on a genuinely clear piece of floor.
        bool Adj(Player p,int tile){p.AdjTiles();return p.adjTile[tile];}
        Inputs Place(Player p,int item,int tile)
        {
            int slot=Pack.Slot(p,i=>i.type==item);
            if(slot<0)return default;
            TileObjectData data=TileObjectData.GetTileData(tile,0);
            int w=data?.Width??2,h=data?.Height??1,ox=data?.Origin.X??0,oy=data?.Origin.Y??h-1;
            Spot here=Runner.Where(p);
            if(placementType!=tile){placement=null;placeTicks=0;placementType=tile;}
            if(placement is Point bad&&++placeTicks>240){skip[bad]=ActiveTicks+3600;placement=null;placeTicks=0;}
            bool Fits(Point q)
            {
                if(skip.TryGetValue(q,out int until)&&until>ActiveTicks)return false;
                for(int x=q.X-ox;x<q.X-ox+w;x++)
                {
                    int floor=q.Y-oy+h;
                    if(!Grid.InBounds(x,floor)||!Grid.Solid(x,floor)||Main.tile[x,floor].Slope!=0||Main.tile[x,floor].IsHalfBlock||Grid.BadLiquid(x,floor))return false;
                    for(int y=q.Y-oy;y<floor;y++)
                    {
                        Tile t=Main.tile[x,y];
                        if((t.HasTile&&!Main.tileCut[t.TileType])||t.LiquidAmount>0)return false;
                    }
                }
                return true;
            }
            if(placement is Point current&&!Fits(current))placement=null;
            if(placement==null)
            {
                for(int d=1;d<=18&&placement==null;d++)
                    foreach(int dir in new[]{1,-1})
                        for(int dy=-3;dy<=3;dy++)
                        {
                            Point q=new(here.X+dir*d,here.Y+dy);
                            if(Visible(p,q)&&Fits(q)){placement=q;placeTicks=0;break;}
                        }
            }
            if(placement is not Point at)
            {
                if(Legs.Want is not FlatGoal||Legs.Finished)Legs.Begin(new FlatGoal());
                return Legs.Tick(p);
            }
            if(!Reach(p,at))return WalkTo(p,at);
            if(Pack.Hold(p,slot))
            {
                portable[at]=tile;
                return new Inputs{Use=true,Aim=Center(at)};
            }
            return default;
        }
        bool TryPackStation(Player p,out Inputs io)
        {
            io=default;
            foreach(var kv in portable.ToArray())
            {
                Point q=kv.Key;
                if(!Visible(p,q))continue;
                if(!TileIs(q,kv.Value)){portable.Remove(q);continue;}
                if(!Reach(p,q))continue;
                Doing="packing up the smithing station";
                if(Pack.Hold(p,Pack.BestPick(p)))io=new Inputs{Use=true,Aim=Center(q)};
                return true;
            }
            return false;
        }
        Inputs Station(Player p,int tile,int item,int depth)
        {
            if(Adj(p,tile))return default;
            if(Has(p,item))return Place(p,item,tile);
            Point? at=Find(p,(q,t)=>t.TileType==tile);
            return at is Point q?WalkTo(p,q):Explore(p,depth);
        }
        Inputs Bench(Player p)
        {
            if(Adj(p,TileID.WorkBenches))return default;
            int slot=Pack.Slot(p,i=>i.createTile==TileID.WorkBenches);
            if(slot>=0)return Place(p,p.inventory[slot].type,TileID.WorkBenches);
            if(Make(p,ItemID.WorkBench))return default;
            if(cooldown==0 && Gear.Make(p,r=>r.createItem.createTile==TileID.WorkBenches)){cooldown=6;return default;}
            Doing="gathering wood for workbench";
            return Wood(p,10);
        }
        Inputs Wood(Player p,int need)
        {
            if(Gear.Wood(p)>=need)return default;
            if(targetPurpose!=3){ForgetTarget();targetPurpose=3;}
            Point? tree=Find(p,(q,t)=>TreeGoal.Trunk(q.X,q.Y));
            if(tree is not Point q)return Explore(p,(int)Main.worldSurface-30,true);
            if(!Reach(p,q))return WalkTo(p,q);
            int axe=Pack.Slot(p,i=>i.axe>0);
            if(axe>=0&&Pack.Hold(p,axe))return new Inputs{Use=true,Aim=Center(q)};
            return default;
        }
        Inputs Furnace(Player p)
        {
            if(Adj(p,TileID.Furnaces))return default;
            if(Has(p,ItemID.Furnace))return Place(p,ItemID.Furnace,TileID.Furnaces);
            if(Has(p,ItemID.Hellforge))return Place(p,ItemID.Hellforge,TileID.Hellforge);
            if(Find(p,(q,t)=>t.TileType is TileID.Furnaces or TileID.Hellforge) is Point f)return WalkTo(p,f);
            if(Make(p,ItemID.Furnace))return default;
            if(Count(p,ItemID.StoneBlock)<20){Doing="getting stone for furnace";return Mine(p,new[]{(int)TileID.Stone},(int)Main.rockLayer+30);}
            if(Gear.Wood(p)<5)return Wood(p,5);
            if(Count(p,ItemID.Torch)<3) {if(Make(p,ItemID.Torch))return default;return Explore(p,(int)Main.worldSurface-30,true);}
            return Bench(p);
        }
        Inputs Anvil(Player p)
        {
            if(Adj(p,TileID.Anvils))return default;
            int slot=Pack.Slot(p,i=>i.createTile==TileID.Anvils);
            if(slot>=0)return Place(p,p.inventory[slot].type,TileID.Anvils);
            if(Find(p,(q,t)=>t.TileType is TileID.Anvils or TileID.MythrilAnvil) is Point f)return WalkTo(p,f);
            if(soft<0)soft=Choose(p,Soft);
            if(soft<0)return SeekMetal(p,Soft,"iron or lead",out soft);
            Metal m=Soft[soft];
            if(Make(p,m.Anvil))return default;
            if(Bars(p,m)>=BarCost(m.Anvil,m.Bar))return Bench(p);
            if(Make(p,m.Bar))return default;
            if(Count(p,m.Ore)>=OreCost(m.Bar,m.Ore))return Furnace(p);
            return Mine(p,new[]{m.Tile},(int)Main.rockLayer+30);
        }
        Inputs HardAnvil(Player p,Metal m)
        {
            if(Adj(p,TileID.MythrilAnvil))return default;
            int slot=Pack.Slot(p,i=>i.createTile==TileID.MythrilAnvil);
            if(slot>=0)return Place(p,p.inventory[slot].type,TileID.MythrilAnvil);
            if(Find(p,(q,t)=>t.TileType==TileID.MythrilAnvil) is Point f)return WalkTo(p,f);
            if(Make(p,m.Anvil))return default;
            if(Bars(p,m)>=BarCost(m.Anvil,m.Bar))return Anvil(p);
            return GetBars(p,m,BarCost(m.Anvil,m.Bar));
        }
        Inputs GetBars(Player p,Metal m,int count)
        {
            if(Bars(p,m)>=count)return default;
            if(Potential(p,m)>=count)
            {
                if(Make(p,m.Bar))return default;
                return Furnace(p);
            }
            Doing=$"mining {new Item(m.Ore).Name}: {Potential(p,m)}/{count} bars";
            return Mine(p,new[]{m.Tile},(int)Math.Min(Main.rockLayer+100,Main.UnderworldLayer-150));
        }
        Inputs Forge(Player p,Metal m,int item,bool advanced)
        {
            if(Make(p,item))return default;
            int cost=BarCost(item,m.Bar);
            if(cost==0){End("missing gear recipe for "+new Item(item).Name);return default;}
            int extra=advanced&&!Adj(p,TileID.MythrilAnvil)&&!Has(p,m.Anvil)?BarCost(m.Anvil,m.Bar):0;
            if(Bars(p,m)<cost+extra)return GetBars(p,m,cost+extra);
            return advanced?HardAnvil(p,m):Anvil(p);
        }
        int Choose(Player p,Metal[] choices)
        {
            for(int j=0;j<choices.Length;j++)if(choices[j].Pick>0&&Has(p,choices[j].Pick)||choices[j].Repeater>0&&Has(p,choices[j].Repeater))return j;
            int best=-1,amount=0;
            for(int j=0;j<choices.Length;j++)if(Count(p,choices[j].Ore)+Bars(p,choices[j])*OreCost(choices[j].Bar,choices[j].Ore)>amount){best=j;amount=Count(p,choices[j].Ore)+Bars(p,choices[j])*OreCost(choices[j].Bar,choices[j].Ore);}
            return best;
        }
        Inputs SeekMetal(Player p,Metal[] choices,string label,out int picked)
        {
            picked=-1;
            Doing="looking for "+label;
            Point? q=Find(p,(a,t)=>choices.Any(m=>m.Tile==t.TileType)&&!Unsafe(a));
            if(q is Point at){picked=Array.FindIndex(choices,m=>m.Tile==Main.tile[at.X,at.Y].TileType);return default;}
            return Explore(p,(int)Math.Min(Main.rockLayer+90,Main.UnderworldLayer-150));
        }

        // Isolated post-Wall procurement. Until the shopping and obsidian gates
        // have both passed, this job never targets hellstone or descends into hell.
        enum MoltenPhase { Home, Shop, Obsidian, Hellstone, Forge }
        MoltenPhase moltenPhase;
        int moltenDeaths = -1, moltenObsidian = -1, moltenShopBought, moltenHealBought, moltenRecall,
            moltenVisit, moltenTradeAt, moltenScanAt, moltenFuseSlotCount, moltenGoalAge, moltenFundUntil;
        uint moltenFuseUntil;
        Point? moltenDeposit, moltenLaunch, moltenObsidianSource, moltenDrop;
        bool moltenShot, moltenRetreatForHealth;
        readonly Dictionary<Point,int> moltenAvoid = new();
        // Only observed cells are used. A lane is cut with the carried pick,
        // then the bot walks back to a real solid roof before using dynamite.
        sealed class HellTunnel
        {
            public Point Ore, Launch, Face, Cursor;
            public int Dir, Phase, Age;
            public Point? PendingPlace;
            public readonly HashSet<Point> Placed = new();
            public int OreBefore, LastOre, LastDrops;
            public Vector2? LastBlast;
        }
        HellTunnel hellTunnel;
        int hellOreLogged=-1;
        // A known, actually visited obsidian site survives every return to town.
        Point? obsidianSite, obsidianFrontier, fluidTarget, fluidStand;
        bool obsidianResume;
        int obsidianResumeTicks, obsidianBand, obsidianNextScan, obsidianLastProgress, bucketPrep,
            obsidianSearchTicks, observedLavaDepth, prepTicks, ammoShopTicks, hellSurveyAt, hellResumeTicks;
        Point? fluidVerify, hellTrail;
        int fluidVerifyBefore;
        bool hellResume;
        int
            fluidKind, fluidAge, fluidBefore=-1, fluidSettle, fluidNextScan;
        readonly Dictionary<Point,int> fluidAvoid=new();
        public bool AllowShelter
        {
            get
            {
                if(Current==Stage.Hammer&&wallClearUntil!=0)return false;
                if(Current!=Stage.Molten)return true;
                if(moltenFuseUntil!=0||hellTunnel!=null)return false;
                Player p=Main.LocalPlayer;
                // During a real recall retreat, hiding in a box delays the
                // exit and has killed the bot against phasing enemies.
                if((moltenPhase==MoltenPhase.Home||p.statLife<p.statLifeMax2*.5f)&&RecallSlot(p)>=0)return false;
                return true;
            }
        }
        static int RecallSlot(Player p)=>Pack.Slot(p,i=>i.type is ItemID.MagicMirror or ItemID.IceMirror or ItemID.RecallPotion);
        static int Sticks(Player p) => Pack.Count(p,i=>BigBomb(i.type));
        static int Drinks(Player p) => Pack.Count(p,i=>i.potion&&i.healLife>0);
        static bool InHell(Player p) => Runner.Where(p).Y>=Main.UnderworldLayer;
        static bool NearHome(Player p) => Math.Abs(Runner.Where(p).X-Main.spawnTileX)<65 &&
            Runner.Where(p).Y<=Main.worldSurface+25;

        void MoltenGo(MoltenPhase phase)
        {
            if(moltenPhase!=phase)BotLog.Write($"molten route {moltenPhase} -> {phase} at {ActiveTicks/60.0:0}s",true);
            moltenPhase=phase; moltenVisit=ActiveTicks; moltenRecall=0; moltenTradeAt=0; moltenFundUntil=0;
            moltenDeposit=null; moltenLaunch=null; moltenDrop=null; moltenScanAt=0; moltenGoalAge=0; hellTunnel=null;
            fluidTarget=null;fluidStand=null;fluidAge=0;fluidBefore=-1;fluidSettle=0;fluidVerify=null;
            if(phase==MoltenPhase.Shop){prepTicks=0;ammoShopTicks=0;}
            if(phase==MoltenPhase.Obsidian){obsidianResume=obsidianSite!=null;obsidianResumeTicks=0;}
            if(phase==MoltenPhase.Hellstone){hellResume=hellTrail!=null;hellResumeTicks=0;}
            ForgetTarget(); exploreTicks=1201; exploreLeg=0;
        }
        Inputs MoltenHome(Player p)
        {
            Doing=moltenRetreatForHealth?"molten: returning home to heal":"molten: returning home to resupply";
            if(NearHome(p)){MoltenGo(MoltenPhase.Shop);return default;}
            int slot=Pack.Slot(p,i=>i.type is ItemID.MagicMirror or ItemID.IceMirror or ItemID.RecallPotion);
            if(slot>=0&&moltenRecall++<180)
            {
                if(Pack.Hold(p,slot))return new Inputs{Use=p.releaseUseItem||p.itemAnimation>0,Aim=p.Center};
                return default;
            }
            Spot s=Runner.Where(p);
            // First escape the underworld/cavern vertically. A direct goal at spawn
            // used to send it across hundreds of exposed columns of lava.
            if(s.Y>Main.worldSurface+40)
            {
                if(Legs.Want is not SpotGoal || Legs.Finished || ++moltenGoalAge>1800)
                {
                    moltenGoalAge=0;
                    int x=Math.Clamp(s.X+Math.Sign(Main.spawnTileX-s.X)*8,60,Main.maxTilesX-61);
                    Legs.Begin(new SpotGoal(x,Math.Max((int)Main.worldSurface+12,s.Y-55),5));
                }
                return Legs.Tick(p);
            }
            if(Legs.Want is not SpotGoal g||g.Target.X!=Main.spawnTileX||Legs.Finished)
                Legs.Begin(new SpotGoal(Main.spawnTileX,Main.spawnTileY-1,8));
            return Legs.Tick(p);
        }
        static long MoltenPrice(Player p,NPC n,int type)
        {
            p.currentShoppingSettings=Main.ShopHelper.GetShoppingSettings(p,n);
            if(NPCShopDatabase.TryGetNPCShop(NPCShopDatabase.GetShopName(n.type),out var shop))
                foreach(var e in shop.ActiveEntries)
                    if(e.Item.type==type&&e.Conditions.All(c=>c.IsMet()))
                    {p.GetItemExpectedPrice(e.Item,out _,out long price);return price;}
            return 0;
        }
        void MoltenSell(Player p)
        {
            long before=Market.Purse(p);int sold=0;
            // Protect real route materials and tools, not cosmetics or spare weapons.
            for(int i=0;i<50;i++)
                if(!RouteItem(p.inventory[i])&&Market.Spare(p,p.inventory[i],i))
                {
                    string name=p.inventory[i].Name;int amount=p.inventory[i].stack;
                    if(p.SellItem(p.inventory[i])){p.inventory[i].TurnToAir();sold++;BotLog.Write($"molten sold {name} x{amount}");}
                }
            if(sold>0)BotLog.Write($"molten sold {sold} stacks for {(Market.Purse(p)-before)/10000.0:0.00}g, purse={Market.Purse(p)}",true);
        }
        static int MoltenBuy(Player p,int type,long price,int count,long reserve=0)
        {
            if(price<=0)return 0;
            int bought=0;
            while(bought<count&&Market.Purse(p)>=price+reserve)
            {
                // Don't pay for something that doesn't fit. Count the actual bag
                // increase, not the attempted purchase.
                if(!p.inventory.Take(50).Any(i=>i.IsAir||i.type==type&&i.stack<i.maxStack))break;
                int before=Count(p,type);
                if(!p.BuyItem(price))break;
                p.GetItem(p.whoAmI,new Item(type),GetItemSettings.NPCEntityToPlayerInventorySettings);
                int added=Count(p,type)-before;
                if(added<=0)break;
                bought+=added;
            }
            return bought;
        }
        Inputs MoltenShop(Player p,int obs)
        {
            int sticks=Sticks(p);
            bool needDrink=moltenHealBought==0||Drinks(p)<3;
            bool needSticks=moltenShopBought<30||sticks<5;
            bool needArrows=!needDrink&&!needSticks&&moltenShopBought>=30&&ammoShopTicks<900&&
                Pack.Slot(p,i=>i.useAmmo==AmmoID.Arrow)>=0&&Pack.Count(p,i=>i.ammo==AmmoID.Arrow)<120&&Market.Purse(p)>6000;
            if(needArrows)ammoShopTicks++;
            if(!needDrink&&!needSticks&&!needArrows)
            {
                if(moltenRetreatForHealth&&p.statLife<p.statLifeMax2*0.85f)
                {
                    Doing="waiting at home to heal";
                    return default; // Stash/vanilla handle normal healing and regeneration.
                }
                if(MoltenPrepare(p,out Inputs prep))return prep;
                moltenRetreatForHealth=false;
                BotLog.Write($"molten stocked: {sticks} dynamite, {Drinks(p)} healing potions, purse={Market.Purse(p)}",true);
                MoltenGo(Count(p,ItemID.Obsidian)>=obs?MoltenPhase.Hellstone:MoltenPhase.Obsidian);return default;
            }
            // Look for town NPCs only within the rendered viewport. Merchant first
            // so explosives cannot eat the potion budget.
            NPC seller=null;
            int want=needDrink||needArrows?NPCID.Merchant:NPCID.Demolitionist;
            foreach(NPC n in Main.ActiveNPCs)
                if(n.type==want&&Visible(p,TileAt(n.Center)) &&
                    (seller==null||Vector2.DistanceSquared(p.Center,n.Center)<Vector2.DistanceSquared(p.Center,seller.Center)))seller=n;
            Doing=$"molten: shopping for {(needDrink?"healing potions":needArrows?"arrows":"dynamite")} ({sticks}/30 sticks, {Market.Purse(p)/10000f:0.00}g)";
            if(ActiveTicks<moltenFundUntil)return MoltenEarn(p);
            if(seller!=null)
            {
                Point at=TileAt(seller.Bottom-new Vector2(0,8));
                if(Vector2.Distance(p.Center,seller.Center)>76||p.velocity.Y!=0)
                    return WalkTo(p,at);
                if(ActiveTicks<moltenTradeAt)return default;
                moltenTradeAt=ActiveTicks+180;
                p.SetTalkNPC(seller.whoAmI);
                MoltenSell(p);
                if(needArrows)
                {
                    int arrows=Pack.Count(p,i=>i.ammo==AmmoID.Arrow);
                    int added=MoltenBuy(p,ItemID.WoodenArrow,MoltenPrice(p,seller,ItemID.WoodenArrow),300-arrows,5000);
                    BotLog.Write($"molten bought {added} wooden arrows",true);
                    ammoShopTicks=900; // no endless extra shopping trip
                }
                else if(needDrink)
                {
                    int type=ItemID.HealingPotion;
                    long price=MoltenPrice(p,seller,type);
                    if(price<=0){type=ItemID.LesserHealingPotion;price=MoltenPrice(p,seller,type);}
                    int bought=MoltenBuy(p,type,price,Math.Max(moltenHealBought==0?1:0,8-Drinks(p)));
                    moltenHealBought+=bought;
                    BotLog.Write($"molten bought {bought} healing potions, purse={Market.Purse(p)}",true);
                    // At the Merchant, stock ordinary ammunition with actual
                    // remaining funds. Don't spend the initial dynamite budget.
                    int arrows=Pack.Count(p,i=>i.ammo==AmmoID.Arrow);
                    if(moltenShopBought>=30&&arrows<300)
                    {
                        int added=MoltenBuy(p,ItemID.WoodenArrow,MoltenPrice(p,seller,ItemID.WoodenArrow),300-arrows,5000);
                        if(added>0)BotLog.Write($"molten bought {added} wooden arrows",true);
                    }
                }
                else
                {
                    long price=MoltenPrice(p,seller,ItemID.Dynamite);
                    int bought=MoltenBuy(p,ItemID.Dynamite,price,Math.Max(30-moltenShopBought,30-sticks),0);
                    moltenShopBought+=bought;
                    BotLog.Write($"hardmode bought {bought} dynamite; have {Sticks(p)}, price={price}, purse={Market.Purse(p)}",true);
                }
                p.SetTalkNPC(-1);Main.playerInventory=false;
                if((needDrink&&Drinks(p)<3)||(!needDrink&&(moltenShopBought<30||Sticks(p)<5)))
                {
                    Doing="molten: insufficient money for supplies";
                    moltenTradeAt=ActiveTicks+600;
                    moltenFundUntil=ActiveTicks+2700;
                    ForgetTarget();
                    BotLog.Write("molten insufficient purse: seeking visible loot to sell",true);
                }
                return default;
            }
            if((ActiveTicks-moltenVisit)%1800<2)
                BotLog.Write($"molten vendor not visible: {(needDrink?"Merchant":"Demolitionist")}, purse={Market.Purse(p)}",true);
            if(p.statLife<p.statLifeMax2*0.8f&&!Main.dayTime)
            {
                Doing="waiting for daylight and healing near town";
                return default;
            }
            // Sweep the town along adjacent columns, including village sites farther
            // from spawn. Every NPC decision requires current on-screen visibility.
            Spot here=Runner.Where(p);
            if(Legs.Want is not SpotGoal || Legs.Finished || ++moltenGoalAge>900)
            {
                moltenGoalAge=0;
                if(here.X<Main.spawnTileX-350)heading=1;
                else if(here.X>Main.spawnTileX+350)heading=-1;
                int x=Math.Clamp(here.X+heading*40,60,Main.maxTilesX-61);
                Legs.Begin(new SpotGoal(x,Main.spawnTileY-1,9));
            }
            return Legs.Tick(p);
        }
        // Spend no time on a new mining trip for gear. Use only ore, bars,
        // stations and buff potions already earned before/during this stage.
        static readonly (int Ore,int Bar,int Pick,int Head,int Body,int Legs)[] ExpeditionMetals={
            (ItemID.PlatinumOre,ItemID.PlatinumBar,ItemID.PlatinumPickaxe,ItemID.PlatinumHelmet,ItemID.PlatinumChainmail,ItemID.PlatinumGreaves),
            (ItemID.GoldOre,ItemID.GoldBar,ItemID.GoldPickaxe,ItemID.GoldHelmet,ItemID.GoldChainmail,ItemID.GoldGreaves),
            (ItemID.TungstenOre,ItemID.TungstenBar,ItemID.TungstenPickaxe,ItemID.TungstenHelmet,ItemID.TungstenChainmail,ItemID.TungstenGreaves),
            (ItemID.SilverOre,ItemID.SilverBar,ItemID.SilverPickaxe,ItemID.SilverHelmet,ItemID.SilverChainmail,ItemID.SilverGreaves),
            (ItemID.LeadOre,ItemID.LeadBar,ItemID.LeadPickaxe,ItemID.LeadHelmet,ItemID.LeadChainmail,ItemID.LeadGreaves),
            (ItemID.IronOre,ItemID.IronBar,ItemID.IronPickaxe,ItemID.IronHelmet,ItemID.IronChainmail,ItemID.IronGreaves)
        };
        bool MoltenPrepare(Player p,out Inputs io)
        {
            io=default;
            if(++prepTicks>3600||Runner.Where(p).Y>Main.worldSurface+25)return false;
            // Choose a legitimate pick capable of mining obsidian, reserving
            // gold/platinum for that purpose instead of using it on armor.
            int output=0,bar=0,ore=0,need=0,bestGain=0;
            foreach(var m in ExpeditionMetals)
            {
                int cost=BarCost(m.Pick,m.Bar);
                if(PickPower(p)<55&&new Item(m.Pick).pick>=55&&cost>0&&Gear.Wood(p)>=4&&
                    Count(p,m.Bar)+Count(p,m.Ore)/OreCost(m.Bar,m.Ore)>=cost)
                {output=m.Pick;bar=m.Bar;ore=m.Ore;need=cost;break;}
            }
            if(output==0)
            {
                foreach(var m in ExpeditionMetals)
                {
                    if(PickPower(p)<55&&(m.Bar==ItemID.GoldBar||m.Bar==ItemID.PlatinumBar))continue;
                    int[] pieces={m.Head,m.Body,m.Legs};
                    for(int slot=0;slot<3;slot++)
                    {
                        int item=pieces[slot],cost=BarCost(item,m.Bar),gain=new Item(item).defense-p.armor[slot].defense;
                        if(gain<2||gain<=bestGain||cost<=0||Own(p,item)||Count(p,m.Bar)+Count(p,m.Ore)/OreCost(m.Bar,m.Ore)<cost)continue;
                        output=item;bar=m.Bar;ore=m.Ore;need=cost;bestGain=gain;
                    }
                }
            }
            if(output!=0)
            {
                Doing="molten: preparing earned "+new Item(output).Name;
                if(cooldown>0)return true;
                if(Count(p,bar)<need)
                {
                    if(Make(p,bar))return true;
                    if(Has(p,ItemID.Furnace)||Has(p,ItemID.Hellforge)||Find(p,(q,t)=>t.TileType is TileID.Furnaces or TileID.Hellforge)!=null)
                    {io=Furnace(p);return true;}
                }
                else
                {
                    if(Make(p,output)){BotLog.Write($"molten preparedness crafted {new Item(output).Name}",true);return true;}
                    if(!Adj(p,TileID.Anvils)&&(p.inventory.Any(i=>i.createTile==TileID.Anvils)||Find(p,(q,t)=>t.TileType==TileID.Anvils)!=null))
                    {io=Anvil(p);return true;}
                }
            }
            // Use actual consumables through the normal item-use controls.
            foreach(int buff in new[]{BuffID.Invisibility,BuffID.Ironskin,BuffID.Regeneration,BuffID.Endurance,BuffID.Swiftness})
            {
                if(p.HasBuff(buff))continue;
                int slot=Pack.Slot(p,i=>i.buffType==buff&&i.consumable);
                if(slot<0)continue;
                Doing="molten: drinking expedition buff";
                if(Pack.Hold(p,slot)&&p.releaseUseItem&&p.itemAnimation==0)io=new Inputs{Use=true,Aim=p.Center};
                return true;
            }
            // Opportunistic, never require an additional NPC or delay the trip.
            if(prepTicks%60==1&&Pack.Slot(p,i=>i.useAmmo==AmmoID.Bullet)>=0&&Pack.Count(p,i=>i.ammo==AmmoID.Bullet)<150)
            {
                foreach(NPC n in Main.ActiveNPCs)
                    if(n.type==NPCID.ArmsDealer&&Visible(p,TileAt(n.Center))&&Vector2.Distance(p.Center,n.Center)<76)
                    {
                        p.SetTalkNPC(n.whoAmI);
                        int added=MoltenBuy(p,ItemID.MusketBall,MoltenPrice(p,n,ItemID.MusketBall),200-Pack.Count(p,i=>i.ammo==AmmoID.Bullet),5000);
                        p.SetTalkNPC(-1);Main.playerInventory=false;
                        if(added>0)BotLog.Write($"molten bought {added} musket balls with earned money",true);
                        break;
                    }
            }
            return false;
        }

        Inputs MoltenEarn(Player p)
        {
            Doing="molten: collecting visible loot to pay for supplies";
            if(p.chest>=0)
            {
                Terraria.UI.ChestUI.LootAll();p.chest=-1;Main.playerInventory=false;
                ForgetTarget();return default;
            }
            if(targetPurpose!=4){ForgetTarget();targetPurpose=4;}
            if(target is Point old&&(!InView(p,old)||++targetTicks>450||!TileIs(old,targetType)))ForgetTarget(true);
            if(target==null&&ActiveTicks>=moltenScanAt)
            {
                moltenScanAt=ActiveTicks+30;
                target=Find(p,(q,t)=>MoltenDry(p,q,2)&&
                    (t.TileType==TileID.Pots || TileID.Sets.BasicChest[t.TileType]&&
                     t.TileFrameX%36==0&&t.TileFrameY%36==0&&!Chest.IsLocked(q.X,q.Y)&&
                     !(t.TileType==TileID.Containers2&&t.TileFrameX/36==4)));
                if(target is Point seen){targetType=Main.tile[seen.X,seen.Y].TileType;targetTicks=0;targetPurpose=4;}
            }
            if(target is Point at)
            {
                if(!Reach(p,at))return WalkTo(p,at);
                if(targetType!=TileID.Pots)
                {
                    skip[at]=ActiveTicks+3600*10;ForgetTarget();
                    return new Inputs{Interact=p.releaseUseTile,Aim=Center(at)};
                }
                if(Pack.Hold(p,Pack.BestPick(p)))return new Inputs{Use=true,Aim=Center(at)};
                return default;
            }
            return Explore(p,(int)Main.worldSurface+28);
        }

        // Check the complete Moore neighbourhood, especially *below* a drop.
        // Unknown/offscreen cells are not candidates for excavation or pickup.
        static bool MoltenDry(Player p,Point q,int radius=1)
        {
            for(int x=q.X-radius;x<=q.X+radius;x++)
                for(int y=q.Y-radius;y<=q.Y+radius;y++)
                    if(!Grid.InBounds(x,y)||!InView(p,new Point(x,y))||Grid.BadLiquid(x,y))return false;
            return true;
        }
        static bool MoltenCovered(Player p,Spot s)
        {
            if(!MoltenDry(p,new Point(s.X,s.Y-1),3))return false;
            // A solid roof and solid floor across the player's width. No
            // platforms/house backwalls count as protective cover.
            return Grid.Solid(s.X,s.Y-3)&&Grid.Solid(s.X+1,s.Y-3)&&
                   Grid.Solid(s.X,s.Y+1)&&Grid.Solid(s.X+1,s.Y+1);
        }
        static bool MoltenAshEntrance(Player p,Point q)
        {
            if(!MoltenDry(p,q,4))return false;
            // A nearby ash/stone roof/floor or a solid ash pocket that the
            // ordinary pathfinder can carve. Avoid exposed bridge segments.
            return Grid.Solid(q.X,q.Y-3)&&Grid.Solid(q.X+1,q.Y-3)&&
                   Grid.Solid(q.X,q.Y+1)&&Grid.Solid(q.X+1,q.Y+1)&&
                   (TileIs(new Point(q.X,q.Y-3),TileID.Ash)||TileIs(new Point(q.X,q.Y+1),TileID.Ash)||
                    TileIs(q,TileID.Ash));
        }
        bool MoltenDropInput(Player p,int type,out Inputs io)
        {
            io=default;Item best=null;float distance=float.MaxValue;
            foreach(Item i in Main.ActiveItems)
            {
                if(i.type!=type)continue;
                Point at=TileAt(i.Center);
                if(!Visible(p,at)||!MoltenDry(p,at,2)||moltenAvoid.TryGetValue(at,out int until)&&until>ActiveTicks)continue;
                float d=Vector2.DistanceSquared(p.Center,i.Center);
                if(d<distance){distance=d;best=i;}
            }
            if(best==null){if(moltenDrop!=null)Legs.Forget();moltenDrop=null;return false;}
            Point q=TileAt(best.Center);
            if(moltenDrop!=q){moltenDrop=q;moltenGoalAge=0;Legs.Forget();}
            if(++moltenGoalAge>600){moltenAvoid[q]=ActiveTicks+1800;moltenDrop=null;Legs.Forget();return false;}
            if(type==ItemID.Obsidian)moltenObsidianSource=q;
            Doing=$"molten: collecting dry {best.Name} at {q}";
            if(distance>28*28)
            {
                if(Legs.Want is not SpotGoal g||g.Target.X!=q.X||g.Target.Y!=q.Y||Legs.Finished)
                    Legs.Begin(new SpotGoal(q.X,q.Y,1));
                io=Legs.Tick(p);
            }
            return true;
        }
        void MoltenReject()
        {
            if(moltenDeposit is Point q)moltenAvoid[q]=ActiveTicks+3600;
            moltenDeposit=null;moltenLaunch=null;hellTunnel=null;moltenScanAt=ActiveTicks+15;moltenGoalAge=0;Legs.Forget();
        }
        Point? MoltenLaunchPoint(Player p,Point ore,bool hell)
        {
            Spot here=Runner.Where(p);
            Point? best=null;float score=float.MaxValue;
            // Select the stand location, not the ore itself. Never walk into
            // hellstone to throw. 11-16 tiles horizontal separation.
            for(int d=11;d<=16;d++)
                foreach(int dir in new[]{-1,1})
                    for(int dy=-3;dy<=5;dy++)
                    {
                        Point q=new(ore.X+dir*d,ore.Y+dy);
                        if(!Visible(p,q)||!MoltenDry(p,q,4))continue;
                        if(hell&&!MoltenAshEntrance(p,q))continue;
                        if(!hell&&!Grid.Support(q.X,q.Y+1))continue;
                        float cost=Math.Abs(q.X-here.X)+2*Math.Abs(q.Y-here.Y)+(Grid.Solid(q.X,q.Y)?12:0);
                        if(cost<score){score=cost;best=q;}
                    }
            return best;
        }
        // An obsidian search is a round trip, not a fresh random expedition
        // from spawn each time. Prefer the last productive site over the depth
        // frontier, both observed while physically travelling in the caves.
        Inputs ObsidianExplore(Player p,int fallbackDepth)
        {
            Spot here=Runner.Where(p);
            if(obsidianResume && obsidianSite is Point saved)
            {
                if(Math.Abs(here.X-saved.X)<=6&&Math.Abs(here.Y-saved.Y)<=6 || ++obsidianResumeTicks>60*180)
                {obsidianResume=false;Legs.Forget();}
                else
                {
                    Doing=$"returning to the seen obsidian area {saved}";
                    if(Legs.Want is not SpotGoal g||g.Target.X!=saved.X||g.Target.Y!=saved.Y||Legs.Finished)
                        Legs.Begin(new SpotGoal(saved.X,saved.Y,5));
                    return Legs.Tick(p);
                }
            }
            if(!p.wet&&p.statLife>=p.statLifeMax2*.65f&&here.Y<Main.UnderworldLayer-20&&
                (obsidianFrontier==null||here.Y>obsidianFrontier.Value.Y+15))obsidianFrontier=new Point(here.X,here.Y);
            // Stay at the productive depth for several lateral probes, then
            // widen the vertical search instead of circling a barren shelf.
            obsidianSearchTicks++;
            int band=obsidianBand>0?obsidianBand:observedLavaDepth;
            // Probe the lava line instead of racing to the floor of the world.
            // Once a lava/water interface has been seen, explore it laterally.
            int depth=band>0?band:Math.Min(fallbackDepth,(int)Main.rockLayer+110+60*(obsidianSearchTicks/7200));
            if(band>0 && ActiveTicks-obsidianLastProgress>3600*3)
                depth=Math.Clamp(band+((obsidianSearchTicks/10800)%3-1)*35,(int)Main.rockLayer+20,Main.UnderworldLayer-25);
            return Explore(p,depth);
        }
        static int Buckets(Player p)=>Count(p,ItemID.EmptyBucket)+Count(p,ItemID.WaterBucket);
        bool PrepareBuckets(Player p,out Inputs io)
        {
            io=default;
            if(!NearHome(p)||Buckets(p)>=3||bucketPrep++>900||Math.Max(Count(p,ItemID.IronBar),Count(p,ItemID.LeadBar))<3)return false;
            Doing="molten: preparing real water buckets";
            if(Make(p,ItemID.EmptyBucket))
            {BotLog.Write($"molten crafted a bucket, total {Buckets(p)}",true);return true;}
            if(Adj(p,TileID.Anvils))return false;
            if(!p.inventory.Any(i=>i.createTile==TileID.Anvils)&&Find(p,(q,t)=>t.TileType==TileID.Anvils)==null)return false;
            io=Anvil(p);return true;
        }
        // Liquid operations are restricted to ordinary visible cells and dry,
        // existing ledges within actual interaction range. Never fill a lava
        // cell with a block, or stand in the prospective water/lava flow.
        static Point? FluidStand(Player p,Point target,bool dangerous)
        {
            Spot here=Runner.Where(p);Point? best=null;float cost=float.MaxValue;
            for(int dx=-4;dx<=3;dx++)for(int dy=-3;dy<=4;dy++)
            {
                Point q=new(target.X+dx,target.Y+dy);
                if(dangerous&&(Math.Abs(dx)<3||q.Y>target.Y))continue;
                if(!InView(p,q)||!new ReachGoal(target).Done(new Spot(q.X,q.Y))||!MoltenDry(p,new Point(q.X,q.Y-1),2))continue;
                bool ok=true;
                for(int x=q.X;x<=q.X+1;x++)
                {
                    ok&=Grid.Solid(x,q.Y+1)&&!Grid.Hurts(x,q.Y+1);
                    for(int y=q.Y-2;y<=q.Y;y++)ok&=!Grid.Blocks(x,y)&&!Grid.Damp(x,y)&&!Grid.Hurts(x,y);
                }
                if(!ok)continue;
                float score=Math.Abs(q.X-here.X)+Math.Abs(q.Y-here.Y)*2;
                if(score<cost){cost=score;best=q;}
            }
            return best;
        }
        static bool IsWater(int x,int y)=>Grid.InBounds(x,y)&&Main.tile[x,y].LiquidType==LiquidID.Water&&Main.tile[x,y].LiquidAmount>=120;
        bool FluidValid(Player p,Point q,int kind)
        {
            if(!Visible(p,q)||q.Y>=Main.UnderworldLayer-20)return false;
            Tile t=Main.tile[q.X,q.Y];
            if(kind==1)return IsWater(q.X,q.Y)&&MoltenDry(p,q,1);
            if(kind==2)return !t.HasTile&&t.LiquidAmount==0&&Grid.Lava(q.X,q.Y+1)
                &&Grid.Solid(q.X,q.Y+2)&&(Grid.Solid(q.X-1,q.Y+1)||Grid.Solid(q.X+1,q.Y+1));
            // Release a natural pool down into lava only through one ordinary
            // separator, never through a side/ceiling holding back lava.
            return Grid.Solid(q.X,q.Y)&&!Grid.Hurts(q.X,q.Y)&&!Grid.BadLiquid(q.X,q.Y)
                &&(IsWater(q.X,q.Y-1)||IsWater(q.X-1,q.Y)||IsWater(q.X+1,q.Y))&&Grid.Lava(q.X,q.Y+1)
                &&Grid.DigTicks(q.X,q.Y,PickPower(p),15)>0;
        }
        static int LocalObsidian(Player p,Point at)
        {
            int count=0;
            for(int x=at.X-4;x<=at.X+4;x++)for(int y=at.Y-4;y<=at.Y+4;y++)
                if(Visible(p,new Point(x,y))&&TileIs(new Point(x,y),TileID.Obsidian))count++;
            return count;
        }
        bool TryMoltenFluid(Player p,out Inputs io)
        {
            io=default;
            if(fluidSettle>0)
            {
                fluidSettle--;Doing="waiting for real water and lava to settle";
                if(fluidSettle==0&&fluidVerify is Point mix)
                {
                    int after=LocalObsidian(p,mix);
                    BotLog.Write($"molten liquid reaction at {mix}: visible obsidian {fluidVerifyBefore} -> {after}",true);
                    if(after>fluidVerifyBefore)
                    {
                        Spot h=Runner.Where(p);obsidianSite=new Point(h.X,h.Y);obsidianBand=mix.Y;
                        obsidianLastProgress=ActiveTicks;moltenObsidianSource=mix;
                    }
                    else fluidAvoid[mix]=ActiveTicks+3600;
                    fluidVerify=null;moltenScanAt=0;
                }
                return true;
            }
            if(fluidTarget is Point q && fluidStand is Point stand)
            {
                int empty=Count(p,ItemID.EmptyBucket),water=Count(p,ItemID.WaterBucket);
                bool changed=fluidBefore>=0&&(fluidKind==1?empty<fluidBefore:fluidKind==2?water<fluidBefore:InView(p,q)&&!Grid.Solid(q.X,q.Y));
                if(changed)
                {
                    BotLog.Write($"molten liquid {(fluidKind==1?"filled water bucket":fluidKind==2?"poured water":"opened water channel")} at {q}, water buckets={water}",true);
                    if(fluidKind!=1)fluidVerify=q;
                    fluidAvoid[q]=ActiveTicks+600;fluidTarget=null;fluidStand=null;fluidBefore=-1;fluidAge=0;fluidSettle=fluidKind==1?15:180;
                    Legs.Forget();return true;
                }
                if(++fluidAge>900 || fluidBefore<0&&InView(p,q)&&!FluidValid(p,q,fluidKind))
                {fluidAvoid[q]=ActiveTicks+1800;fluidTarget=null;fluidStand=null;fluidBefore=-1;Legs.Forget();return false;}
                Doing=$"molten: {(fluidKind==1?"filling water bucket":fluidKind==2?"pouring water onto lava":"opening a water channel")} at {q}";
                Spot here=Runner.Where(p);
                if(Math.Abs(here.X-stand.X)>1||Math.Abs(here.Y-stand.Y)>1||p.velocity.Y!=0f)
                {
                    if(Legs.Want is not SpotGoal g||g.Target.X!=stand.X||g.Target.Y!=stand.Y||Legs.Finished)
                        Legs.Begin(new SpotGoal(stand.X,stand.Y,0));
                    io=Legs.Tick(p);return true;
                }
                if(!FluidValid(p,q,fluidKind)||!MoltenDry(p,new Point(here.X,here.Y-1),2)||!Reach(p,q))
                {fluidAvoid[q]=ActiveTicks+1800;fluidTarget=null;fluidStand=null;fluidBefore=-1;Legs.Forget();return false;}
                int slot=fluidKind==1?Pack.Slot(p,i=>i.type==ItemID.EmptyBucket):fluidKind==2?Pack.Slot(p,i=>i.type==ItemID.WaterBucket):Pack.BestPick(p);
                if(slot<0){fluidTarget=null;fluidStand=null;fluidBefore=-1;return false;}
                if(Pack.Hold(p,slot)&&p.releaseUseItem&&p.itemAnimation==0)
                {
                    if(fluidBefore<0)
                    {
                        fluidBefore=fluidKind==1?empty:fluidKind==2?water:1;
                        fluidVerifyBefore=fluidKind==1?0:LocalObsidian(p,q);
                    }
                    io=new Inputs{Use=true,Aim=Center(q)};
                }
                return true;
            }
            if(ActiveTicks<fluidNextScan)return false;
            fluidNextScan=ActiveTicks+100;Spot s=Runner.Where(p);
            // Prefer actual conversion over filling more buckets if water is
            // already carried; otherwise use natural water channels or fill.
            foreach(int kind in new[]{2,3,1})
            {
                if(kind==2&&!Has(p,ItemID.WaterBucket)||kind==1&&!Has(p,ItemID.EmptyBucket))continue;
                Point? best=null,where=null;float score=float.MaxValue;
                for(int x=Math.Max(46,s.X-48);x<=Math.Min(Main.maxTilesX-47,s.X+48);x++)
                    for(int y=Math.Max(46,s.Y-27);y<=Math.Min(Main.UnderworldLayer-21,s.Y+27);y++)
                    {
                        Point at=new(x,y);
                        if(fluidAvoid.TryGetValue(at,out int until)&&until>ActiveTicks||!FluidValid(p,at,kind))continue;
                        if(FluidStand(p,at,kind!=1) is not Point ledge)continue;
                        float cost=Math.Abs(ledge.X-s.X)+Math.Abs(ledge.Y-s.Y)*2;
                        if(kind==2&&Grid.Solid(x,y+2))cost-=8; // shallow edge is easier to turn dry
                        if(cost<score){score=cost;best=at;where=ledge;}
                    }
                if(best==null)continue;
                fluidTarget=best;fluidStand=where;fluidKind=kind;fluidAge=0;fluidBefore=-1;Legs.Forget();return true;
            }
            return false;
        }

        // A dry three-cell-high bore, supported along its entire length.
        // No tile is excavated if its neighbours could release lava or it is
        // itself hot. Empty floor cells are only filled with real carried blocks.
        bool HellLaneCell(Player p,int x,int y,int power,out int digs,out int gaps)
        {
            digs=0;gaps=0;
            if(!MoltenDry(p,new Point(x,y-1),2)||!InView(p,new Point(x,y+1))||
                Grid.Hurts(x,y+1)||Main.tile[x,y+1].LiquidAmount!=0)return false;
            if(!Grid.Solid(x,y+1))
            {
                if(Main.tile[x,y+1].HasTile)return false;
                gaps++;
            }
            for(int yy=y-2;yy<=y;yy++)
            {
                if(Grid.Hurts(x,yy))return false;
                if(!Grid.Blocks(x,yy))continue;
                if(Grid.DigTicks(x,yy,power,15)<=0)return false;
                digs++;
            }
            return true;
        }
        int HellVein(Player p,Point at)
        {
            int n=0;
            for(int x=at.X-6;x<=at.X+6;x++)
                for(int y=at.Y-6;y<=at.Y+6;y++)
                {
                    Point q=new(x,y);
                    if(InView(p,q)&&TileIs(q,TileID.Hellstone))n++;
                }
            return n;
        }
        HellTunnel PlanHellTunnel(Player p,Point ore)
        {
            Spot h=Runner.Where(p);
            int power=PickPower(p), filler=Pack.FillerCount(p);
            if(power<=0)return null;
            float best=float.MaxValue;HellTunnel plan=null;
            foreach(int dir in new[]{-1,1})
                for(int dist=13;dist<=16;dist++)
                    for(int off=-1;off<=2;off++)
                    {
                        int y=ore.Y+off;
                        int launch=ore.X-dir*dist-(dir<0?1:0);
                        int face=ore.X-dir*5-(dir<0?1:0);
                        Point q=new(launch,y);
                        if(!MoltenDry(p,new Point(launch,y-1),3)||
                            !Grid.Solid(launch,y+1)||!Grid.Solid(launch+1,y+1))continue;
                        int digs=0,gaps=0;bool okay=true;
                        for(int x=Math.Min(launch,face);x<=Math.Max(launch,face)+1;x++)
                        {
                            if(!HellLaneCell(p,x,y,power,out int d,out int g)){okay=false;break;}
                            digs+=d;gaps+=g;
                        }
                        if(!okay||gaps>Math.Min(3,filler))continue;
                        int roofs=(Grid.Solid(launch,y-3)?0:1)+(Grid.Solid(launch+1,y-3)?0:1);
                        int back=dir>0?launch-1:launch+2;
                        if(roofs>0&&(!MoltenDry(p,new Point(back,y-1),3)||filler<gaps+roofs+4||
                            !Grid.Solid(back,y+1)||Grid.Hurts(back,y+1)))continue;
                        // Don't excavate beneath a hot roof, and don't stand on ore.
                        if(Grid.Hurts(launch,y-3)||Grid.Hurts(launch+1,y-3))continue;
                        float cost=Math.Abs(h.X-launch)+2*Math.Abs(h.Y-y)+digs*1.8f+gaps*10+roofs*5;
                        if(cost>=best)continue;
                        best=cost;plan=new HellTunnel{Ore=ore,Launch=q,Face=new Point(face,y),Cursor=q,Dir=dir};
                    }
            return plan;
        }
        Inputs HellWalk(Player p,Point at)
        {
            if(Legs.Want is not SpotGoal g||g.Target.X!=at.X||g.Target.Y!=at.Y||Legs.Finished)
                Legs.Begin(new SpotGoal(at.X,at.Y,0));
            return Legs.Tick(p);
        }
        bool HellAt(Player p,Point at)
        {
            Spot h=Runner.Where(p);
            return h.X==at.X&&h.Y==at.Y&&p.velocity.Y==0f&&Math.Abs(p.position.X-Steer.ColumnX(at.X))<3;
        }
        Inputs HellStep(Player p,int x)=>new Inputs{Dir=Steer.To(p.position.X,p.velocity.X,Steer.ColumnX(x),Legs.Stats.Slow)};
        Inputs HellFail(string reason)
        {
            BotLog.Write($"molten hell tunnel rejected {hellTunnel?.Ore}: {reason}",true);
            MoltenReject();return default;
        }
        Inputs HellPlace(Player p,HellTunnel t,Point q)
        {
            if(!InView(p,q)||!Reach(p,q)||Main.tile[q.X,q.Y].HasTile||Main.tile[q.X,q.Y].LiquidAmount!=0)
                return HellFail("cannot place dry support");
            if(Pack.FillerSlot(p)<0)return HellFail("out of carried blocks");
            if(Pack.Hold(p,Pack.FillerSlot(p)))
            {
                t.PendingPlace=q;return new Inputs{Use=true,Aim=Center(q)};
            }
            return default;
        }
        Inputs MoltenHellstone(Player p,int required)
        {
            Spot h=Runner.Where(p);
            if(hellTunnel==null)
            {
                if(ActiveTicks>=hellSurveyAt)
                {
                    hellSurveyAt=ActiveTicks+900;int seen=0,dry=0;
                    for(int x=Math.Max(46,h.X-45);x<=Math.Min(Main.maxTilesX-47,h.X+45);x++)
                        for(int y=Math.Max(46,h.Y-27);y<=Math.Min(Main.maxTilesY-47,h.Y+27);y++)
                        {
                            Point q=new(x,y);
                            if(!Visible(p,q)||!TileIs(q,TileID.Hellstone))continue;
                            seen++;if(MoltenDry(p,q,3))dry++;
                        }
                    BotLog.Write($"molten hellstone survey at {h}: visible={seen} dry={dry}",true);
                }
                if(ActiveTicks>=moltenScanAt)
                {
                    moltenScanAt=ActiveTicks+30;
                    Point? ore=Find(p,(q,t)=>t.TileType==TileID.Hellstone&&MoltenDry(p,q,3)&&
                        (!moltenAvoid.TryGetValue(q,out int until)||until<=ActiveTicks));
                    if(ore is Point at)
                    {
                        hellTunnel=PlanHellTunnel(p,at);
                        if(hellTunnel==null)
                        {
                            moltenAvoid[at]=ActiveTicks+1800;
                            BotLog.Write($"molten no dry bore for hellstone {at}",true);
                        }
                        else
                        {
                            moltenDeposit=at;Legs.Forget();
                            BotLog.Write($"molten hell tunnel planned ore={at} launch={hellTunnel.Launch} face={hellTunnel.Face} vein={HellVein(p,at)}",true);
                        }
                    }
                }
                if(hellTunnel==null)return Explore(p,Main.UnderworldLayer+20);
            }
            HellTunnel t=hellTunnel;
            if(++t.Age>60*90)return HellFail("90s excavation deadline");
            if(!InView(p,t.Ore)||!TileIs(t.Ore,TileID.Hellstone)||!MoltenDry(p,t.Ore,3))
                return HellFail("ore moved out of view or became wet");
            if(t.PendingPlace is Point placed&&Grid.Solid(placed.X,placed.Y))
            {
                t.Placed.Add(placed);t.PendingPlace=null;
            }
            int y=t.Launch.Y;
            if(t.Phase==0)
            {
                Doing=$"molten: approaching dry tunnel launch {t.Launch}";
                if(!HellAt(p,t.Launch))
                {
                    if(h.X==t.Launch.X&&h.Y==y&&p.velocity.Y==0)return HellStep(p,t.Launch.X);
                    return HellWalk(p,t.Launch);
                }
                Legs.Forget();t.Phase=1;
            }
            if(t.Phase==1)
            {
                Doing=$"molten: boring covered ash corridor {h} -> {t.Face}";
                if(h.Y!=y||p.velocity.Y!=0||t.Dir*(h.X-t.Launch.X)<0||t.Dir*(h.X-t.Face.X)>0)
                    return HellWalk(p,t.Cursor);
                if(HellAt(p,t.Face)){t.Phase=2;Legs.Forget();}
                else
                {
                    if(!HellAt(p,t.Cursor))return HellStep(p,t.Cursor.X);
                    int next=t.Cursor.X+t.Dir, lead=t.Dir>0?next+1:next;
                    if(!HellLaneCell(p,lead,y,PickPower(p),out _,out _))return HellFail("bore no longer dry or mineable");
                    if(!Grid.Solid(lead,y+1))return HellPlace(p,t,new Point(lead,y+1));
                    for(int yy=y-2;yy<=y;yy++)
                    {
                        Point q=new(lead,yy);
                        if(!Grid.Blocks(lead,yy))continue;
                        if(!Reach(p,q))return HellFail("bore block out of reach");
                        if(Pack.Hold(p,Pack.BestPick(p)))return new Inputs{Use=true,Aim=Center(q)};
                        return default;
                    }
                    t.Cursor=new Point(next,y);
                    return HellStep(p,next);
                }
            }
            if(t.Phase==2)
            {
                Doing=$"molten: backing down cleared corridor to {t.Launch}";
                if(!HellAt(p,t.Launch))
                {
                    if(h.Y==y&&p.velocity.Y==0&&t.Dir*(h.X-t.Launch.X)>=0&&t.Dir*(h.X-t.Face.X)<=0)
                        return HellStep(p,t.Launch.X);
                    return HellWalk(p,t.Launch);
                }
                Legs.Forget();t.Phase=3;
                BotLog.Write($"molten hell tunnel bored; sheltering at {t.Launch}",true);
            }
            Doing=$"molten: closing launch roof {t.Launch}";
            int back=t.Dir>0?t.Launch.X-1:t.Launch.X+2;
            if(!MoltenDry(p,new Point(h.X,h.Y-1),3))return HellFail("launch wetted");
            if(!HellAt(p,t.Launch))return HellWalk(p,t.Launch);
            for(int x=t.Launch.X;x<=t.Launch.X+1;x++)
            {
                if(Grid.Solid(x,y-3))continue;
                Point q=new(x,y-3);
                if(Grid.Solid(x-1,y-3)||Grid.Solid(x+1,y-3)||Grid.Solid(x,y-4))
                    return HellPlace(p,t,q);
                // Build a dry scaffold against the rear, then take down only
                // its own lower blocks so the retreat is not sealed.
                for(int yy=y;yy>=y-3;yy--)
                    if(!Grid.Solid(back,yy))return HellPlace(p,t,new Point(back,yy));
                return HellFail("roof has no safe anchor");
            }
            for(int yy=y-2;yy<=y;yy++)
            {
                Point q=new(back,yy);
                if(!t.Placed.Contains(q)||!Grid.Blocks(q.X,q.Y))continue;
                if(!Reach(p,q)||Grid.DigTicks(q.X,q.Y,PickPower(p),15)<=0)return HellFail("scaffold cannot reopen");
                if(Pack.Hold(p,Pack.BestPick(p)))return new Inputs{Use=true,Aim=Center(q)};
                return default;
            }
            if(!MoltenCovered(p,h))return HellFail("roof or floor not solid");
            float range=Vector2.Distance(p.Center,Center(t.Ore));
            Vector2 toward=Center(t.Ore)-p.Center;
            toward.Normalize();
            if(range<190||range>285||!Collision.CanHitLine(p.Center,6,6,p.Center+toward*112,6,6))
                return HellFail($"blocked throw range={range:0}");
            int slot=Pack.Slot(p,i=>i.type==ItemID.Dynamite);
            if(slot<0)return HellFail("no regular dynamite");
            if(!Pack.Hold(p,slot)||!p.releaseUseItem||p.itemAnimation!=0)return default;
            t.OreBefore=HellVein(p,t.Ore);t.LastOre=t.OreBefore;
            moltenFuseSlotCount=Sticks(p);moltenShot=false;moltenFuseUntil=Main.GameUpdateCount+360;
            Doing="molten: throwing dynamite down dry ash corridor";
            BotLog.Write($"molten hell tunnel throw from {h} at {t.Ore}, range={range:0}px, ore={t.OreBefore}, covered=True",true);
            return new Inputs{Use=true,Aim=Center(t.Ore)};
        }

        Inputs MoltenMining(Player p,bool hell,int required)
        {
            int item=hell?ItemID.Hellstone:ItemID.Obsidian,tile=hell?TileID.Hellstone:TileID.Obsidian;
            int depth=hell?Main.UnderworldLayer+12:Main.UnderworldLayer-85;
            Doing=$"molten: {(hell?"sheltered hellstone":"obsidian")} {Count(p,item)}/{required}";
            if(MoltenDropInput(p,item,out Inputs collect))return collect;
            if(!hell&&fluidTarget!=null&&TryMoltenFluid(p,out Inputs fluidAction))return fluidAction;
            if(!hell&&fluidSettle>0&&TryMoltenFluid(p,out Inputs settleAction))return settleAction;
            if(hell&&!InHell(p))
            {
                Spot h=Runner.Where(p);
                if(hellResume&&hellTrail is Point saved)
                {
                    if(Math.Abs(h.X-saved.X)<=6&&Math.Abs(h.Y-saved.Y)<=6||++hellResumeTicks>7200)
                    {hellResume=false;Legs.Forget();}
                    else
                    {
                        Doing=$"molten: returning through known hell approach {saved}";
                        if(Legs.Want is not SpotGoal g||g.Target.X!=saved.X||g.Target.Y!=saved.Y||Legs.Finished)
                            Legs.Begin(new SpotGoal(saved.X,saved.Y,4));
                        return Legs.Tick(p);
                    }
                }
                if(h.Y>Main.rockLayer+50&&p.statLife>=p.statLifeMax2*.7f&&!p.wet&&p.velocity.Y==0&&
                    MoltenDry(p,new Point(h.X,h.Y-1),3)&&(hellTrail==null||h.Y>hellTrail.Value.Y+25))
                {
                    hellTrail=new Point(h.X,h.Y);
                    BotLog.Write($"molten safe hell approach saved {hellTrail}",true);
                }
                // Keep the descent column stable; otherwise every completed
                // local leg chooses a new shaft and abandons the old one.
                int x=hellTrail?.X??h.X;
                if(Legs.Want is not SpotGoal go||go.Target.Y!=depth||Legs.Finished)
                    Legs.Begin(new SpotGoal(x,depth,6));
                return Legs.Tick(p);
            }
            if(hell)return MoltenHellstone(p,required);
            // Avoid straying into hell while looking for obsidian.
            if(!hell&&Runner.Where(p).Y>=Main.UnderworldLayer-15)
            {
                if(Legs.Want is not SpotGoal g||g.Target.Y!=depth||Legs.Finished)
                    Legs.Begin(new SpotGoal(Runner.Where(p).X,depth,5));
                return Legs.Tick(p);
            }
            if(moltenDeposit is Point prior&&((InView(p,prior)&&!TileIs(prior,tile))||++moltenGoalAge>900))MoltenReject();
            if(moltenDeposit==null&&ActiveTicks>=moltenScanAt)
            {
                moltenScanAt=ActiveTicks+40;
                int power=PickPower(p);
                Point? ore=Find(p,(q,t)=>t.TileType==tile&&(!moltenAvoid.TryGetValue(q,out int until)||until<=ActiveTicks)
                    &&MoltenDry(p,q,hell?3:1)&& (hell||q.Y<Main.UnderworldLayer-15),
                    q=>{int n=0;for(int x=q.X-3;x<=q.X+3;x++)for(int y=q.Y-3;y<=q.Y+3;y++)
                        if(Visible(p,new Point(x,y))&&TileIs(new Point(x,y),tile))n++;return n*2.5f;});
                if(ore is Point at)
                {
                    moltenDeposit=at;moltenGoalAge=0;
                    if(hell)BotLog.Write($"molten sighted dry hellstone at {at}",true);
                    if(!hell)
                    {
                        Spot h=Runner.Where(p);obsidianBand=at.Y;
                        obsidianResume=false;obsidianLastProgress=ActiveTicks;
                        BotLog.Write($"molten sighted obsidian vein {at}, standing at {h}, pick={power}",true);
                    }
                    if(hell||power<55)
                    {
                        moltenLaunch=MoltenLaunchPoint(p,at,hell);
                        if(moltenLaunch==null)
                        {
                            if(hell)BotLog.Write($"molten no covered dry launch for hellstone {at}",true);
                            MoltenReject();
                        }
                    }
                    Legs.Forget();
                }
            }
            if(moltenDeposit is not Point targetOre)
            {
                // Probe another dry band of ash; no attempt to fill lava.
                if(hell)
                {
                    if(ActiveTicks>=hellSurveyAt)
                    {
                        hellSurveyAt=ActiveTicks+900;Spot h=Runner.Where(p);int seen=0,dry=0;
                        for(int x=Math.Max(46,h.X-45);x<=Math.Min(Main.maxTilesX-47,h.X+45);x++)
                            for(int y=Math.Max(46,h.Y-27);y<=Math.Min(Main.maxTilesY-47,h.Y+27);y++)
                            {
                                Point q=new(x,y);
                                if(!Visible(p,q)||!TileIs(q,TileID.Hellstone))continue;
                                seen++;if(MoltenDry(p,q,3))dry++;
                            }
                        BotLog.Write($"molten hellstone survey at {h}: visible={seen} dry={dry}",true);
                    }
                    return Explore(p,depth+8);
                }
                if(ActiveTicks>=obsidianNextScan)
                {
                    obsidianNextScan=ActiveTicks+3600;
                    int visibleOre=0,safeOre=0,water=0,lava=0;Spot h=Runner.Where(p);
                    for(int x=Math.Max(46,h.X-58);x<=Math.Min(Main.maxTilesX-47,h.X+58);x++)
                        for(int y=Math.Max(46,h.Y-32);y<=Math.Min(Main.maxTilesY-47,h.Y+32);y++)
                        {
                            Point q=new(x,y);if(!Visible(p,q))continue;
                            if(TileIs(q,TileID.Obsidian)){visibleOre++;if(MoltenDry(p,q,1))safeOre++;}
                            if(IsWater(x,y))water++;
                            if(Grid.Lava(x,y))
                            {
                                lava++;
                                if(y<Main.UnderworldLayer-30&&(observedLavaDepth==0||y<observedLavaDepth))
                                    observedLavaDepth=y;
                            }
                        }
                    BotLog.Write($"molten obsidian survey at {h}: visible={visibleOre} dry={safeOre} water={water} lava={lava}, buckets={Buckets(p)}",true);
                }
                if(TryMoltenFluid(p,out Inputs liquid))return liquid;
                return ObsidianExplore(p,depth);
            }
            if(!hell&&PickPower(p)>=55)
            {
                if(!MoltenDry(p,targetOre)){MoltenReject();return default;}
                if(!Reach(p,targetOre))return WalkTo(p,targetOre);
                moltenObsidianSource=targetOre;
                if(Pack.Hold(p,Pack.BestPick(p)))return new Inputs{Use=true,Aim=Center(targetOre)};
                return default;
            }
            if(moltenLaunch is not Point launch){MoltenReject();return default;}
            Spot here=Runner.Where(p);
            if(Math.Abs(launch.X-here.X)>1||Math.Abs(launch.Y-here.Y)>1||p.velocity.Y!=0)
            {
                if(Legs.Want is not SpotGoal g||g.Target.X!=launch.X||g.Target.Y!=launch.Y||Legs.Finished)
                    Legs.Begin(new SpotGoal(launch.X,launch.Y,0));
                return Legs.Tick(p);
            }
            float range=Vector2.Distance(p.Center,Center(targetOre));
            if(range<176||range>285||!Visible(p,targetOre)||!MoltenDry(p,targetOre,hell?3:1)||
                !MoltenDry(p,new Point(here.X,here.Y-1),3)||hell&&!MoltenCovered(p,here))
            {MoltenReject();return default;}
            Vector2 toward=Center(targetOre)-p.Center;
            toward.Normalize();
            if(!Collision.CanHitLine(p.Center,2,2,p.Center+toward*160,2,2))
            {MoltenReject();return default;}
            // Regular dynamite can bounce down a passage; a sticky stick too
            // close would be worse than an empty throw.
            int slot=Pack.Slot(p,i=>i.type==ItemID.Dynamite);
            if(slot<0)slot=Pack.Slot(p,i=>BigBomb(i.type));
            if(slot<0||!Pack.Hold(p,slot)||!p.releaseUseItem||p.itemAnimation!=0)return default;
            // Throw from a dry, covered position, then let the whole fuse expire.
            // The next trip to a drop is separately checked for newly released lava.
            if(!hell)moltenObsidianSource=targetOre;
            moltenFuseSlotCount=Sticks(p);moltenShot=false;
            moltenFuseUntil=Main.GameUpdateCount+260;
            BotLog.Write($"molten planned throw from {here} at {targetOre}, range={range:0}px, covered={MoltenCovered(p,here)}",true);
            return new Inputs{Use=true,Aim=Center(targetOre)};
        }
        Inputs Molten(Player p)
        {
            int bar=ItemID.HellstoneBar,needed=Math.Max(0,BarCost(ItemID.MoltenPickaxe,bar)-Count(p,bar));
            int ore=needed*OreCost(bar,ItemID.Hellstone),obs=needed*OreCost(bar,ItemID.Obsidian);
            int currentObs=Count(p,ItemID.Obsidian);
            int currentOre=Count(p,ItemID.Hellstone);
            if(currentOre!=hellOreLogged)
            {
                BotLog.Write($"molten hellstone inventory: {currentOre}/{ore}, delta={currentOre-Math.Max(0,hellOreLogged)}",true);
                hellOreLogged=currentOre;
            }
            if(moltenObsidian!=currentObs)
            {
                BotLog.Write($"molten obsidian: {currentObs}/{obs}, delta={currentObs-Math.Max(0,moltenObsidian)}, source={(moltenObsidian<0?"checkpoint/player bag":moltenObsidianSource?.ToString()??Runner.Where(p).ToString())}",true);
                if(moltenObsidian>=0&&currentObs>moltenObsidian)
                {
                    Spot h=Runner.Where(p);obsidianSite=new Point(h.X,h.Y);obsidianBand=h.Y;
                    obsidianLastProgress=ActiveTicks;obsidianResume=false;
                    BotLog.Write($"molten saved productive obsidian site {obsidianSite}",true);
                }
                moltenObsidian=currentObs;
            }
            int deaths=p.GetModPlayer<BotPlayer>().Runner.Deaths;
            // Full games carry pre-Wall deaths in the Runner counter. They
            // are not deaths of this expedition.
            if(moltenDeaths<0)moltenDeaths=deaths;
            if(deaths!=moltenDeaths)
            {
                moltenDeaths=deaths;moltenFuseUntil=0;moltenRetreatForHealth=true;
                MoltenGo(MoltenPhase.Home);
            }
            if(moltenFuseUntil!=0)
            {
                if(Sticks(p)<moltenFuseSlotCount&&!moltenShot){moltenShot=true;BotLog.Write("molten dynamite released",true);}
                Doing="molten: waiting in cover for dynamite blast";
                if(hellTunnel is HellTunnel tunnel)
                {
                    Projectile live=null;
                    foreach(Projectile q in Main.ActiveProjectiles)
                        if(q.owner==p.whoAmI&&q.type==ProjectileID.Dynamite&&InView(p,TileAt(q.Center)))
                        {live=q;tunnel.LastBlast=q.Center;break;}
                    if(live!=null && Vector2.Distance(p.Center,live.Center)<165 && live.velocity.Length()<2)
                    {
                        int dir=p.Center.X<live.Center.X?-1:1;
                        Spot h=Runner.Where(p);int next=h.X+dir;
                        if(HellLaneCell(p,next,h.Y,PickPower(p),out int a,out int b)&&a==0&&b==0&&
                           HellLaneCell(p,next+1,h.Y,PickPower(p),out a,out b)&&a==0&&b==0)
                            return HellStep(p,next);
                        int recall=RecallSlot(p);
                        if(recall>=0&&Pack.Hold(p,recall))
                            return new Inputs{Use=p.releaseUseItem||p.itemAnimation>0,Aim=p.Center};
                    }
                    if(Main.GameUpdateCount<moltenFuseUntil||live!=null)return default;
                    int remaining=InView(p,tunnel.Ore)?HellVein(p,tunnel.Ore):-1;
                    int dryDrops=0,wetDrops=0;
                    foreach(Item i in Main.ActiveItems)
                        if(i.type==ItemID.Hellstone&&Visible(p,TileAt(i.Center)))
                        {if(MoltenDry(p,TileAt(i.Center),2))dryDrops+=i.stack;else wetDrops+=i.stack;}
                    BotLog.Write($"molten hell tunnel blast released={moltenShot} last={tunnel.LastBlast} oreBefore={tunnel.OreBefore} remaining={remaining} dropsDry={dryDrops} dropsWet={wetDrops}",true);
                    moltenFuseUntil=0;MoltenReject();return default;
                }
                if(Main.GameUpdateCount<moltenFuseUntil)
                {
                    // If an explosive landed near us instead of the intended
                    // vein, retreat in the opposite direction while still dry.
                    foreach(Projectile q in Main.ActiveProjectiles)
                        if(q.owner==p.whoAmI&&q.type is ProjectileID.Dynamite or ProjectileID.StickyDynamite or ProjectileID.BouncyDynamite &&
                            InView(p,TileAt(q.Center))&&Vector2.Distance(p.Center,q.Center)<160&&q.velocity.Length()<2)
                        {
                            int dir=p.Center.X<q.Center.X?-1:1;
                            Spot s=Runner.Where(p);Point retreat=new(s.X+dir*4,s.Y);
                            if(MoltenDry(p,retreat,3))return new Inputs{Dir=dir};
                        }
                    return default;
                }
                moltenFuseUntil=0;MoltenReject();
            }
            // This applies throughout the expedition (including while collecting).
            // Never enter hell on low health, without real purchases, or without obsidian.
            if(moltenPhase is MoltenPhase.Obsidian or MoltenPhase.Hellstone or MoltenPhase.Forge)
            {
                if(p.statLife<p.statLifeMax2*0.5f||Sticks(p)<5&&moltenPhase!=MoltenPhase.Forge)
                {
                    moltenRetreatForHealth=p.statLife<p.statLifeMax2*0.5f;
                    BotLog.Write($"molten resupply: life={p.statLife}/{p.statLifeMax2}, sticks={Sticks(p)}",true);
                    MoltenGo(MoltenPhase.Home);
                }
            }
            if(moltenPhase==MoltenPhase.Home)return MoltenHome(p);
            // Preserve the existing IJob's ordinary life-crystal use, but only
            // after the first return and never while waiting for an explosive.
            if(!InHell(p)&&p.ConsumedLifeCrystals<Player.LifeCrystalMax&&Has(p,ItemID.LifeCrystal))
            {
                if(Pack.Hold(p,Pack.Slot(p,i=>i.type==ItemID.LifeCrystal)))return new Inputs{Use=p.releaseUseItem};
                return default;
            }
            if(moltenPhase==MoltenPhase.Shop)return MoltenShop(p,obs);
            if(needed==0)
            {
                if(Make(p,ItemID.MoltenPickaxe))return default;
                Doing="molten: crafting pickaxe at anvil";
                return Anvil(p);
            }
            if(moltenPhase==MoltenPhase.Obsidian)
            {
                if(currentObs>=obs)
                {
                    BotLog.Write($"molten obsidian gate passed: {currentObs}/{obs}",true);
                    MoltenGo(Sticks(p)<5?MoltenPhase.Home:MoltenPhase.Hellstone);return default;
                }
                if(PickPower(p)<55&&(Make(p,ItemID.NightmarePickaxe)||Make(p,ItemID.DeathbringerPickaxe)||Make(p,ItemID.GoldPickaxe)||Make(p,ItemID.PlatinumPickaxe)))return default;
                if(PrepareBuckets(p,out Inputs bucket))return bucket;
                return MoltenMining(p,false,obs);
            }
            if(currentObs<obs){MoltenGo(MoltenPhase.Obsidian);return default;}
            if(InHell(p)&&!p.HasBuff(BuffID.ObsidianSkin)&&Has(p,ItemID.ObsidianSkinPotion))
            {
                if(Pack.Hold(p,Pack.Slot(p,i=>i.type==ItemID.ObsidianSkinPotion)))return new Inputs{Use=p.releaseUseItem};
                return default;
            }
            if(Count(p,ItemID.Hellstone)>=ore)
            {
                if(moltenPhase!=MoltenPhase.Forge)MoltenGo(MoltenPhase.Forge);
                if(Make(p,bar))return default;
                Doing="molten: smelting at a Hellforge";
                return Station(p,TileID.Hellforge,ItemID.Hellforge,Main.UnderworldLayer+18);
            }
            return MoltenMining(p,true,ore);
        }

        Inputs Altar(Player p)
        {
            Doing=$"smashing altars {Altars}/3";
            if(target.HasValue&&targetPurpose!=2)ForgetTarget();
            if(target is Point old && InView(p,old)&&!TileIs(old,TileID.DemonAltar))
            {
                if(swungAltar&&smashed.Add(old)){Altars++;BotLog.Write($"hardmode altar {Altars} smashed at {old}",true);}
                ForgetTarget();return default;
            }
            if(target.HasValue&&++targetTicks>1800){ForgetTarget(true);return default;}
            if(!target.HasValue)
            {
                target=Find(p,(q,t)=>t.TileType==TileID.DemonAltar && t.TileFrameX%54==0 && t.TileFrameY%36==0 && !Unsafe(q));
                if(target.HasValue){targetType=TileID.DemonAltar;targetPurpose=2;targetTicks=0;swungAltar=false;}
            }
            if(target is not Point at)return Explore(p,(int)Main.worldSurface+35,true);
            if(!Reach(p,at))return WalkTo(p,at);
            if(Pack.Hold(p,Pack.Slot(p,i=>i.type==ItemID.Pwnhammer))){swungAltar=true;return new Inputs{Use=true,Aim=Center(at)};}
            return default;
        }
        Inputs Worm(Player p)
        {
            Doing=$"mechanical worm: {Count(p,ItemID.SoulofNight)}/6 souls, {Count(p,ItemID.RottenChunk)}/{Count(p,ItemID.Vertebrae)} evil drops";
            if(Make(p,ItemID.MechanicalWorm))return default;
            if(Count(p,ItemID.SoulofNight)>=6&&(Count(p,ItemID.RottenChunk)>=6||Count(p,ItemID.Vertebrae)>=6))
            {
                if(soft<0)soft=Choose(p,Soft);
                if(soft<0)return SeekMetal(p,Soft,"iron or lead for worm",out soft);
                Metal iron=Soft[soft];
                if(Math.Max(Count(p,ItemID.IronBar),Count(p,ItemID.LeadBar))<5)return GetBars(p,iron,5);
                return HardAnvil(p,Second[second]);
            }
            // Only remember evil biome coordinates that were physically visited or visible.
            int depth=Count(p,ItemID.SoulofNight)<6?(int)Main.rockLayer+65:(int)Main.worldSurface-10;
            Spot here=Runner.Where(p);
            if(evil is Point e&&Math.Abs(e.X-here.X)>60 && ActiveTicks-lastSeenEvil<3600*30)
            {
                if(Legs.Want is not SpotGoal g||g.Target.X!=e.X||Legs.Finished)Legs.Begin(new SpotGoal(e.X,depth,8));
                return Legs.Tick(p);
            }
            if(evil is Point close && Math.Abs(close.X-here.X)<50 && Math.Abs(here.Y-depth)<30)
                heading=here.X<close.X?1:-1;
            return Explore(p,depth,Count(p,ItemID.SoulofNight)>=6);
        }
    }
    // The full-game queue can already contain Hardmode while HellRun is fighting.
    // No modification to the Wall controller: this observes its visible position
    // and the normal kill event, just like a player remembering where loot fell.
    public sealed class HardmodeWallLootObserver : GlobalNPC
    {
        static void Notice(NPC n,bool killed)
        {
            if(n.type!=NPCID.WallofFlesh||Main.netMode!=NetmodeID.SinglePlayer)return;
            Player p=Main.LocalPlayer;
            var bot=p.GetModPlayer<BotPlayer>();
            if(bot.Mode!=BotMode.Running||bot.Wall is not {} fight)return;
            var route=bot.Later.OfType<Hardmode>().FirstOrDefault();
            if(route!=null)route.ObserveWall(p,n,fight,killed);
        }
        public override void PostAI(NPC npc)=>Notice(npc,false);
        public override void OnKill(NPC npc)=>Notice(npc,true);
    }

}
