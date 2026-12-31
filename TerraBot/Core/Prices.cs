using System.Collections.Generic;

namespace TerraBot.Core
{
    /// <summary>Seconds for one, on the spot, measured in test games. Written by tools/prices.py.</summary>
    public static class Prices
    {
        public static readonly Dictionary<string, float> Known = new()
        {
            ["Hunt 1330 Evil Cavern"] = 700.0f,
            ["Hunt 1330 Evil Surface"] = 133.1f,
            ["Hunt 521 Evil Cavern"] = 52.1f,
            ["Hunt 68 Evil Cavern"] = 500.0f,
            ["Hunt 68 Evil Surface"] = 93.1f,
            ["Mine 11 Any Under"] = 1.2f,
            ["Mine 1104 Any Cavern"] = 3.3f,
            ["Mine 1105 Any Cavern"] = 7.9f,
            ["Mine 3 Any Under"] = 1.7f,
            ["Mine 364 Any Cavern"] = 3.1f,
            ["Mine 365 Any Cavern"] = 7.1f,
            ["Mine 700 Any Under"] = 1.5f,
        };
    }
}
