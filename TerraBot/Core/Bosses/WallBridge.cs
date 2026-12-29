using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core.Bosses
{
    // Construction only. Start on a dry bank and extend toward world center.
    public sealed class WallBridge : IJob
    {
        public Runner Legs { get; } = new();
        public bool AllowShelter => false;
        public bool Finished { get; private set; }
        public bool Complete { get; private set; }
        public string Doing { get; private set; } = "starting bridge";
        public int Length => Math.Abs(edge-origin);
        public int Falls { get; private set; }
        public int Recovered { get; private set; }
        /// <summary>The dynamite fight used 442 tiles at most.</summary>
        /// <summary>How long it gets. The running in a won fight takes 175 tiles, 252 in all but three of a hundred.</summary>
        static int Goal => (int)Tune.Span;
        public const int Most = 520;
        /// <summary>First column, direction, and the height of the deck at every column.</summary>
        public int[] Notes()
        {
            var a=new int[Length+3]; a[0]=origin; a[1]=dir;
            for(int i=0;i<=Length;i++)a[i+2]=floors[i];
            return a;
        }
        public static WallBridge Unpack(int[] a)
        {
            var b=new WallBridge{origin=a[0],dir=a[1]};
            int n=Math.Min(a.Length-3,Goal);
            for(int i=0;i<=n;i++)b.floors[i]=a[i+2];
            b.edge=b.origin+b.dir*n; b.deck=b.top=b.floors[n]; b.lastStep=n;
            b.baseline=Math.Max(b.deck,Low); b.Complete=n>=Goal;
            return b;
        }
        /// <summary>As high as a bridge should be: in the open hall, not up in its roof.</summary>
        static int Low=>Main.UnderworldLayer+45;
        // Keep a record of built steps so descending the ramp is not mistaken for falling.
        readonly int[] floors=new int[Most+1];
        int lastStep=-1, baseline;
        // Blocks put under the deck on purpose, to step down onto.
        readonly System.Collections.Generic.HashSet<Point> support=new();
        int mapLength, mapTicks, jam, flee, high, evade, retreat, origin, edge, deck, top, dir, stalls, deaths, quiet;
        bool rising, fallen, resting, inbound;
        public WallBridge() => deaths=Main.LocalPlayer.GetModPlayer<BotPlayer>().Runner.Deaths;
        /// <summary>Back on the deck after a death: carry on building.</summary>
        public void Resume() { deaths=Main.LocalPlayer.GetModPlayer<BotPlayer>().Runner.Deaths; fallen=false; stalls=0; mapTicks=0; jam=0; high=0; quiet=0; flee=0; retreat=0; }
        public static WallBridge Start(Player p)
        {
            var bot = p.GetModPlayer<BotPlayer>();
            bot.Start(new ColumnGoal(Runner.Where(p).X, 100000));
            var bridge = new WallBridge();
            bot.Job=bridge;
            return bridge;
        }
        Inputs End(string reason)
        {
            Finished=true;
            Doing=$"Bridge {Length} tiles, {reason}";
            BotLog.Write(Doing,true);
            Legs.Forget();
            return default;
        }
        // Any plain block holds: after gearing up the bot carries far more dirt, mud and ash than stone.
        static int Stone(Player p) => Pack.FillerSlot(p);
        /// <summary>Column of the first and the last deck tile, and how high the deck is at a column.</summary>
        public int From => origin;
        public int To => edge;
        public int DeckAt(int column) => floors[Math.Clamp((column-origin)*dir,0,Length)];
        int plugAt=-1,plugTicks;
        /// <summary>Lava behind rock is no trouble: only what has somewhere to run.</summary>
        static bool Leaks(int x,int y)
        {
            bool Open(int a,int b)=>!Grid.Solid(a,b) && !Grid.BadLiquid(a,b);
            return Open(x-1,y) || Open(x+1,y) || Open(x,y+1) || Open(x,y-1);
        }
        static Inputs Work(Player p,Inputs io,int slot,int x,int y)
        {
            io.Aim=new Vector2(x*16+8,y*16+8);
            io.Use=Pack.Hold(p,slot);
            return io;
        }
        // Let Fighter handle aiming and dodging. Ignore enemies sealed below the deck.
        /// <summary>Fireballs and the like: the game has them as enemies, but they fly straight like a shot.</summary>
        static bool Ball(NPC n)=>n.type is NPCID.BurningSphere or NPCID.ChaosBall or NPCID.WaterSphere;
        /// <summary>Somebody who fires from afar, in sight.</summary>
        internal static bool Gunner(Player p)
        {
            foreach(NPC n in Main.ActiveNPCs)
                if(n.type is NPCID.FireImp or NPCID.Demon && Vector2.DistanceSquared(p.Center,n.Center)<560*560 && Collision.CanHitLine(p.position,p.width,p.height,n.position,n.width,n.height))return true;
            return false;
        }
        static bool Danger(Player p, bool steady)
        {
            foreach(NPC n in Main.ActiveNPCs)
            {
                if(n.friendly || n.damage<=0 || n.dontTakeDamage || n.CountsAsACritter) continue;
                float range=n.type==NPCID.VoodooDemon?155:n.type==NPCID.Demon?420:245;
                if(steady)
                {
                    if(Ball(n))continue;   // Evade steps out of its way
                    if(n.type==NPCID.FireImp)range=90;   // stays where it is
                    if(n.type==NPCID.Demon)range=200;
                }
                if(Vector2.DistanceSquared(p.Center,n.Center)>range*range) continue;
                if(Collision.CanHitLine(p.position,p.width,p.height,n.position,n.width,n.height)) return true;
            }
            return false;
        }
        // Evaluate each incoming volley against the movement Fighter chose.
        // Recompute from observed velocities every tick as sickles accelerate.
        readonly Entity[] volley=new Entity[12];
        void Evade(Player p)
        {
            if(Length<8 || p.immuneTime>15)return;
            int count=0;
            foreach(var q in Main.ActiveProjectiles)
            {
                if(!q.hostile || q.damage<=0)continue;
                var delta=p.Center-q.Center;
                if(delta.LengthSquared()>330*330 || Vector2.Dot(delta,q.velocity)<=0)continue;
                volley[count++]=q;
                if(count==volley.Length)break;
            }
            if(Tune.Poise>0f)
                foreach(var n in Main.ActiveNPCs)
                {
                    if(count==volley.Length)break;
                    if(Ball(n) && Vector2.DistanceSquared(p.Center,n.Center)<330*330 && Vector2.Dot(p.Center-n.Center,n.velocity)>0)volley[count++]=n;
                }
            if(count==0)return;
            int planned=p.controlLeft?-1:p.controlRight?1:0;
            float Cost(int move,bool jump)
            {
                var g=Ghost.From(p,Legs.Stats);
                float cost=0;
                for(int t=1;t<=29;t++)
                {
                    g.Step(move,jump && t<=14);
                    var center=g.Pos+new Vector2(10,21);
                    if((center.X-edge*16-8)*dir>2 || (center.X-origin*16-8)*dir<0 || g.Bottom>p.Bottom.Y+144)return 5000;
                    for(int i=0;i<count;i++)
                    {
                        var q=volley[i];
                        var d=center-(q.Center+q.velocity*(t*(1+(q is Projectile s?s.extraUpdates:0))*(q is Projectile{type:ProjectileID.DemonSickle} && q.velocity.LengthSquared()<120 ? 1+0.012f*t : 1)));
                        float dx=Math.Max(0,Math.Abs(d.X)-10-q.width/2);
                        float dy=Math.Max(0,Math.Abs(d.Y)-21-q.height/2);
                        float r=dx*dx+dy*dy;
                        if(r<625)cost+=(30-t)*(r==0?4:1-r/625);
                    }
                }
                return cost;
            }
            float best=Cost(planned,p.controlJump);
            if(best<6)return;
            for(int m=-1;m<=1;m++)
                for(int j=0;j<2;j++)
                {
                    float risk=Cost(m,j!=0);
                    if(risk+3>=best)continue;
                    best=risk;
                    p.controlLeft=m<0;
                    p.controlRight=m>0;
                    p.controlJump=j!=0;
                }
        }

        internal void GuardEdge(Player p)
        {
            if(origin==0 || fallen)return;
            if(Length<3)
            {
                float offset=origin*16+8-p.Center.X;
                int move=Steer.To(p.Center.X,p.velocity.X,origin*16+8,0.2f);
                if(Math.Abs(offset)>2 || Math.Abs(p.velocity.X)>0.1f)
                {
                    p.controlLeft=move<0;
                    p.controlRight=move>0;
                }
                return;
            }
            if(p.HasBuff(BuffID.Burning))
            {
                p.controlJump=p.velocity.Y==0?p.releaseJump:p.jump>0;
                p.controlRight=p.velocity.X>=0;
                p.controlLeft=!p.controlRight;
            }
            Evade(p);
            float behind=(edge*16+8-p.Center.X)*dir;
            if(behind<48 && p.velocity.X*dir>2.4f || behind<26 && p.velocity.X*dir>0.8f || behind<0)
            {
                p.controlLeft=dir>0;
                p.controlRight=dir<0;
            }
        }

        public Inputs Tick(Player p,in MoveStats stats,bool sync)
        {
            Legs.Stats=stats;
            Legs.Synchronous=sync;
            if(Finished) return default;
            if(p.dead || p.GetModPlayer<BotPlayer>().Runner.Deaths!=deaths) return End("died");
            int x=(int)(p.Center.X/16);
            if(origin==0)
            {
                if(p.Center.Y/16<Main.UnderworldLayer) return End("start in Underworld");
                if(p.velocity.Y!=0) return default;
                origin=edge=x;
                top=(int)Math.Round(p.Bottom.Y/16);
                if(!Grid.Solid(origin,top)) return End("need a solid bank");
                dir=origin<Main.maxTilesX/2?1:-1;
                int h=Math.Clamp(top-Main.UnderworldLayer-45,5,28);
                deck=top-h;
                baseline=Math.Max(deck,Low);
                WorldNotes.Bridge=this; WorldNotes.Camped=false;
                BotLog.Write($"Bridge start {origin},{top} direction {dir} deck {deck}",true);
            }
            var io=new Inputs();
            if(Length!=mapLength){mapLength=Length;mapTicks=0;}else if(++mapTicks==4000)BotLog.Map($"no progress for a while, {Doing}, edge {edge},{deck}, rising {rising}",x,(int)(p.Bottom.Y/16),20,12);
            if(mapTicks>9000 && Length>0)return End($"no way on from {edge},{deck}");
            floors[Length]=Math.Max(top,deck);
            int floor=floors[Math.Clamp((x-origin)*dir,0,Length)];
            if(p.Bottom.Y>floor*16+32 && !fallen)
            {
                fallen=true;
                Falls++;
                BotLog.Write($"Bridge fall at {Runner.Where(p)} edge {edge},{floor}",true);
            }
            // Waiting for the potion to be ready again is a minute of standing there. Hurt but not badly, it builds on.
            bool onward=Tune.Onward>0 && p.potionDelay>0;
            if(p.statLife<p.statLifeMax2*(onward?Tune.Onward:0.8f)) resting=true;
            if(p.statLife*5<p.statLifeMax2*4 && p.potionDelay==0 && p.QuickHeal_GetItemToUse()!=null)
            {
                p.QuickHeal();
                BotLog.Write($"Bridge quick heal to {p.statLife} HP at {Length}");
            }
            if(fallen)
            {
                if(p.Bottom.Y<=floor*16+16 && p.velocity.Y==0 && (edge-x)*dir>=-1 && (x-origin)*dir>=-1)
                {
                    fallen=false;
                    Recovered++;
                    Legs.Forget();
                    BotLog.Write($"Bridge recovered at {Runner.Where(p)}",true);
                }
                else
                {
                    Doing=$"recovering {Length}";
                    int index=Math.Clamp((x-origin)*dir,0,Math.Max(0,Length-2));
                    int tx=origin+dir*index;
                    floor=floors[index];
                    if(Legs.Want is not SpotGoal g || g.Target.X!=tx || g.Target.Y!=floor-1 || Legs.Finished)
                        Legs.Begin(new SpotGoal(tx,floor-1,1));
                    return Legs.Tick(p);
                }
            }
            if(p.Bottom.Y<floor*16-20 && Length>0)high++;else high=0;
            // A dodge can put us on a house roof. Cut down to the recorded
            // deck, including support under the other foot on a sloped block.
            if(high>36 && !p.HasBuff(BuffID.Burning) && Math.Abs(p.velocity.Y)<1 && (edge-x)*dir>=0)
            {
                io.Down=true;
                Doing=$"descending {Length}";
                int feet=(int)(p.Bottom.Y/16);
                for(int y=feet;y<=feet+1 && y<floor;y++)
                    for(int a=(int)(p.Left.X/16);a<=(int)((p.Right.X-0.1f)/16);a++)
                    {
                        if(HellRun.Room(a,y) || !Grid.Solid(a,y) || y>=floors[Math.Clamp((a-origin)*dir,0,Length)])continue;
                        if(!Grid.Lava(a,y+1))return Work(p,io,Pack.BestPick(p),a,y);
                    }
                io.Dir=(edge-x)*dir>2?dir:-dir;
                return io;
            }
            foreach(var q in Main.ActiveProjectiles)
                if(q.hostile && q.damage>0 && Vector2.DistanceSquared(q.Center,p.Center)<350*350 &&
                    Vector2.Dot(q.velocity,p.Center-q.Center)>0)evade=55;
            bool steady=Tune.Poise>0f && Length>=8;
            if(steady)evade=flee=0;
            if(evade>0)flee=95;
            if(flee>0)flee--;
            if(Danger(p,steady))
            {
                quiet=18;
                retreat=Math.Max(retreat,Math.Min(20,(edge-x)*dir+5));
            }
            // Lava leaks onto the deck where the bridge cuts through rock. Plug it before anything else, from a step away.
            // The game takes no solid block in a cell with lava in it, so this closes the hole once it has drained, and keeps a step away until then.
            if(Length>4 && !p.lavaWet && Stone(p)>=0)
                for(int k=1;k<=5;k++)
                    for(int side=-1;side<=1;side+=2)
                    {
                        int a=x+k*side, i=(a-origin)*dir;
                        if(i<0 || i>Length)continue;
                        for(int b=floors[i]-1;b>=floors[i]-4;b--)
                        {
                            if(!Grid.BadLiquid(a,b) || Main.tile[a,b].HasTile || !Leaks(a,b))continue;
                            Doing=$"plugging lava {Length}";
                            // It keeps coming: a pool, not a leak. Never stand next to that hoping, start past it.
                            if(Length!=plugAt){plugAt=Length;plugTicks=0;}
                            if(++plugTicks>900)return End($"lava keeps coming at {a},{b}");
                            io.Dir=k<=2 && (x+side*-3-origin)*dir>=0 && (x+side*-3-origin)*dir<=Length?-side:Steer.To(p.Center.X,p.velocity.X,x*16+8,stats.Slow);
                            return Work(p,io,Stone(p),a,b);
                        }
                    }
            if(quiet>0 || resting || flee>0)
            {
                if(quiet>0)quiet--;
                if(evade>0)evade--;
                // Keep moving through volleys. Turn well before either end,
                // then stop for faster regen once all incoming fire has gone.
                int behind=(edge-x)*dir;
                if(flee>0 || resting)
                {
                    int limit=Math.Max(0,Length-6);
                    if(behind>=limit-2)inbound=true;
                    if(behind<=10)inbound=false;
                    if(flee>0)retreat=inbound?6:limit;
                    else retreat=Math.Clamp(behind,Math.Min(25,limit),limit);
                }
                if(p.statLife>=p.statLifeMax2*(onward?Math.Min(0.88f,Tune.Onward+0.08f):0.88f)) resting=false;
                Doing=quiet>0 || flee>0 ? $"defending {Length}" : $"healing {Length}";
                io.Dir=Steer.To(p.Center.X,p.velocity.X,(edge-dir*Math.Min(Math.Max(0,Length-3),Math.Max(0,retreat)))*16+8,stats.Slow);
                if(Length>10 && io.Dir!=0 && p.velocity.X==0 && p.velocity.Y==0 && Grid.Solid(x+io.Dir,floor-1))
                    io.Jump=p.releaseJump;
                else if(p.velocity.Y<0 && p.jump>0 && Math.Abs(p.velocity.X)<0.1f)io.Jump=true;
                return io;
            }
            retreat=0;
            if((edge-x)*dir>4)
            {
                Doing=$"resuming {Length}";
                jam=Math.Abs(p.velocity.X)<0.1f?jam+1:0;
                if(jam==240)BotLog.Map($"jammed resuming, edge {edge},{deck}, floor here {floor}",x,floor);
                io.Dir=dir;
                int climb=floor;
                for(int k=1;k<=2;k++)climb=Math.Min(climb,DeckAt(x+k*dir));
                // A step in the deck: hold the jump, a tap only clears two blocks.
                if(p.Bottom.Y>climb*16+4)
                {
                    int tool=Pack.BestPick(p);
                    if(jam>45 && jam%90>45 && tool>=0)
                        for(int k=-1;k<=1;k++)
                            for(int b=climb-1;b>=climb-5;b--)
                            {
                                int a=x+k*dir;
                                if(b>=DeckAt(a) || !Grid.Blocks(a,b) || Grid.Lava(a,b-1) || Grid.DigTicks(a,b,p.inventory[tool].pick,p.inventory[tool].useTime)<0)continue;
                                io.Dir=0;
                                return Work(p,io,tool,a,b);
                            }
                    if(p.velocity.X*dir<1 || p.Bottom.Y>climb*16+20)io.Jump=p.velocity.Y==0?p.releaseJump:p.jump>0;
                    return io;
                }
                if(p.Bottom.Y<floor*16-10){
                    io.Down=true;
                    if(p.velocity.Y==0 && Grid.Solid(x,(int)(p.Bottom.Y/16)))return Work(p,io,Pack.BestPick(p),x,(int)(p.Bottom.Y/16));
                }
                else if(p.velocity.X==0)io.Jump=p.velocity.Y==0?p.releaseJump:p.jump>0;
                return io;
            }
            Doing=$"building {Length} at {edge},{deck}";
            if(++stalls==450 && Math.Abs(x-edge)<12 && Math.Abs(p.Bottom.Y/16-deck)<16){
                for(int dy=-10;dy<=1;dy++){
                    string row="";
                    for(int dx=-3;dx<=6;dx++){ Tile a=Main.tile[edge+dx*dir,deck+dy];row+=a.HasTile?$"{a.TileType,4}":"   ."; }
                    BotLog.Write($"row {dy} {row} rising={rising} p={p.Bottom/16} held={p.HeldItem.Name}");
                }
            }
            if(stalls>1200){BotLog.Map($"stalled, top {top}",edge,deck);return End($"stalled at {edge},{deck}");}
            if(Stone(p)<0)return End("out of stone");
            while(top>deck && Grid.Solid(origin,top-1)){top--;stalls=0;}
            if(top>deck)
            {
                io.Dir=Steer.To(p.Center.X,p.velocity.X,origin*16+8,stats.Slow);
                if(Math.Abs(p.Center.X-origin*16-8)>7)return io;
                // A small landing every few blocks catches sideways knockback on the way up.
                if((top-deck)%5==1 && p.velocity.Y==0 && Math.Abs(p.Bottom.Y-top*16)<2 && stalls<90)
                {
                    for(int side=-1;side<=1;side+=2)
                        if(!Main.tile[origin+side,top].HasTile)
                            return Work(p,io,Stone(p),origin+side,top);
                }
                for(int j=4;j<=5;j++)
                    for(int offset=-1;offset<=1;offset++)
                    {
                        if(!Grid.Blocks(origin+offset,top-j))continue;
                        int tool=Pack.BestPick(p);
                        if(tool<0 || Grid.DigTicks(origin+offset,top-j,p.inventory[tool].pick,p.inventory[tool].useTime)<0)
                        {deck=top;return io;}
                        return Work(p,io,tool,origin+offset,top-j);
                    }
                io.Jump=p.velocity.Y==0 ? p.releaseJump : p.jump>0;
                if(p.Bottom.Y<=(top-1)*16)return Work(p,io,Stone(p),origin,top-1);
                return io;
            }
            io.Dir=Steer.To(p.Center.X,p.velocity.X,(edge-dir*Math.Min(Length,3))*16+8,stats.Slow);
            if(p.Bottom.Y<deck*16-24 && p.velocity.Y==0)
            {
                io.Down=true;
                io.Dir=dir;
                if(Grid.Solid(x,(int)(p.Bottom.Y/16)))return Work(p,io,Pack.BestPick(p),x,(int)(p.Bottom.Y/16));
                return io;
            }
            if(p.Bottom.Y>deck*16+17 && (edge-x)*dir<=4)
            {
                io.Dir=Steer.To(p.Center.X,p.velocity.X,edge*16+8,stats.Slow);
                io.Jump=p.velocity.Y==0?p.releaseJump:p.jump>0;
                for(int j=1;j<=4;j++)
                    for(int k=1;k<=3;k++)
                        if(Grid.Blocks(edge-dir*k,deck-j))
                            return Work(p,io,Pack.BestPick(p),edge-dir*k,deck-j);
                return io;
            }
            if(Math.Abs(x-edge)>4)return io;
            if(Length>=Goal)
            {
                if(p.velocity.Y!=0 || Math.Abs(p.Bottom.Y-deck*16)>18)return io;
                Complete=true;
                return End($"ready with {p.statLife} HP");
            }
            int next=edge+dir, pick=Pack.BestPick(p);
            // Step back down after a building, while the space below is
            // still clear. Place support first so every block stays attached.
            if(deck<baseline && !rising && Length-lastStep>5 && stalls<80 &&
                p.velocity.Y==0 && Math.Abs(p.Bottom.Y/16-deck)<0.6f)
            {
                bool clear=true;
                for(int k=0;k<=14 && clear;k++)
                    for(int b=deck-3;b<=Math.Min(baseline,deck+8)+1;b++)
                    {
                        int a=edge+k*dir;
                        if(k==0 && b<=deck+1)continue;
                        if(Grid.Lava(a,b) || Main.tile[a,b].HasTile){clear=false;break;}
                    }
                if(clear)
                {
                    if(!Grid.Solid(edge,deck+1))return Work(p,io,Stone(p),edge,deck+1);
                    if(!Grid.Solid(next,deck+1)){support.Add(new Point(next,deck+1));return Work(p,io,Stone(p),next,deck+1);}
                }
            }
            if(deck<baseline && !Grid.Solid(next,deck) && Grid.Solid(next,deck+1) &&
                support.Contains(new Point(next,deck+1)) && !Grid.Lava(next,deck) &&
                !Grid.Blocks(next,deck-1) && !Grid.Blocks(next,deck-2))
            {
                edge=next;
                top=++deck;
                stalls=0;
                lastStep=Length-3;
                return io;
            }
            // Begin the ramp early enough to walk up instead of towering
            // beside a furnace. Allow just one planned rise per column.
            if(!rising && lastStep!=Length && Length>4 && deck>Main.UnderworldLayer+38)
            {
                for(int k=1;k<=9;k++)
                {
                    int a=edge+k*dir;
                    Tile hazard=Main.tile[a,deck-k+1];
                    if(!hazard.HasTile || hazard.TileType!=TileID.Hellforge && hazard.TileType!=TileID.HellstoneBrick)continue;
                    if(Grid.Solid(edge,deck-4) || Grid.Solid(edge-dir,deck-4))break;
                    rising=true;
                    break;
                }
            }
            // Clear the airway before placing the next block. Remove a door or
            // furniture supporting a wall before giving up on the flat route.
            Tile t=Main.tile[next,deck];
            for(int b=deck-3;b<deck && !rising;b++)
            {
                Tile cell=Main.tile[next,b];
                if(Grid.Lava(next,b)){rising=true;break;}
                if(!Grid.Blocks(next,b) && !(cell.HasTile && cell.TileType==TileID.ClosedDoor))continue;
                if(pick<0 || Grid.Lava(next,b-1) || Grid.Lava(next+dir,b) || Grid.Hurts(next,b) || stalls>360)
                    rising=true;
                else
                {
                    if(stalls>100 && Main.tile[next,b-1].HasTile && !Grid.Solid(next,b-1))
                        return Work(p,io,pick,next,b-1);
                    return Work(p,io,pick,next,b);
                }
            }
            if(!rising && t.HasTile && (!Grid.Solid(next,deck) || t.TileType==TileID.HellstoneBrick))
            {
                if(stalls<340 && !Grid.Lava(next+dir,deck))return Work(p,io,pick,next,deck);
                rising=true;
            }
            if(stalls>360 || Grid.Hurts(next,deck))rising=true;
            
            if(rising)
            {
                for(int b=deck-4;b<deck-1;b++)
                    for(int k=0;k<3;k++)
                        if(Grid.Blocks(edge-dir*k,b) && !Grid.Lava(edge-dir*k,b-1))return Work(p,io,pick,edge-dir*k,b);
                if(!Grid.Solid(edge,deck-1))
                {
                    if(Main.tile[edge,deck-1].HasTile)return Work(p,io,pick,edge,deck-1);
                    return Work(p,io,Stone(p),edge,deck-1);
                }
                lastStep=Length;
                top=--deck;
                rising=false;
                stalls=0;
                return io;
            }
            if(!Grid.Solid(next,deck))
            {
                if(stalls>60)io.Dir=Steer.To(p.Center.X,p.velocity.X,(edge-dir)*16+8,stats.Slow);
                return Work(p,io,Stone(p),next,deck);
            }
            edge=next;
            stalls=0;
            if(Length%25==0)BotLog.Write($"Bridge {Length} edge {edge},{deck} hp {p.statLife}");
            return io;
        }
    }
    // Fighter still handles dodges. Use the bow even at point blank instead of
    // switching to the starting shortsword while surrounded by bats or worms.
    public sealed class BridgeGuard : ModPlayer
    {
        int mx,my;
        bool borrowed;
        public override void PreUpdate()
        {
            if(Player.whoAmI==Main.myPlayer && Player.GetModPlayer<BotPlayer>() is {Mode:BotMode.Running,Bridge:{} b})
                b.GuardEdge(Player);
        }
        public override bool PreItemCheck()
        {
            var p=Player;
            if(p.whoAmI!=Main.myPlayer || p.dead || p.itemAnimation>0 || p.reuseDelay>0)return true;
            var bot=p.GetModPlayer<BotPlayer>();
            if(bot.Mode!=BotMode.Running || bot.Bridge==null || bot.Gear!=null ||
                bot.Doing=="catching a fall" || bot.Doing.StartsWith("hunting") || p.controlUseItem && (p.HeldItem.createTile>=TileID.Dirt || p.HeldItem.pick>0))return true;
            NPC target=null;
            float best=float.MaxValue;
            foreach(var n in Main.ActiveNPCs)
            {
                if(n.friendly || n.damage<=0 || n.dontTakeDamage || n.CountsAsACritter || n.townNPC)continue;
                if(n.type==NPCID.VoodooDemon && !HellRun.DollSafe(n))continue;
                Vector2 d=n.Center-p.Center;
                if(d.LengthSquared()>535*535 || !Collision.CanHitLine(p.position,p.width,p.height,n.position,n.width,n.height))continue;
                float score=d.Length()+Math.Min(n.life,90)*0.3f;
                if(n.type==NPCID.VoodooDemon && d.Length()>155)score+=600;
                if(score<best){best=score;target=n;}
            }
            if(target==null)return true;
            if(best>=600){p.controlUseItem=false;return true;}
            int slot=Pack.BowSlot(p);
            if(slot<0 || !Pack.Hold(p,slot))return true;
            Vector2 aim=target.Center;
            float speed=p.HeldItem.shootSpeed+3.5f;
            for(int k=0;k<3;k++)
            {
                float t=Vector2.Distance(aim,p.Center)/speed;
                float drop=Math.Max(0,t-15);
                aim=target.Center+target.velocity*Math.Min(t,24)-new Vector2(0,0.05f*drop*drop);
            }
            mx=Main.mouseX;my=Main.mouseY;borrowed=true;
            Main.mouseX=(int)(aim.X-Main.screenPosition.X);
            Main.mouseY=(int)(aim.Y-Main.screenPosition.Y);
            p.controlUseItem=p.releaseUseItem || p.HeldItem.autoReuse;
            return true;
        }
        public override void PostItemCheck()
        {
            if(!borrowed)return;
            Main.mouseX=mx;Main.mouseY=my;borrowed=false;
        }
    }
    public sealed class BridgeCommand : ModCommand
    {
        public override string Command=>"wallbridge";
        public override CommandType Type=>CommandType.Chat;
        public override string Description=>"Build an Underworld bridge from a dry bank";
        public override void Action(CommandCaller caller,string input,string[] args)
        {
            if(Main.netMode!=NetmodeID.SinglePlayer){caller.Reply("Single player only.");return;}
            WallBridge.Start(caller.Player);
        }
    }
}



















