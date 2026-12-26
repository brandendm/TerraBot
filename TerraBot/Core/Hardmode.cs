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
            if(!Main.hardMode){End("world is not in Hardmode");return default;}
            if(ActiveTicks>3600*180){End("route time limit");return default;}
            if(stageTicks>3600*(Current==Stage.Hammer?3:Current==Stage.Molten?60:Current==Stage.Altars?35:50))
            {End("stage time limit");return default;}
            if(ActiveTicks%60==1)Protect(p);
            if(ActiveTicks%3600==1)BotLog.Write($"hardmode inventory: stage={Current} pick={PickPower(p)} hellstone={Count(p,ItemID.Hellstone)} obsidian={Count(p,ItemID.Obsidian)} hellbars={Count(p,ItemID.HellstoneBar)} explosives={Pack.Count(p,i=>Explosive(i.type))} arrows={Pack.Count(p,i=>i.ammo==AmmoID.Arrow)}");
            if(heading==0)heading=Runner.Where(p).X<Main.maxTilesX/2?1:-1;
            if(ActiveTicks%90==1)RememberEvil(p);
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
                case Stage.Hammer:
                    Doing="collecting the Pwnhammer";
                    if(Has(p,ItemID.Pwnhammer)){Next(Stage.Molten);return default;}
                    return Explore(p,Runner.Where(p).Y);
                case Stage.Molten:
                    if(Has(p,ItemID.MoltenPickaxe)){Next(Stage.Altars);return default;}
                    return Molten(p);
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

        Inputs Molten(Player p)
        {
            if(Make(p,ItemID.MoltenPickaxe))return default;
            int bar=ItemID.HellstoneBar, needed=BarCost(ItemID.MoltenPickaxe,bar)-Count(p,bar);
            if(needed<=0)return Anvil(p);
            if(Make(p,bar))return default;
            int ore=needed*OreCost(bar,ItemID.Hellstone), obs=needed*OreCost(bar,ItemID.Obsidian);
            if(Count(p,ItemID.Hellstone)>=ore&&Count(p,ItemID.Obsidian)>=obs)
            {
                Doing="smelting hellstone at a Hellforge";
                return Station(p,TileID.Hellforge,ItemID.Hellforge,Main.UnderworldLayer+35);
            }
            // A pre-Hardmode boss pick may already be craftable from the player's own loot.
            if(PickPower(p)<65 && (Make(p,ItemID.NightmarePickaxe)||Make(p,ItemID.DeathbringerPickaxe)))return default;
            bool hell=Count(p,ItemID.Hellstone)<ore;
            if(hell && !p.HasBuff(BuffID.ObsidianSkin) && Has(p,ItemID.ObsidianSkinPotion) && p.Center.Y/16>Main.UnderworldLayer)
            {
                int slot=Pack.Slot(p,i=>i.type==ItemID.ObsidianSkinPotion);
                if(Pack.Hold(p,slot))return new Inputs{Use=p.releaseUseItem};
                return default;
            }
            int want=hell?TileID.Hellstone:TileID.Obsidian;
            Doing=hell?$"getting hellstone {Count(p,ItemID.Hellstone)}/{ore}":$"getting obsidian {Count(p,ItemID.Obsidian)}/{obs}";
            if(PickPower(p)<(hell?65:55)&&BombSlot(p)<0)return Explosives(p);
            supplyTicks=0;
            return Mine(p,new[]{want},hell?Main.UnderworldLayer+28:Main.UnderworldLayer-105,true);
        }
        Inputs Explosives(Player p)
        {
            Doing="getting explosives for hardmode hellstone";
            supplyTicks++;
            NPC seller=null;
            foreach(NPC n in Main.ActiveNPCs)
                if(n.type==NPCID.Demolitionist&&InView(p,TileAt(n.Center))){seller=n;break;}
            if(seller!=null)
            {
                if(Vector2.Distance(p.Center,seller.Center)>76||p.velocity.Y!=0)return WalkTo(p,TileAt(seller.Center));
                p.SetTalkNPC(seller.whoAmI);
                p.currentShoppingSettings=Main.ShopHelper.GetShoppingSettings(p,seller);
                long price=0;
                if(NPCShopDatabase.TryGetNPCShop(NPCShopDatabase.GetShopName(seller.type),out var shop))
                    foreach(var e in shop.ActiveEntries)if(e.Item.type==ItemID.Bomb&&e.Conditions.All(c=>c.IsMet()))p.GetItemExpectedPrice(new Item(ItemID.Bomb),out _,out price);
                if(price>0)
                {
                    Protect(p);
                    for(int i=0;i<50&&Market.Purse(p)<price*30;i++)
                        if(!RouteItem(p.inventory[i])&&Market.Spare(p,p.inventory[i],i)&&p.SellItem(p.inventory[i]))p.inventory[i].TurnToAir();
                    int bought=0;
                    while(bought<40&&p.BuyItem(price)) {p.GetItem(p.whoAmI,new Item(ItemID.Bomb),GetItemSettings.NPCEntityToPlayerInventorySettings);bought++;}
                    BotLog.Write($"hardmode bought {bought} bombs",true);
                }
                p.SetTalkNPC(-1);Main.playerInventory=false;
                if(BombSlot(p)>=0){supplyTicks=0;ForgetTarget();return default;}
            }
            // Pots and ordinary unlocked chests can contain bombs, money and potions.
            if(p.chest>=0){Protect(p);Terraria.UI.ChestUI.LootAll();p.chest=-1;Main.playerInventory=false;ForgetTarget();return default;}
            if(targetPurpose!=4){ForgetTarget();targetPurpose=4;}
            if(target is Point old&&((InView(p,old)&&!TileIs(old,targetType))||++targetTicks>900))ForgetTarget(true);
            if(target==null)
            {
                target=Find(p,(q,t)=>Vector2.Distance(p.Center,Center(q))<(p.Center.Y/16>Main.UnderworldLayer?220:650)
                    && (t.TileType==TileID.Pots || TileID.Sets.BasicChest[t.TileType] &&
                    t.TileFrameX%36==0 && t.TileFrameY%36==0 && !Chest.IsLocked(q.X,q.Y) && !(t.TileType==TileID.Containers2&&t.TileFrameX/36==4)));
                if(target is Point seen){targetPurpose=4;targetTicks=0;targetType=Main.tile[seen.X,seen.Y].TileType;}
            }
            if(target is Point a && supplyTicks<3600*3)
            {
                if(!Reach(p,a))return WalkTo(p,a);
                Tile t=Main.tile[a.X,a.Y];
                if(t.TileType!=TileID.Pots){skip[a]=ActiveTicks+3600*10;ForgetTarget();return new Inputs{Interact=p.releaseUseTile,Aim=Center(a)};}
                if(Pack.Hold(p,Pack.BestPick(p)))return new Inputs{Use=true,Aim=Center(a)};
                return default;
            }
            Spot here=Runner.Where(p);
            if(here.Y>Main.worldSurface+35 || Math.Abs(here.X-Main.spawnTileX)>100 && supplyTicks<3600*6)
            {
                Doing="returning toward town for explosives";
                int recall=Pack.Slot(p,i=>i.type is ItemID.MagicMirror or ItemID.IceMirror or ItemID.RecallPotion);
                if(recall>=0&&recallTicks<180){recallTicks++;if(Pack.Hold(p,recall))return new Inputs{Use=p.releaseUseItem||p.itemAnimation>0,Aim=p.Center};return default;}
                if(Legs.Want is not SpotGoal g||g.Target.X!=Main.spawnTileX||Legs.Finished)
                    Legs.Begin(new SpotGoal(Main.spawnTileX,Main.spawnTileY-1,8));
                return Legs.Tick(p);
            }
            if(supplyTicks>3600*5)supplyTicks=0; // no shop seen, look in nearby shallow caves for bombs
            return Explore(p,(int)Main.worldSurface+50);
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
}
