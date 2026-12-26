using System;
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
            float target=hp>0.84f?gap:hp>0.68f?Math.Max(750,gap):925;
            if(Tune.Lead>0f && Weapon==ItemID.Dynamite)target=Lead(hp);
            float distance=(p.Center.X-wall.Center.X)*Direction;
            return distance<target?Direction:0;
        }
        int launch, floor; readonly int[] lipTicks=new int[6];
        bool Shaft(int x,int y)
        {
            for(int i=1;i<=90 && y+i<Main.maxTilesY-10;i++)
            {
                if(Grid.Lava(x,y+i))return true;
                if(Grid.Blocks(x,y+i))break;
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
                    for(int d=-1;d<=22;d++)
                    {
                        int a=x+d*Direction;
                        if(!Grid.Solid(a,y))continue;
                        int i=1;
                        const int span=10;
                        for(;i<=span;i++)
                            if(!Shaft(a-i*Direction,y))break;
                        if(i<=span)continue;
                        launch=a; floor=y;
                        BotLog.Write($"Lava lip {launch},{floor}",true);
                        break;
                    }
                }
                if(launch==0)return new Inputs {Dir=Direction,Jump=p.velocity.X==0 && p.releaseJump || p.jump>0};
            }
            float mark=launch*16+8;
            if(Math.Abs(mark-p.Center.X)>5 || Math.Abs(p.velocity.X)>0.4f || p.velocity.Y!=0)
            {
                // A step in the deck on the way there.
                bool step=Math.Abs(mark-p.Center.X)>20 && Math.Abs(p.velocity.X)<0.1f;
                return new Inputs { Dir=Steer.To(p.Center.X,p.velocity.X,mark,stats.Slow), Jump=p.velocity.Y==0?step && p.releaseJump:p.jump>0 };
            }
            for(int i=5;i>0;i--)
            {
                int a=launch-Direction*i;
                if(!Grid.Blocks(a,floor) || lipTicks[i]>200)continue;   // some won't budge, the rest is wide enough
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
        WallFight Current => Player.whoAmI==Main.myPlayer && !Player.dead &&
            Player.GetModPlayer<BotPlayer>() is {Mode:BotMode.Running,Wall:{Dropped:true,Finished:false} f}?f:null;

        public override void PostUpdateRunSpeeds()
        {
            var f=Current;
            if(f==null)return;
            var p=Player;
            var wall=f.Observe(p);
            int dir=f.Move(p,wall);
            foreach(var q in Main.ActiveProjectiles)
                if(q.owner==p.whoAmI && (q.type==ProjectileID.Dynamite || q.type==ProjectileID.Bomb) &&
                   q.timeLeft<145 && Math.Abs(q.Center.X-p.Center.X)<235 && Math.Abs(q.Center.Y-p.Center.Y)<210)
                    dir=f.Direction;
            p.controlLeft=dir<0;
            p.controlRight=dir>0;
            // A dodge onto a house roof can trap the runner beside a live fuse.
            // Keep to the deck until the next column really requires a jump.
            if(f.Weapon==ItemID.Dynamite)
            {
                int x=(int)(p.Center.X/16)+f.Direction;
                int feet=(int)((p.Bottom.Y-1)/16);
                bool blocked=Grid.Solid(x,feet-1) || Grid.Solid(x,feet-2);
                p.controlJump=blocked && (p.jump>0 || p.velocity.Y==0 && p.releaseJump);
                p.controlDown=p.velocity.Y>=0 && Grid.Through((int)(p.Center.X/16),feet+1) && (f.Deck==null || feet+1<f.Deck.DeckAt((int)(p.Center.X/16)));   // off a roof, never through the bridge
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
            float maxGap=wall.life>wall.lifeMax*0.84f?755:955;
            if(f.Weapon==ItemID.Dynamite && (p.velocity.Y< -2 || p.velocity.Y>3))canThrow=false;
            if(Tune.Lead>0f && f.Weapon==ItemID.Dynamite){float lead=WallFight.Lead((float)wall.life/wall.lifeMax);maxGap=lead+Tune.Slack;if(behind<lead-Tune.Slack)canThrow=false;}
            if(fuse && (behind<370 || behind>maxGap || p.velocity.X*f.Direction<0 ||
                !Collision.CanHitLine(p.Center,1,1,p.Center-new Vector2(f.Direction*105,0),1,1)))canThrow=false;
            if(f.Weapon==ItemID.Grenade)
                foreach(var n in Main.ActiveNPCs)
                    if(!n.friendly && n.damage>0 && Vector2.Distance(n.Center,p.Center)<120+n.width/2)
                    {canThrow=false;break;}
            Vector2 aim;
            if(canThrow)
            {
                float rise=fuse?f.Rise:145;
                aim=p.Center+new Vector2(-f.Direction*(fuse?100:320),-rise);
            }
            else
            {
                slot=Pack.BowSlot(p);
                if(slot<0 || Tune.Bow<=0f && f.Weapon==ItemID.Dynamite && Pack.Slot(p,i=>i.type==f.Weapon)>=0 && behind>330 && behind<maxGap+60){p.controlUseItem=false;return true;}   // a bow shot now would cost the next throw
                NPC target=wall;
                foreach(var n in Main.ActiveNPCs)
                    if(n.type==NPCID.WallofFleshEye && Math.Abs(n.Center.X-p.Center.X)<Main.screenWidth/2 &&
                       Math.Abs(n.Center.Y-p.Center.Y)<Main.screenHeight/2 &&
                       Collision.CanHitLine(p.position,p.width,p.height,n.position,n.width,n.height))
                    {target=n;break;}
                float t=Vector2.Distance(p.Center,target.Center)/(p.inventory[slot].shootSpeed+3.5f);
                float fall=Math.Max(0,t-15);
                aim=target.Center+target.velocity*t-new Vector2(0,0.05f*fall*fall);
            }
            if(!Pack.Hold(p,slot)){p.controlUseItem=false;return true;}
            mx=Main.mouseX; my=Main.mouseY; borrowed=true;
            Main.mouseX=(int)(aim.X-Main.screenPosition.X);
            Main.mouseY=(int)(aim.Y-Main.screenPosition.Y);
            p.controlUseItem=p.releaseUseItem || p.HeldItem.autoReuse;
            return true;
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
