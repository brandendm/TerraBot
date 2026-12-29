using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core.Bosses
{
    // Begin on the outer end of the finished bridge, with lava beyond the lip.
    public sealed class WallFight : IJob
    {
        public Runner Legs { get; } = new();
        public bool AllowShelter => false;
        public bool Finished { get; private set; }
        public bool Won { get; private set; }
        public string Doing { get; private set; } = "lining up doll";
        public int Used { get; private set; }
        public int Bank { get; private set; }
        public int Direction { get; private set; }
        public bool Dropped { get; private set; }
        internal int Mouth = -1;
        int deaths, elapsed, wait, clock; bool faced;
        float gap;
        internal int Rise;
        internal WallBridge Deck;
        public int Weapon { get; private set; }
        public static int TypeFor(string name) => name switch {
            "grenade"=>ItemID.Grenade, "dynamite"=>ItemID.Dynamite,
            "bomb"=>ItemID.Bomb, "bee"=>ItemID.Beenade, _=>0
        };
        public static WallFight Start(Player p, WallBridge bridge=null, float spacing=680, int weapon=ItemID.Dynamite, int rise=-70)
        {
            var bot=p.GetModPlayer<BotPlayer>();
            bot.Start(new ColumnGoal((int)(p.Center.X/16),3));
            var f=Create(p,bridge,spacing,weapon,rise);
            bot.Job=f;
            return f;
        }
        /// <summary>The fight as a part of another job, from wherever it stands on the bridge.</summary>
        public static WallFight Create(Player p, WallBridge bridge=null, float spacing=680, int weapon=ItemID.Dynamite, int rise=-70)
        {
            var bot=p.GetModPlayer<BotPlayer>();
            int x=(int)(p.Center.X/16);
            int dir=x<Main.maxTilesX/2?1:-1;
            int bank=bridge==null?x:dir>0?Math.Min(bridge.From,bridge.To):Math.Max(bridge.From,bridge.To);
            var f=new WallFight { Bank=bank, Direction=dir, Deck=bridge, Rise=rise, Weapon=weapon, gap=spacing, deaths=bot.Runner.Deaths };
            Stash.Toast(p);
            BotLog.Write($"Wall launch {bank}, run {dir}, initial gap {spacing}, weapon {weapon}",true);
            return f;
        }
        /// <summary>The Wall is already awake, because a doll fell into lava. It comes from the nearer end of the world.</summary>
        public static WallFight Join(Player p, WallBridge bridge)
        {
            var f=Create(p,bridge);
            f.launch=(int)(p.Center.X/16);
            f.Dropped=true;
            f.Doing="the Wall is coming";
            return f;
        }
        internal void End(string reason,bool won=false)
        {
            Won=won;
            Finished=true;
            Doing=reason;
            BotLog.Write("Wall "+reason,true);
        }
        internal NPC Observe(Player p)
        {
            foreach(var n in Main.ActiveNPCs)
            {
                if(n.type!=NPCID.WallofFlesh || Math.Abs(n.Center.X-p.Center.X)>Main.screenWidth/2+n.width/2 ||
                   Math.Abs(n.Center.Y-p.Center.Y)>Main.screenHeight/2+n.height/2)continue;
                Mouth=n.whoAmI;
                return n;
            }
            return null;
        }
        /// <summary>
        /// How far ahead of the Wall to throw: a stick burns five seconds, and that is how far the Wall gets in them.
        /// It speeds up in steps as its life goes down.
        /// </summary>
        internal static float Lead(float hp)
        {
            float speed=hp<0.1f?3.25f:hp<0.25f?2.65f:hp<0.5f?2.15f:hp<0.75f?1.75f:1.5f;
            return speed*300f+Tune.Lead;
        }
        internal int Move(Player p,NPC wall)
        {
            Used=Math.Max(Used,(int)((p.Center.X/16-Bank)*Direction));
            if(wall==null)return Mouth<0 && (p.Center.X/16-launch)*Direction<14?Direction:0;
            float hp=(float)wall.life/wall.lifeMax;
            // Start opening the gap before each leash change.
            // At 68% the Wall is still slow; 925 px makes a downward stick
            // fall short for a whole phase. Widen just before the real speed changes.
            float first=gap==680?Tune.WGap1:gap;
            float target=Weapon==ItemID.Dynamite ? (hp>Tune.WHp1?first:hp>Tune.WHp2?Math.Max(Tune.WGap2,first):Tune.WGap3) : (hp>0.84f?gap:hp>0.68f?Math.Max(750,gap):925);
            if(Tune.Lead>0f && Weapon==ItemID.Dynamite)target=Lead(hp);
            target+=Tune.WallGap;
            if(Finishing(p,wall))target=Math.Min(target,Tune.FinishGap);
            float distance=(p.Center.X-wall.Center.X)*Direction;
            return distance<target?Direction:0;
        }
        /// <summary>A few arrows from the end, or nothing but arrows left: come closer and shoot the Wall itself, not what flies around it.</summary>
        internal bool Finishing(Player p,NPC wall)
        {
            if(Tune.Finish<=0f || wall==null || Weapon!=ItemID.Dynamite)return false;
            int bow=Pack.BowSlot(p);if(bow<0)return false;
            Item ammo=p.ChooseAmmo(p.inventory[bow]);if(ammo==null)return false;
            float hit=Math.Max(3f,p.GetWeaponDamage(p.inventory[bow])+ammo.damage-6f);
            return wall.life<=hit*Tune.FinishShots || Pack.Slot(p,i=>i.type==Weapon)<0;
        }
        /// <summary>How many columns of open lava the launch needs behind it.</summary>
        /// <summary>Lips where a doll already missed.</summary>
        public List<int> Avoid=new();
        public int Lip=>launch;
        public int Span=10, Reach=110;
        int launch, floor, lipWait; readonly int[] lipTicks=new int[7];
        bool near;
        internal static bool Shaft(int x,int y)
        {
            for(int i=1;i<=90 && y+i<Main.maxTilesY-10;i++)
            {
                // A film of it on somebody's roof doesn't burn a doll.
                if(Grid.Lava(x,y+i))return Tune.Lips<=0f || Grid.Lava(x,y+i+1);
                if(Grid.Blocks(x,y+i))break;
            }
            return false;
        }
        /// <summary>Picked beforehand, from all of the bridge.</summary>
        public int Aim;
        static bool Good(int a,int y,int dir,int wide,List<int> avoid)
        {
            // On a step the doll lands on the next one up: it has to be level from the feet to where the doll comes down.
            for(int k=0;k<=7;k++)for(int h=1;h<=3;h++)if(Grid.Blocks(a-k*dir,y-h))return false;
            if(avoid.Exists(q=>Math.Abs(q-a)<8))return false;
            // A thrown doll comes down four to six columns behind the feet. That much is always needed.
            for(int i=wide>=10?1:wide>=5?3:4;i<=Math.Max(6,wide);i++)if(!Shaft(a-i*dir,y))return false;
            return true;
        }
        /// <summary>
        /// The best place on the whole bridge to drop the doll, before walking anywhere: close to an end, for the runway, and on the side of
        /// the world that the Wall comes from. The preferred side first, wide openings first.
        /// </summary>
        public static bool Pick(WallBridge deck,int prefer,bool only,List<int> avoid,out int lip,out int wide)
        {
            int lo=Math.Min(deck.From,deck.To),hi=Math.Max(deck.From,deck.To),mid=Main.maxTilesX/2;
            foreach(var (span,reach) in new[]{(10,110),(5,110),(10,200),(3,110),(5,200),(3,300)})
                foreach(int dir in new[]{prefer,-prefer})
                {
                    if(only && dir!=prefer && reach<200)continue;
                    int bank=dir>0?lo:hi;
                    for(int d=9;d<=reach;d++)
                    {
                        int a=bank+d*dir;
                        if(a<=lo+3 || a>=hi-3 || (mid-a)*dir<6)break;
                        int y=deck.DeckAt(a);
                        if(!Grid.Solid(a,y) || Grid.Hurts(a,y) || !Grid.Solid(a+dir,deck.DeckAt(a+dir)) || Math.Abs(deck.DeckAt(a+dir)-y)>1)continue;
                        if(!Good(a,y,dir,span,avoid))continue;
                        lip=a;wide=span;return true;
                    }
                }
            lip=wide=0;return false;
        }
        /// <summary>Would a bridge started here have lava under its first hundred columns? That is where the doll goes in.</summary>
        public static bool LavaBy(int bank)
        {
            int dir=bank<Main.maxTilesX/2?1:-1,run=0,row=Main.UnderworldLayer+45;
            for(int d=6;d<110;d++)
            {
                int x=bank+d*dir;if((Main.maxTilesX/2-x)*dir<8)return false;
                run=!Grid.Blocks(x,row+3) && Shaft(x,row+3)?run+1:0;if(run>=8)return true;
            }
            return false;
        }
        public Inputs Tick(Player p,in MoveStats stats,bool sync)
        {
            Legs.Stats=stats;
            Legs.Synchronous=sync;
            if(Finished)return default;
            if(p.dead || p.GetModPlayer<BotPlayer>().Runner.Deaths!=deaths){End("died");return default;}
            if(Dropped)
            {
                var wall=Observe(p);
                // Woke up on the other side of it than expected: run the other way.
                if(wall!=null && !faced)
                {
                    faced=true;
                    if((p.Center.X-wall.Center.X)*Direction<0)
                    {
                        Direction=-Direction;
                        if(Deck!=null)Bank=Direction>0?Math.Min(Deck.From,Deck.To):Math.Max(Deck.From,Deck.To);
                        BotLog.Write("the Wall comes from the other side, turning around",true);
                    }
                }
                if(wall!=null) { wait=0; Doing=$"Wall {wall.life}"; }
                else if(++wait>1200){End("Wall out of sight");return default;}
                if(++clock%60==0)BotLog.Write($"fight {clock/60}s wall {(wall==null?-1:wall.life)} gap {(wall==null?0:(int)((p.Center.X-wall.Center.X)*Direction))} at {Runner.Where(p)} v {p.velocity.X:0.0},{p.velocity.Y:0.0} life {p.statLife} sticks {Pack.Count(p,i=>i.type==Weapon)} deck {(Deck==null?0:Deck.DeckAt((int)(p.Center.X/16)))}");
                return new Inputs { Dir=Move(p,wall) };
            }
            if(++elapsed>7200){End("launch timeout");return default;}
            int slot=Pack.Slot(p,i=>i.type==ItemID.GuideVoodooDoll);
            if(slot<0){End("missing doll");return default;}
            if(!NPC.AnyNPCs(NPCID.Guide)){End("missing Guide");return default;}
            int x=(int)(p.Center.X/16), y=(int)Math.Round(p.Bottom.Y/16);
            if(Deck!=null && y-Deck.DeckAt(x)>8 && p.velocity.Y==0){End("off the bridge");return default;}
            if(launch==0)
            {
                Doing="looking for lava";
                if(p.velocity.Y==0)
                {
                    for(int d=Aim!=0?-20:-1;d<=22;d++)
                    {
                        int a=x+d*Direction;
                        if(!Grid.Solid(a,y))continue;
                        if(Aim!=0 && a!=Aim || !Good(a,y,Direction,Span,Avoid))continue;
                        launch=a; floor=y; lipWait=0; near=false; Array.Clear(lipTicks,0,lipTicks.Length);
                        BotLog.Write($"Lava lip {launch},{floor}",true);
                        break;
                    }
                }
                // The rest of the bridge is the runway. Better from the other end than to spend it looking.
                if(launch==0 && (Aim!=0?(x-Aim)*Direction>24 || elapsed>60*45:(x-Bank)*Direction>Reach)){End("no lava near this end");return default;}
                if(launch==0)return new Inputs {Dir=Direction,Jump=p.velocity.X==0 && p.releaseJump || p.jump>0};
            }
            float mark=launch*16+8;
            // The two furthest tiles are out of reach of a short pickaxe from the lip, and they are just where the doll comes down. Those first, from closer by.
            if(!near)
            {
                bool left=false;
                for(int i=6;i>=5;i--)if(Grid.Blocks(launch-Direction*i,floor) && lipTicks[i]<=200 && Shaft(launch-Direction*i,floor))left=true;
                if(left)mark-=Direction*32; else near=true;
            }
            if(Math.Abs(mark-p.Center.X)>5 || Math.Abs(p.velocity.X)>0.4f || p.velocity.Y!=0)
            {
                if(++lipWait>900){BotLog.Write($"can't get to the lip at {launch}, looking for another");Avoid.Add(launch);launch=lipWait=0;return default;}
                // A step in the deck on the way there.
                bool step=Math.Abs(mark-p.Center.X)>20 && Math.Abs(p.velocity.X)<0.1f;
                return new Inputs { Dir=Steer.To(p.Center.X,p.velocity.X,mark,stats.Slow), Jump=p.velocity.Y==0?step && p.releaseJump:p.jump>0 };
            }
            if(y!=floor){Avoid.Add(launch);launch=0;return default;}
            for(int i=6;i>0;i--)
            {
                int a=launch-Direction*i;
                if(!Grid.Blocks(a,floor) || lipTicks[i]>200 || !Shaft(a,floor))continue;   // some won't budge, the rest is wide enough
                lipTicks[i]++;
                Doing=$"opening lip {a}";
                return new Inputs {Aim=new Vector2(a*16+8,floor*16+8), Use=Pack.Hold(p,Pack.BestPick(p))};
            }
            if(p.direction!=-Direction)return new Inputs { Dir=-Direction };
            if(!Main.mouseItem.IsAir || p.itemAnimation!=0 || !Pack.Hold(p,slot))return default;
            p.DropSelectedItem();
            Dropped=!HellRun.HasDoll(p);

            if(Dropped)BotLog.Write($"Wall drop {Runner.Where(p)}",true);
            return default;
        }
    }

    // Fighter can substitute a dodge for Tick. Maintain spacing and cursor
    // through those frames, leaving the normal healing and item timers intact.
    public sealed class WallControls : ModPlayer
    {
        int mx,my;
        bool borrowed;
        int hop, dash;
        WallFight steering;
        struct Threat
        {
            public Vector2 Position, Velocity;
            public int Width, Height, Damage;
            public bool Shot, Laser, Flying, Hungry;
        }
        readonly List<Threat> dangers = new();
        static bool OnScreen(Player p,Vector2 c,int w,int h)
            => Math.Abs(c.X-p.Center.X)<=Main.screenWidth/2+w/2 &&
               Math.Abs(c.Y-p.Center.Y)<=Main.screenHeight/2+h/2;
        static bool IsBossPart(NPC n)
            => n.type==NPCID.WallofFlesh || n.type==NPCID.WallofFleshEye;
        void LookAtDangers(Player p)
        {
            dangers.Clear();
            foreach(var q in Main.ActiveProjectiles)
                if(q.hostile && q.damage>0 && OnScreen(p,q.Center,q.width,q.height) &&
                    Vector2.DistanceSquared(q.Center,p.Center)<420f*420f)
                    dangers.Add(new Threat {Position=q.position,Velocity=q.velocity*(q.extraUpdates+1),
                        Width=q.width,Height=q.height,Damage=q.damage,Shot=true,Laser=q.type==ProjectileID.EyeLaser});
            foreach(var n in Main.ActiveNPCs)
                if(!n.friendly && n.damage>0 && !IsBossPart(n) &&
                    OnScreen(p,n.Center,n.width,n.height) && Vector2.DistanceSquared(n.Center,p.Center)<170f*170f)
                    dangers.Add(new Threat {Position=n.position,Velocity=n.velocity,
                        Width=n.width,Height=n.height,Damage=n.damage,Flying=n.noGravity,
                        Hungry=n.type==NPCID.TheHungry || n.type==NPCID.TheHungryII});
        }
        // Only examine short, legal movements. Predict the visible project's crossing
        // of our hitbox, not the Wall's internal firing timers.
        float HopRisk(Player p,int dir,int hold,bool shotsOnly=false,int firstDir=2,int firstTicks=0)
        {
            var stats=new MoveStats { MaxRun=p.maxRunSpeed, AccRun=Math.Max(p.accRunSpeed,p.maxRunSpeed),
                Accel=p.runAcceleration,Slow=p.runSlowdown };
            var g=Ghost.From(p,stats);
            int safe=p.immune?p.immuneTime:0;
            float risk=0;
            for(int t=0;t<34;t++)
            {
                g.Step(t<firstTicks?firstDir:dir,t<hold);
                if(Collision.LavaCollision(g.Pos,Ghost.W,Ghost.H))return 1000;
                if(t<safe)continue;
                foreach(var e in dangers)
                {
                    if(shotsOnly && !e.Shot)continue;
                    var pos=e.Position+e.Velocity*(t+1);
                    // Flying enemies can turn toward a jump. Inflate their contact
                    // envelope modestly rather than treating their velocity as fixed.
                    if(e.Flying && t>4)
                    {
                        var delta=g.Pos+new Vector2(Ghost.W/2,Ghost.H/2)-pos-new Vector2(e.Width/2,e.Height/2);
                        float len=delta.Length();
                        if(len>1)pos+=delta/len*Math.Min(30f,.035f*t*t);
                    }
                    if(pos.X<g.Pos.X+Ghost.W+4 && pos.X+e.Width>g.Pos.X-4 &&
                        pos.Y<g.Pos.Y+Ghost.H+4 && pos.Y+e.Height>g.Pos.Y-4)
                    {
                        risk+=Math.Max(2,e.Damage*(e.Laser?Tune.WLaser:e.Hungry?Tune.WHungry:1f)-p.statDefense*.5f)*(1.35f-t/68f);
                        safe=t+40;
                        break;
                    }
                }
            }
            if(hold>0)
            {
                // Never choose a dodge that ends over an open shaft or lava.
                int x=(int)((g.Pos.X+Ghost.W/2)/16), y=(int)((g.Bottom-1)/16);
                bool land=false;
                for(int i=1;i<=10;i++)
                {
                    if(!Grid.InBounds(x,y+i) || Grid.BadLiquid(x,y+i))break;
                    if(Grid.Support(x,y+i)){land=true;break;}
                }
                if(!land)return 1000;
            }
            return risk;
        }
        int DodgeHop(Player p,int dir,WallFight f,NPC wall,bool fuseEscape)
        {
            if(p.velocity.Y!=0 || !p.releaseJump || p.immune && p.immuneTime>20 ||
                Main.GameUpdateCount%2!=0)return 0;
            LookAtDangers(p);
            if(dangers.Count==0)return 0;
            float plain=HopRisk(p,dir,0,true);
            bool closeHungry=dangers.Exists(e=>e.Hungry &&
                Vector2.DistanceSquared(e.Position+new Vector2(e.Width/2,e.Height/2),p.Center)<Tune.WNear*Tune.WNear);
            // A tethered Hungry can punish a hop that would have avoided a
            // modest eye laser. Prefer a ground pulse in close contact.
            if(plain>=1000 || plain<Tune.WallHop && !closeHungry)return 0;
            float jumpPenalty=closeHungry?Tune.WJump:0f;
            int best=0,bestDash=0;float cost=HopRisk(p,dir,0);
            if(plain>=5)foreach(int h in new[]{3,8,14})
            {
                float r=HopRisk(p,dir,h)+Tune.WHopBase+h*.12f+jumpPenalty;
                if(r<cost){cost=r;best=h;}
            }
            // A short run pulse keeps the player on the bridge and changes
            // the crossing point of a diagonal projectile without jumping.
            // Never move back toward the Wall or override a fuse escape.
            float distance=(p.Center.X-wall.Center.X)*f.Direction;
            if(!fuseEscape && dir==0 && distance<965 &&
                (f.Deck==null || Math.Abs((f.Direction>0?Math.Max(f.Deck.From,f.Deck.To):Math.Min(f.Deck.From,f.Deck.To))-p.Center.X/16)>12))
            {
                foreach(int h in new[]{0,3,8})
                {
                    if(h>0 && plain<5)continue;
                    float r=HopRisk(p,dir,h,false,f.Direction,12)+Tune.WDash+h*.12f+(h>0?jumpPenalty:0f);
                    if(r<cost){cost=r;best=h;bestDash=12;}
                }
            }
            dash=bestDash;
            return best;
        }
        // Shoot an approaching mob instead of wasting the fallback arrows on the
        // hard-to-hit distant mouth. Only override a throw in close-contact range.
        static NPC ThreatTarget(Player p,WallFight f,float range)
        {
            NPC target=null;float best=float.MaxValue;
            foreach(var n in Main.ActiveNPCs)
            {
                if(n.friendly || n.damage<=0 || n.dontTakeDamage || IsBossPart(n) ||
                    !OnScreen(p,n.Center,n.width,n.height))continue;
                var d=n.Center-p.Center;
                float dist=d.Length()-n.width*.5f;
                if(dist>range || Math.Abs(d.Y)>180 || range<=105 && d.X*f.Direction< -65 && dist>75 ||
                    !Collision.CanHitLine(p.position,p.width,p.height,n.position,n.width,n.height))continue;
                float closing=Vector2.Dot(n.velocity-p.velocity,-d/Math.Max(1,d.Length()));
                float score=dist+Math.Max(0,n.life)*.45f-Math.Max(0,closing)*12f;
                if(score<best){target=n;best=score;}
            }
            return target;
        }
        WallFight Current => Player.whoAmI==Main.myPlayer && !Player.dead &&
            Player.GetModPlayer<BotPlayer>() is {Mode:BotMode.Running,Wall:{Dropped:true,Finished:false} f}?f:null;

        public override void PostUpdateRunSpeeds()
        {
            var f=Current;
            if(f==null){steering=null;hop=dash=0;return;}
            if(steering!=f){steering=f;hop=dash=0;}
            var p=Player;
            var wall=f.Observe(p);
            int dir=f.Move(p,wall);
            bool fuseEscape=false;
            foreach(var q in Main.ActiveProjectiles)
                if(q.owner==p.whoAmI && (q.type==ProjectileID.Dynamite || q.type==ProjectileID.Bomb) &&
                   q.timeLeft<Tune.WFuse && Math.Abs(q.Center.X-p.Center.X)<Tune.WClear && Math.Abs(q.Center.Y-p.Center.Y)<210)
                    {dir=f.Direction;fuseEscape=true;}
            if(dash>0){dir=f.Direction;dash--;}
            // Before the mouth is visible, the ordinary fighter already sees
            // local threats; keep its forward and jump dodge if it chose one.
            if(wall==null && f.Mouth<0 && p.GetModPlayer<BotPlayer>().Fighter.Dodging &&
                (f.Direction>0?p.controlRight:p.controlLeft))dir=f.Direction;
            bool priorJump=p.controlJump;
            p.controlLeft=dir<0;
            p.controlRight=dir>0;
            // A dodge onto a house roof can trap the runner beside a live fuse.
            // Keep to the deck until the next column really requires a jump.
            if(f.Weapon==ItemID.Dynamite)
            {
                int x=(int)(p.Center.X/16)+f.Direction;
                int feet=(int)((p.Bottom.Y-1)/16);
                bool blocked=Grid.Solid(x,feet-1) || Grid.Solid(x,feet-2);
                bool roof=p.velocity.Y>=0 && Grid.Through((int)(p.Center.X/16),feet+1) &&
                    (f.Deck==null || feet+1<f.Deck.DeckAt((int)(p.Center.X/16)));
                if(blocked || roof)hop=0;
                else if(wall!=null && hop==0 && dash==0 && !p.wet)
                {
                    hop=DodgeHop(p,dir,f,wall,fuseEscape);
                    if(dash>0){p.controlLeft=f.Direction<0;p.controlRight=f.Direction>0;}
                }
                p.controlJump=blocked && (p.jump>0 || p.velocity.Y==0 && p.releaseJump) || hop>0 ||
                    wall==null && f.Mouth<0 && !roof && priorJump && p.GetModPlayer<BotPlayer>().Fighter.Dodging;
                if(hop>0)hop--;
                p.controlDown=roof; // off a roof, never through the bridge
            }
            else if(p.jump>0 || dir!=0 && p.velocity.X==0 && p.velocity.Y==0 && p.releaseJump)
                p.controlJump=true;
        }
        public override bool PreItemCheck()
        {
            var f=Current;
            var p=Player;
            if(f==null)return true;
            // A held button starts the next bow shot in the very tick the last one ends, before this gets a say. Let go first.
            if(p.itemAnimation>0 || p.reuseDelay>0){p.controlUseItem=false;return true;}
            var wall=f.Observe(p);
            if(wall==null)return true;
            float behind=(p.Center.X-wall.Center.X)*f.Direction;
            bool fuse=f.Weapon==ItemID.Dynamite || f.Weapon==ItemID.Bomb;
            int slot=Pack.Slot(p,i=>i.type==f.Weapon);
            // Fuse weapons must land on the already traversed part of the deck.
            // Throw down and back so the Wall reaches them as they detonate.
            bool canThrow=slot>=0 && behind>210 && (!fuse || f.Used>14) &&
                Collision.CanHitLine(p.Center,1,1,p.Center+new Vector2(-f.Direction*86,-12),1,1);
            // Do not spend the first sticks outside their useful fuse range.
            float hp=(float)wall.life/wall.lifeMax;
            float maxGap=Tune.WallGap+(f.Weapon==ItemID.Dynamite ? (hp>Tune.WHp1?Tune.WMax1:hp>Tune.WHp2?Tune.WMax2:Tune.WMax3) : (hp>0.84f?755:955));
            if(f.Weapon==ItemID.Dynamite && (p.velocity.Y< -2 || p.velocity.Y>3))canThrow=false;
            if(Tune.Lead>0f && f.Weapon==ItemID.Dynamite){float lead=WallFight.Lead((float)wall.life/wall.lifeMax);maxGap=lead+Tune.Slack;if(behind<lead-Tune.Slack)canThrow=false;}
            if(fuse && (behind<Tune.WMin || behind>maxGap || p.velocity.X*f.Direction<0 ||
                !Collision.CanHitLine(p.Center,1,1,p.Center-new Vector2(f.Direction*105,0),1,1)))canThrow=false;
            if(f.Weapon==ItemID.Grenade)
                foreach(var n in Main.ActiveNPCs)
                    if(!n.friendly && n.damage>0 && Vector2.Distance(n.Center,p.Center)<120+n.width/2)
                    {canThrow=false;break;}
            bool finish=f.Finishing(p,wall);
            if(finish)canThrow=false;
            NPC threat=f.Weapon==ItemID.Dynamite?ThreatTarget(p,f,canThrow || finish?Tune.WallClose:Tune.WallNear):null;
            if(canThrow && threat?.type!=NPCID.Hellbat && Tune.WallHungry<=0f)threat=null;
            if(threat!=null && Pack.BowSlot(p)>=0)canThrow=false;
            Vector2 aim;
            if(canThrow)
            {
                float rise=fuse?f.Rise==-70?-Tune.WDown:f.Rise:145;
                // At long range against the still-slow Wall, loft the stick instead
                // of stopping it on the deck with a steep downward throw.
                if(f.Weapon==ItemID.Dynamite && hp>Tune.WLoftHp && behind>Tune.WLoft &&
                    Collision.CanHitLine(p.Center,1,1,p.Center+new Vector2(-f.Direction*160,-65),1,1))
                    rise=behind>Tune.WLoft+70?45:15;
                aim=p.Center+new Vector2(-f.Direction*(fuse?Tune.WBack:320),-rise);
                // It runs so fast at the end that a stick thrown back goes off behind it.
                if(f.Weapon==ItemID.Dynamite && hp<0.1f && Tune.Late!=0f)aim=p.Center+new Vector2(f.Direction*Tune.Late,-rise);
            }
            else
            {
                slot=Pack.BowSlot(p);
                if(slot<0 || Tune.Bow<=0f && f.Weapon==ItemID.Dynamite && Pack.Slot(p,i=>i.type==f.Weapon)>=0 && behind>330 && behind<maxGap+60){p.controlUseItem=false;return true;}   // a bow shot now would cost the next throw
                // Something in the arrow's way: leave that one, the Wall is there to be shot.
                if(Tune.Sure>0f && threat!=null && !Fighter.Free(p,threat,p.inventory[slot]))threat=null;
                NPC target=threat??wall;
                if(threat==null)foreach(var n in Main.ActiveNPCs)
                    if(n.type==NPCID.WallofFleshEye && Math.Abs(n.Center.X-p.Center.X)<Main.screenWidth/2 &&
                       Math.Abs(n.Center.Y-p.Center.Y)<Main.screenHeight/2 &&
                       Collision.CanHitLine(p.position,p.width,p.height,n.position,n.width,n.height))
                    {target=n;break;}
                float t=Vector2.Distance(p.Center,target.Center)/(p.inventory[slot].shootSpeed+3.5f);
                float fall=Math.Max(0,t-15);
                aim=target.Center+target.velocity*t-new Vector2(0,0.05f*fall*fall);
                if(threat==null && (finish || Tune.Sure>0f))
                {
                    if(Shot(p,slot,wall,out Vector2 sure))aim=sure;
                    else if(Tune.Sure>0f){p.controlUseItem=false;return true;}   // no way through right now
                }
            }
            if(!Pack.Hold(p,slot)){p.controlUseItem=false;return true;}
            mx=Main.mouseX; my=Main.mouseY; borrowed=true;
            Main.mouseX=(int)(aim.X-Main.screenPosition.X);
            Main.mouseY=(int)(aim.Y-Main.screenPosition.Y);
            p.controlUseItem=p.releaseUseItem || p.HeldItem.autoReuse;
            return true;
        }
        /// <summary>Flies the arrow ahead at every angle, and takes the one that meets an eye or the mouth soonest.</summary>
        static bool Shot(Player p,int bow,NPC wall,out Vector2 aim)
        {
            aim=default;Item ammo=p.ChooseAmmo(p.inventory[bow]);if(ammo==null)return false;
            float speed=p.inventory[bow].shootSpeed+ammo.shootSpeed;int side=Math.Sign(wall.Center.X-p.Center.X);if(side==0)return false;
            int best=int.MaxValue;
            for(int a=-14;a<=60;a++)
            {
                double r=a*Math.PI/180;var v=new Vector2((float)Math.Cos(r)*side,-(float)Math.Sin(r))*speed;var dir=v;var at=p.Center;
                for(int t=1;t<150 && t<best;t++)
                {
                    if(t>15)v.Y=Math.Min(16f,v.Y+0.1f);
                    at+=v;
                    int x=(int)(at.X/16),y=(int)(at.Y/16);if(!Grid.InBounds(x,y) || Grid.Blocks(x,y) || Tune.Sure>0f && Fighter.Bumps(at))break;
                    bool hit=false;
                    foreach(var n in Main.ActiveNPCs)
                    {
                        if(!IsBossPart(n))continue;
                        var c=n.Center+new Vector2(wall.velocity.X*t,n.velocity.Y*Math.Min(t,20));
                        if(Math.Abs(at.X-c.X)<n.width*.4f && Math.Abs(at.Y-c.Y)<n.height*.35f){hit=true;break;}
                    }
                    if(hit){best=t;aim=p.Center+dir*30f;break;}
                }
            }
            return best<int.MaxValue;
        }
        public override void PostItemCheck()
        {
            if(!borrowed)return;
            Main.mouseX=mx; Main.mouseY=my; borrowed=false;
        }
    }
    public sealed class WallDeath : GlobalNPC
    {
        public override void OnKill(NPC n)
        {
            if(n.type==NPCID.WallofFlesh && Main.netMode==NetmodeID.SinglePlayer &&
                Main.LocalPlayer.GetModPlayer<BotPlayer>().Wall is {} f && f.Mouth==n.whoAmI)
                f.End("defeated",true);
        }
    }
    public sealed class WallCommand : ModCommand
    {
        public override string Command=>"wallfight";
        public override CommandType Type=>CommandType.Chat;
        public override string Description=>"Stand at the outer lip with one doll. /wallfight grenade|bomb|dynamite|bee";
        public override void Action(CommandCaller caller,string input,string[] args)
        {
            int weapon=WallFight.TypeFor(args.Length==0?"dynamite":args[0]);
            if(weapon==0){caller.Reply(Description);return;}
            if(Main.netMode==NetmodeID.SinglePlayer)WallFight.Start(caller.Player,weapon:weapon);
        }
    }
}
