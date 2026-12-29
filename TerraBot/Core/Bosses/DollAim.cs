using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core.Bosses
{
    // Hunt's cursor only. Keep the shared Fighter's dodges and leave item
    // checks alone while returning to Hell, collecting the drop or fighting.
    public sealed class DollAim : ModPlayer
    {
        HellRun owner;
        uint last;
        int mx,my;
        bool borrowed;
        public void Patrol(HellRun job)
        {
            owner=job;
            last=Main.GameUpdateCount;
        }
        public override bool PreItemCheck()
        {
            var p=Player;
            if(owner==null || p.whoAmI!=Main.myPlayer || p.dead || Main.GameUpdateCount-last>30 ||
                p.itemAnimation>0 || p.reuseDelay>0)return true;
            var bot=p.GetModPlayer<BotPlayer>();
            if(bot.Mode!=BotMode.Running || bot.Job!=owner || bot.Gear!=null || bot.Wall!=null ||
                !owner.Doing.StartsWith("hunting") || HellRun.HasDoll(p))return true;
            int bow=Pack.BowSlot(p);
            if(bow<0 || Pack.Slot(p,i=>i.ammo==AmmoID.Arrow)<0)return true;   // an empty bow only keeps the pickaxe out of its hands
            float best=float.MaxValue;
            NPC target=null;
            foreach(var n in Main.ActiveNPCs)
            {
                if(n.friendly || n.damage<=0 || n.dontTakeDamage || n.CountsAsACritter || n.townNPC)continue;
                var d=n.Center-p.Center;
                if(Math.Abs(d.X)>Main.screenWidth/2 || Math.Abs(d.Y)>Main.screenHeight/2)continue;
                bool carrier=n.type==NPCID.VoodooDemon;
                float range=carrier?850:n.type==NPCID.Demon || n.type==NPCID.FireImp?435:255;
                float dist=d.Length()-n.width*0.5f;
                if(!carrier && owner.Glazing && dist>110)continue;   // finish the window first
                if(dist>range || !Collision.CanHitLine(p.position,p.width,p.height,n.position,n.width,n.height))continue;
                if(carrier && !HellRun.Shoot(n))continue;
                float score=dist-(carrier?900:0);
                if(score<best){best=score;target=n;}
            }
            if(target==null)
            {
                if(p.HeldItem.useAmmo==AmmoID.Arrow && !owner.Glazing)p.controlUseItem=false;
                return true;
            }
            if(!Pack.Hold(p,bow))return true;
            var aim=target.Center;
            for(int k=0;k<3;k++)
            {
                float t=Vector2.Distance(aim,p.Center)/(p.HeldItem.shootSpeed+3.25f);
                float fall=Math.Max(0,t-15);
                aim=target.Center+target.velocity*Math.Min(t,24)-new Vector2(0,0.05f*fall*fall);
            }
            borrowed=true; mx=Main.mouseX; my=Main.mouseY;
            Main.mouseX=(int)(aim.X-Main.screenPosition.X);
            Main.mouseY=(int)(aim.Y-Main.screenPosition.Y);
            p.controlUseItem=p.HeldItem.autoReuse || p.releaseUseItem;
            return true;
        }
        public override void PostItemCheck()
        {
            if(!borrowed)return;
            Main.mouseX=mx;Main.mouseY=my;borrowed=false;
        }
    }
}
