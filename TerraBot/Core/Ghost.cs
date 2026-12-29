using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>
    /// A copy of the player's body that can be stepped forward in time without touching the game.
    /// Same order of operations as Player.Update for a player on foot: run, jump, gravity, slopes, steps, collision.
    /// </summary>
    public struct Ghost
    {
        public const int W = 20, H = 42;
        public Vector2 Pos, Vel;
        public int Jump;
        public bool ReleaseJump, StairFall;

        public float MaxRun, AccRun, Accel, Slow, Gravity, MaxFall, JumpSpeed;
        public int JumpHeight;

        public float Bottom => Pos.Y + H;
        public bool Grounded => Vel.Y == 0f;

        public static Ghost From(Player p, in MoveStats s)
        {
            return new Ghost
            {
                Pos = p.position, Vel = p.velocity, Jump = p.jump, ReleaseJump = p.releaseJump,
                MaxRun = s.MaxRun, AccRun = s.AccRun, Accel = s.Accel, Slow = s.Slow,
                Gravity = Player.defaultGravity, MaxFall = 10.01f, JumpSpeed = Player.jumpSpeed, JumpHeight = Player.jumpHeight
            };
        }

        public void RunAndJump(int dir, bool jump)
        {
            if (dir < 0 && Vel.X > -MaxRun) { if (Vel.X > Slow) Vel.X -= Slow; Vel.X -= Accel; }
            else if (dir > 0 && Vel.X < MaxRun) { if (Vel.X < -Slow) Vel.X += Slow; Vel.X += Accel; }
            else if (dir < 0 && Vel.X > -AccRun) { if (Vel.Y == 0f) { if (Vel.X > Slow) Vel.X -= Slow; Vel.X -= Accel * 0.2f; } }
            else if (dir > 0 && Vel.X < AccRun) { if (Vel.Y == 0f) { if (Vel.X < -Slow) Vel.X += Slow; Vel.X += Accel * 0.2f; } }
            else
            {
                float s = Vel.Y == 0f ? Slow : Slow * 0.5f;
                if (Vel.X > s) Vel.X -= s; else if (Vel.X < -s) Vel.X += s; else Vel.X = 0f;
            }

            if (jump)
            {
                if (Jump > 0)
                {
                    if (Vel.Y == 0f) Jump = 0;
                    else { Vel.Y = -JumpSpeed; Jump--; }
                }
                else if (Vel.Y == 0f && ReleaseJump) { Vel.Y = -JumpSpeed; Jump = JumpHeight; }
                ReleaseJump = false;
            }
            else { Jump = 0; ReleaseJump = true; }

            Vel.Y += Gravity;
            if (Vel.Y > MaxFall) Vel.Y = MaxFall;
        }

        /// <summary>One tick against the real tiles. Main thread only: the game's collision code uses shared state.</summary>
        public void Step(int dir, bool jump, bool down = false)
        {
            RunAndJump(dir, jump);
            float ss = 1f, gfx = 0f;
            Vector4 v = Collision.WalkDownSlope(Pos, Vel, W, H, Gravity);
            Pos = new Vector2(v.X, v.Y); Vel = new Vector2(v.Z, v.W);
            if (Vel.Y == Gravity) Collision.StepDown(ref Pos, ref Vel, W, H, ref ss, ref gfx, 1, false);
            if (Vel.Y >= Gravity && !down) Collision.StepUp(ref Pos, ref Vel, W, H, ref ss, ref gfx, 1, false);
            Vel = Collision.TileCollision(Pos, Vel, W, H, down, false, 1);
            if (Collision.up) Jump = 0;
            Pos += Vel;
            if (down) StairFall = true;
            v = Collision.SlopeCollision(Pos, Vel, W, H, Gravity, StairFall);
            if (Collision.stairFall) StairFall = true; else if (!down) StairFall = false;
            Pos = new Vector2(v.X, v.Y); Vel = new Vector2(v.Z, v.W);
        }
    }

    /// <summary>Speeds after gear and buffs, captured from the game each tick.</summary>
    public struct MoveStats
    {
        public float MaxRun, AccRun, Accel, Slow;
        public static MoveStats Default => new MoveStats { MaxRun = 3f, AccRun = 3f, Accel = 0.08f, Slow = 0.2f };
    }

    public static class Steer
    {
        /// <summary>Which way to press so the body stops with its left edge at targetX.</summary>
        public static int To(float x, float vx, float targetX, float slow)
        {
            float dx = targetX - x;
            if (Math.Abs(dx) < 1.5f && Math.Abs(vx) < 0.35f) return 0;
            float stop = vx * vx / (2f * slow) + Math.Abs(vx);
            if (vx * dx > 0f && Math.Abs(dx) <= stop) return Math.Abs(dx) < stop * 0.6f ? -Math.Sign(vx) : 0;
            return Math.Sign(dx);
        }

        public static float ColumnX(int col) => col * 16f + 6f;
    }
}
