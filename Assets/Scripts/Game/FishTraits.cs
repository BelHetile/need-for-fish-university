using UnityEngine;

namespace NeedForFish
{
    public enum BiteStyle
    {
        Nibble,
        Lift,
        Drag,
        Jab,
        Grab
    }

    public class FishTraits
    {
        public BiteStyle bite = BiteStyle.Nibble;
        public Vector2 nibbles = new Vector2(2, 4);
        public float nibbleGap = 0.7f;
        public float run = 1f;
        public Vector2 runEvery = new Vector2(1.8f, 4.5f);
        public float sideDeg = 22f;
        public float depth = 0.4f;
        public float shake = 0.3f;
        public float sulk;
        public float surge;
        public float planing;
        public float spook = 0.35f;

        public static FishTraits For(string key) => key switch
        {
            "Roach" => new FishTraits { bite = BiteStyle.Nibble, nibbles = new Vector2(2, 5), nibbleGap = 0.5f, run = 0.6f, runEvery = new Vector2(1.2f, 2.8f), sideDeg = 18f, depth = 0.3f, shake = 0.2f, surge = 0.05f, planing = 0.3f },
            "Rudd" => new FishTraits { bite = BiteStyle.Nibble, nibbles = new Vector2(1, 3), nibbleGap = 0.45f, run = 0.6f, runEvery = new Vector2(1.0f, 2.5f), sideDeg = 20f, depth = 0.2f, shake = 0.2f, surge = 0.08f },
            "Crucian" => new FishTraits { bite = BiteStyle.Lift, nibbles = new Vector2(2, 4), nibbleGap = 0.9f, run = 0.5f, runEvery = new Vector2(1.5f, 3.5f), sideDeg = 25f, depth = 0.35f, shake = 0.1f, planing = 0.5f },
            "Bream" => new FishTraits { bite = BiteStyle.Lift, nibbles = new Vector2(1, 3), nibbleGap = 1.1f, run = 0.45f, runEvery = new Vector2(2.5f, 5f), sideDeg = 30f, depth = 0.6f, shake = 0.05f, planing = 1f, spook = 0.6f },
            "Tench" => new FishTraits { bite = BiteStyle.Lift, nibbles = new Vector2(3, 6), nibbleGap = 1.0f, run = 0.8f, runEvery = new Vector2(2f, 4f), sideDeg = 35f, depth = 0.7f, shake = 0.15f, sulk = 0.12f },
            "Carp" => new FishTraits { bite = BiteStyle.Drag, nibbles = new Vector2(2, 5), nibbleGap = 0.9f, run = 1.6f, runEvery = new Vector2(3f, 6f), sideDeg = 40f, depth = 0.7f, shake = 0.15f, sulk = 0.08f, surge = 0.25f, spook = 0.6f },
            "GrassCarp" => new FishTraits { bite = BiteStyle.Drag, nibbles = new Vector2(1, 3), nibbleGap = 1.2f, run = 1.8f, runEvery = new Vector2(3f, 6.5f), sideDeg = 45f, depth = 0.5f, shake = 0.1f, surge = 0.3f },
            "SilverCarp" => new FishTraits { bite = BiteStyle.Lift, nibbles = new Vector2(1, 2), nibbleGap = 0.8f, run = 1.5f, runEvery = new Vector2(2f, 4.5f), sideDeg = 35f, depth = 0.3f, shake = 0.1f, surge = 0.35f },
            "Perch" => new FishTraits { bite = BiteStyle.Jab, nibbles = new Vector2(1, 2), nibbleGap = 0.35f, run = 0.7f, runEvery = new Vector2(0.9f, 2.2f), sideDeg = 25f, depth = 0.4f, shake = 0.6f, surge = 0.15f },
            "Zander" => new FishTraits { bite = BiteStyle.Jab, nibbles = new Vector2(1, 3), nibbleGap = 0.6f, run = 1.0f, runEvery = new Vector2(1.5f, 3.5f), sideDeg = 22f, depth = 0.8f, shake = 0.8f, sulk = 0.05f, spook = 0.5f },
            "Pike" => new FishTraits { bite = BiteStyle.Grab, nibbles = new Vector2(0, 0), nibbleGap = 0.3f, run = 1.3f, runEvery = new Vector2(1.2f, 3f), sideDeg = 30f, depth = 0.35f, shake = 1f, surge = 0.3f },
            "Catfish" => new FishTraits { bite = BiteStyle.Grab, nibbles = new Vector2(0, 1), nibbleGap = 0.6f, run = 1.4f, runEvery = new Vector2(4f, 8f), sideDeg = 15f, depth = 1.0f, shake = 0.5f, sulk = 0.25f, surge = 0.1f },
            _ => new FishTraits()
        };
    }
}
