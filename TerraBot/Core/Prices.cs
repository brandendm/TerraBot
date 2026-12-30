using System.Collections.Generic;

namespace TerraBot.Core
{
    /// <summary>Seconds for one, on the spot, measured in test games. Written by tools/prices.py.</summary>
    public static class Prices
    {
        public static readonly Dictionary<string, float> Known = new()
        {
            ["Hunt 1330 Evil Cavern"] = 700.0f,
            ["Hunt 1330 Evil Surface"] = 182.1f,
            ["Hunt 521 Evil Cavern"] = 61.9f,
            ["Hunt 68 Evil Cavern"] = 500f,
            ["Hunt 68 Evil Surface"] = 75.0f,
            ["Mine 11 Any Under"] = 12.5f,
            ["Mine 1104 Any Cavern"] = 4.0f,
            ["Mine 1105 Any Cavern"] = 8.2f,
            ["Mine 364 Any Cavern"] = 6.5f,
            ["Mine 365 Any Cavern"] = 7.2f,
        };
    }
}
