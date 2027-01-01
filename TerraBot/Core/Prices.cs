using System.Collections.Generic;

namespace TerraBot.Core
{
    /// <summary>Seconds for one, on the spot, measured in test games. Written by tools/prices.py.</summary>
    public static class Prices
    {
        public static readonly Dictionary<string, float> Known = new()
        {
            ["Hunt 1330 Evil Cavern"] = 700.0f,
            ["Hunt 1330 Evil Surface"] = 149.7f,
            ["Hunt 521 Evil Cavern"] = 48.4f,
            ["Hunt 68 Evil Cavern"] = 500.0f,
            ["Hunt 68 Evil Surface"] = 72.0f,
            ["Mine 11 Any Under"] = 7.6f,
            ["Mine 1104 Any Cavern"] = 3.2f,
            ["Mine 1105 Any Cavern"] = 6.7f,
            ["Mine 3 Any Under"] = 5.0f,
            ["Mine 364 Any Cavern"] = 4.0f,
            ["Mine 365 Any Cavern"] = 5.7f,
            ["Mine 700 Any Under"] = 1.5f,
        };
    }
}
