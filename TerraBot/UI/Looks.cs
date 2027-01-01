using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TerraBot.Core;

namespace TerraBot.UI
{
    /// <summary>
    /// The crowd in real clothes. The game's own painter draws twenty characters in nine poses once, onto one sheet; after that everybody on the screen is a single picture from it, as cheap as a block.
    /// </summary>
    [Autoload(Side = ModSide.Client)]
    public class Looks : ModSystem
    {
        public const int Kinds = 20, Poses = 9, W = 72, H = 72; static RenderTarget2D sheet; static string made = ""; static bool broken;
        public static bool Ready => !broken && sheet is { IsDisposed: false, IsContentLost: false } && made == Key;
        static string Key => $"{Moves.Gear},{Moves.Monsters}";
        public override void Load() => On_Main.CheckMonoliths += Paint;
        public override void Unload() { var s = sheet; var t = stars; sheet = stars = null; if (s != null) Main.QueueMainThreadAction(s.Dispose); if (t != null) Main.QueueMainThreadAction(t.Dispose); made = ""; }
        static readonly int[] Rows = { 0, 5, 6, 8, 10, 12, 14, 16, 18 };
        public static Rectangle Cell(int kind, int pose) => new(pose * W, kind * H, W, H);
        public static int Pose(Sim s) => Math.Abs(s.vy) > .5f || s.Hooked ? 1 : Math.Abs(s.vx) < .5f ? 0 : 2 + (int)(Math.Abs(s.x) / 14f) % 7;

        // ---- the cast of a film: the same, for those few ----
        static RenderTarget2D stars; static string starring = ""; public static bool Stars => !broken && stars is { IsDisposed: false, IsContentLost: false } && starring == Cinema.Key;
        static void Stage()
        {
            if (!Cinema.On || broken || Main.gameMenu || Stars) return; var d = Main.graphics.GraphicsDevice; var was = d.GetRenderTargets(); bool begun = false; var cast = Cinema.Cast; var screen = Main.screenPosition;
            try
            {
                stars?.Dispose(); stars = new RenderTarget2D(d, Poses * W, Math.Max(1, cast.Length) * H, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents); d.SetRenderTarget(stars); d.Clear(Color.Transparent); Main.gameMenu = true; Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone); begun = true;
                for (int k = 0; k < cast.Length; k++) for (int q = 0; q < Poses; q++) Pose(cast[k], screen + new Vector2(q * W + 26, k * H + 22), q); Main.spriteBatch.End(); begun = false; starring = Cinema.Key;
            }
            catch (Exception e) { broken = true; ModContent.GetInstance<TerraBot>().Logger.Warn("the cast could not be drawn", e); }
            finally { Main.gameMenu = false; if (begun) try { Main.spriteBatch.End(); } catch (Exception) { } d.SetRenderTargets(was); }
        }
        public static void Star(int k, int pose, int dir, Vector2 at) => Main.spriteBatch.Draw(stars, at + new Vector2(dir < 0 ? 20 - W + 26 : -26, -22), Cell(k, Math.Min(pose, Poses - 1)), Color.White, 0f, Vector2.Zero, 1f, dir < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        static void Pose(Player p, Vector2 at, int q) { p.position = at; p.velocity = Vector2.Zero; p.PlayerFrame(); p.direction = 1; p.legFrame = p.bodyFrame = new Rectangle(0, Rows[q] * 56, 40, 56); p.headFrame = p.hairFrame = new Rectangle(0, 0, 40, 56); Main.PlayerRenderer.DrawPlayer(Main.Camera, p, p.position, 0f, Vector2.Zero); }
        static Player Dress(int k)
        {
            var r = new Random(k * 77 + 5); var p = new Player { name = "", direction = 1, gravDir = 1f, hair = r.Next(0, 51), Male = k % 2 == 0, skinVariant = k % 2 == 0 ? r.Next(0, 4) : r.Next(4, 8) }; Color c = Main.hslToRgb(k * .618f % 1f, .75f, .6f);
            p.hairColor = Main.hslToRgb((k * .618f + .4f) % 1f, .7f, .5f); p.shirtColor = c; p.underShirtColor = Color.Lerp(c, Color.White, .4f); p.pantsColor = Main.hslToRgb(k * .618f % 1f, .5f, .35f); p.shoeColor = new Color(90, 60, 40); p.skinColor = Color.Lerp(new Color(255, 205, 170), new Color(120, 75, 50), (float)r.NextDouble()); p.eyeColor = new Color(60, 90, 140);
            var g = Moves.Gears[Moves.Gear]; for (int i = 0; i < g.Worn.Length; i++) p.armor[3 + i].SetDefaults(g.Worn[i]); if (Moves.Monsters && k % 2 == 1) { p.armor[0].SetDefaults(ItemID.MoltenHelmet); p.armor[1].SetDefaults(ItemID.MoltenBreastplate); p.armor[2].SetDefaults(ItemID.MoltenGreaves); }
            return p;
        }
        /// <summary>People to paint for <see cref="PhonePack"/>, one row each, and the finished sheet.</summary>
        public static Player[] Order; public static RenderTarget2D Ordered;
        static void Serve()
        {
            if (Order == null || Ordered != null || Main.gameMenu) return; var d = Main.graphics.GraphicsDevice; var was = d.GetRenderTargets(); bool begun = false; var screen = Main.screenPosition; RenderTarget2D r = null;
            try
            {
                r = new RenderTarget2D(d, Poses * W, Order.Length * H, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents); d.SetRenderTarget(r); d.Clear(Color.Transparent); Main.gameMenu = true; Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone); begun = true;
                for (int k = 0; k < Order.Length; k++) for (int q = 0; q < Poses; q++) Pose(Order[k], screen + new Vector2(q * W + 26, k * H + 22), q); Main.spriteBatch.End(); begun = false; Ordered = r;
            }
            catch (Exception e) { Order = null; r?.Dispose(); ModContent.GetInstance<TerraBot>().Logger.Warn("people for the phone", e); }
            finally { Main.gameMenu = false; if (begun) try { Main.spriteBatch.End(); } catch (Exception) { } d.SetRenderTargets(was); }
        }
        static void Paint(On_Main.orig_CheckMonoliths orig)
        {
            orig(); Stage(); Serve(); if (!Crowd.On || broken || Main.gameMenu || Ready) return; var d = Main.graphics.GraphicsDevice; var was = d.GetRenderTargets(); bool begun = false; var screen = Main.screenPosition;
            try
            {
                if (sheet == null || sheet.IsDisposed || sheet.IsContentLost) { sheet?.Dispose(); sheet = new RenderTarget2D(d, Poses * W, Kinds * H, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents); }
                d.SetRenderTarget(sheet); d.Clear(Color.Transparent); Main.gameMenu = true;   // in the menu everything is fully lit
                Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone); begun = true;
                for (int k = 0; k < Kinds; k++)
                {
                    var p = Dress(k); for (int q = 0; q < Poses; q++)
                    {
                        p.position = screen + new Vector2(q * W + 26, k * H + 22); p.velocity = Vector2.Zero; p.PlayerFrame(); p.direction = 1; p.legFrame = p.bodyFrame = new Rectangle(0, Rows[q] * 56, 40, 56); p.headFrame = p.hairFrame = new Rectangle(0, 0, 40, 56);
                        Main.PlayerRenderer.DrawPlayer(Main.Camera, p, p.position, 0f, Vector2.Zero);
                    }
                }
                Main.spriteBatch.End(); begun = false; d.SetRenderTarget(null); var look = new Color[W * H]; sheet.GetData(0, Cell(0, 0), look, 0, look.Length); int full = 0; foreach (var c in look) if (c.A > 100) full++; broken = full < 150; made = Key; BotLog.Write($"the crowd's clothes: {full} points in the first picture{(broken ? ", too few: plain figures instead" : "")}", true);
            }
            catch (Exception e) { broken = true; ModContent.GetInstance<TerraBot>().Logger.Warn("the crowd's clothes could not be drawn", e); }
            finally { Main.gameMenu = false; if (begun) try { Main.spriteBatch.End(); } catch (Exception) { } d.SetRenderTargets(was); }
        }
        public static void Draw(int kind, Sim s, Vector2 at, Color c) => Main.spriteBatch.Draw(sheet, at + new Vector2(s.Face < 0 ? 20 - W + 26 : -26, -22), Cell(kind, Pose(s)), c, 0f, Vector2.Zero, 1f, s.Face < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }
}
