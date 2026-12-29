using Terraria;
using Terraria.ModLoader;
using TerraBot.Core;

namespace TerraBot.UI
{
    public class BotCommand : ModCommand
    {
        public override string Command => "bot";
        public override CommandType Type => CommandType.Chat;
        public override string Usage => "/bot east | west | cross | home | deep | gear | loot | goto <dx> <dy> | stop";
        public override string Description => "Tells TerraBot where to go";

        public override void Action(CommandCaller caller, string input, string[] args)
        {
            var bot = caller.Player.GetModPlayer<BotPlayer>();
            switch (args.Length > 0 ? args[0].ToLowerInvariant() : "")
            {
                case "east": Trips.East(); break;
                case "west": Trips.West(); break;
                case "cross": Trips.Cross(); break;
                case "home": Trips.Home(); break;
                case "deep": Trips.Caverns(); break;
                case "loot": Trips.Loot(); break;
                case "gear": Trips.GearUp(); break;
                case "goto":
                    if (args.Length < 3 || !int.TryParse(args[1], out int dx) || !int.TryParse(args[2], out int dy))
                    {
                        caller.Reply("/bot goto <tiles right> <tiles down>, e.g. /bot goto -50 20");
                        return;
                    }
                    Spot here = Runner.Where(caller.Player);
                    Trips.To(here.X + dx, here.Y + dy);
                    break;
                case "stop": bot.Stop(); break;
                default: caller.Reply(Usage); return;
            }
        }
    }
}
