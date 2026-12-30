using System.Collections.Generic;

namespace TerraBot.Core
{
    /// <summary>Seconds for one, on the spot, measured in test games. Written by tools/prices.py.</summary>
    public static class Prices
    {
        public static readonly Dictionary<string, float> Known = new()
        {
            ["Hunt 1330 Evil Cavern"] = 700.0f,
            ["Hunt 1330 Evil Surface"] = 205.1f,
            ["Hunt 521 Evil Cavern"] = 56.2f,
            ["Hunt 68 Evil Cavern"] = 500.0f,
            ["Hunt 68 Evil Surface"] = 98.6f,
            ["Mine 11 Any Under"] = 6.1f,
            ["Mine 1104 Any Cavern"] = 4.0f,
            ["Mine 1105 Any Cavern"] = 6.2f,
            ["Mine 3 Any Under"] = 1.2f,
            ["Mine 364 Any Cavern"] = 4.3f,
            ["Mine 365 Any Cavern"] = 8.0f,
            ["Mine 700 Any Under"] = 2.8f,
        };
    }
}
