using System.Collections.Generic;

namespace TerraBot.Core
{
    /// <summary>Seconds for one, on the spot, measured in test games. Written by tools/prices.py.</summary>
    public static class Prices
    {
        public static readonly Dictionary<string, float> Known = new()
        {
            ["Hunt 521 Evil Cavern"] = 58f,
            ["Hunt 1330 Evil Cavern"] = 700f,
            ["Hunt 68 Evil Surface"] = 58f,
            ["Mine 365 Any Cavern"] = 7.4f,
            ["Mine 1105 Any Cavern"] = 7.7f,
            ["Mine 364 Any Cavern"] = 8.1f,
            ["Mine 1104 Any Cavern"] = 7.1f,
        };
    }
}
