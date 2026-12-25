using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
namespace TerraBot.Core.Bosses
{
    public sealed class EyeCommand : ModCommand
    {
        public override string Command => "eye";
        public override CommandType Type => CommandType.Chat;
        public override string Description => "Fight the Eye of Cthulhu here in single player";
        public override void Action(CommandCaller caller, string input, string[] args)
        {
            if (Main.netMode != NetmodeID.SinglePlayer) { caller.Reply("Eye job requires single player."); return; }
            EyeFight.Start(caller.Player);
        }
    }
}

