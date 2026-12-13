#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CharacterAuras.Build
{
    /// <summary>What one particle looks like. Square / Streak are flat see-through billboards (the Ember look); the rest are
    /// little solid meshes drawn with Heroes/HeroPart (shaded, alpha = glow), so they tumble and catch the light.</summary>
    public enum Look { Square, Streak, Cube, Chip, Bar, Gem, Bubble, Leaf, Petal, Heart, Star }

    /// <summary>Alpha over a billboard's life (solid meshes vanish by shrinking instead).</summary>
    public enum Fade { Fade, Soft, Twinkle, Flicker }

    /// <summary>Size over life.</summary>
    public enum Grow { Shrink, Puff, Pop, Pulse, Hold }

    /// <summary>One particle system of an aura. Positions are in the runner's space: +Z the way it runs, +Y its head, the block
    /// about -0.5..0.5, hair up to ~0.9. Gravity is world gravity (negative = rises, like Ember's flames).</summary>
    public class Layer
    {
        public Look look = Look.Square;
        public string colors = "FFFFFF";              // hex palette, one picked per particle
        public float alpha = 1f;                       // billboards: opacity. Solid meshes: glow (0 shaded .. 1 fully lit)
        public Vector2 life = new Vector2(0.5f, 0.9f), size = new Vector2(0.06f, 0.12f), speed = new Vector2(0.1f, 0.4f);
        public float perSecond, perUnit;               // emission over time (also the shop) / per unit run
        public float gravity;
        public bool local;                             // stays with the character (halos, orbits) instead of trailing behind
        public Vector3 at = Vector3.zero, box = new Vector3(0.8f, 0.8f, 0.8f);
        public float radius;                           // > 0: a sphere shell of this radius instead of the box
        public Vector3 drift;                          // constant velocity, runner axes (-Z = blown backward)
        public float orbit, noise, noiseFreq = 1f;
        public float spin;                             // deg / s, random +-; meshes tumble on all axes
        public bool upright;                           // no start rotation (pixels, data bits)
        public Fade fade = Fade.Fade;
        public Grow grow = Grow.Shrink;
        public float stretch = 0.06f, length = 1f;     // Streak only
        public int max = 40;
        public float burstEvery; public int burstMin = 2, burstMax = 4; public float burstChance = 1f;
        public string name;
    }

    public class AuraDef
    {
        public string id, idea;
        public Layer[] layers;
        public AuraDef(string id, string idea, params Layer[] layers) { this.id = id; this.idea = idea; this.layers = layers; }
    }

    /// <summary>
    /// Tools > Characters > Auras > Build All Auras. Gives every shop character (not the totem, not the totem-hair skins, and not the
    /// ones that already had their own - Ember, Comet, Crown, Scrappy, Gold, Lava, Ice, Galaxy) particles of its own, picked from what
    /// it is: Grump fumes steam, Squish blows bubbles, Kasa sheds leaves, Lovely floats hearts, Green Screen rains code...
    /// Output: Assets/Characters/Auras/Generated/Aura_&lt;skin id&gt;.prefab (+ shared meshes and two materials), set as the skin's
    /// attachedParticles. Re-runnable, GUIDs kept. The character builders ask Find(id) so a character rebuild keeps its aura.
    /// Rates are scaled by rarity: commons get a light touch, legendaries the most.
    /// </summary>
    public static class CharacterAuraBuilder
    {
        public const string Root = "Assets/Characters/Auras";
        public const string Gen = Root + "/Generated";
        const string MeshDir = Gen + "/Meshes";

        /// <summary>perUnit in the table is x this in the prefab: Ember lays 7 a unit, so the table's 1-2 come out near its density.</summary>
        const float RunDensity = 3f;
        const float SolidSize = 1.3f;

        static Vector2 V(float a, float b) => new Vector2(a, b);
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        // ================================================================== the table

        public static List<AuraDef> All => new List<AuraDef>
        {
            // ---------------------------------------------------------------- heroes
            new AuraDef("hero_boxley", "cardboard chips and packing peanuts shaken loose",
                new Layer { name = "Chips", look = Look.Chip, colors = "CF9150,E0A860,EBCB96,8A5A2E", alpha = 0f, life = V(0.5f, 0.9f), size = V(0.08f, 0.13f),
                            speed = V(0.4f, 1f), perUnit = 1.5f, perSecond = 1.5f, gravity = 0.9f, at = P(0, -0.3f, -0.4f), box = P(0.7f, 0.2f, 0.3f), spin = 360, grow = Grow.Pop, max = 30 },
                new Layer { name = "Peanuts", colors = "FFF6E6,FFFFFF", alpha = 0.9f, life = V(0.4f, 0.7f), size = V(0.04f, 0.07f), speed = V(0.3f, 0.8f),
                            perUnit = 0.8f, gravity = 0.5f, at = P(0, -0.2f, -0.4f), box = P(0.7f, 0.4f, 0.3f), max = 20 }),

            new AuraDef("hero_grin", "dust kicked up behind the feet",
                new Layer { name = "Dust", colors = "D8D8E0,FFFFFF,A8A8B4", alpha = 0.55f, life = V(0.35f, 0.6f), size = V(0.1f, 0.18f), speed = V(0.2f, 0.5f),
                            perUnit = 1.5f, perSecond = 2f, gravity = -0.05f, at = P(0, -0.42f, -0.35f), box = P(0.8f, 0.1f, 0.3f), spin = 90, grow = Grow.Puff, max = 30 }),

            new AuraDef("hero_grump", "angry steam huffing out of the beanie",
                new Layer { name = "Steam", colors = "FFFFFF,FFD6E2,FF9BB8", alpha = 0.8f, life = V(0.45f, 0.8f), size = V(0.07f, 0.13f), speed = V(0.3f, 0.7f),
                            perSecond = 5f, perUnit = 0.6f, gravity = -0.45f, noise = 0.3f, at = P(0, 0.62f, 0), box = P(0.55f, 0.05f, 0.45f), grow = Grow.Puff,
                            burstEvery = 0.8f, burstMin = 3, burstMax = 5, burstChance = 0.8f, max = 40 }),

            new AuraDef("hero_squish", "soap bubbles squeezed out of the sponge",
                new Layer { name = "Bubbles", look = Look.Bubble, colors = "C9F4FF,8FE3FF,FFFFFF,FFF59A", alpha = 0.35f, life = V(0.7f, 1.2f), size = V(0.06f, 0.14f),
                            speed = V(0.15f, 0.4f), perSecond = 3f, perUnit = 1.6f, gravity = -0.12f, noise = 0.4f, noiseFreq = 1.2f, box = P(0.9f, 0.9f, 0.9f),
                            spin = 60, grow = Grow.Pop, max = 35 }),

            new AuraDef("hero_dozer", "rust flakes and the odd spark from the old joints",
                new Layer { name = "Rust", look = Look.Chip, colors = "B5652A,8A4A22,EDB42C,5E3420", alpha = 0f, life = V(0.5f, 0.9f), size = V(0.06f, 0.11f),
                            speed = V(0.3f, 0.8f), perUnit = 1.5f, perSecond = 1.5f, gravity = 0.8f, at = P(0, -0.1f, -0.4f), box = P(0.8f, 0.6f, 0.2f), spin = 400, grow = Grow.Pop, max = 30 },
                new Layer { name = "Sparks", look = Look.Streak, colors = "FFFFFF,FFE08A,FFB040", life = V(0.15f, 0.3f), size = V(0.03f, 0.05f), speed = V(2f, 3.5f),
                            gravity = 1.4f, radius = 0.4f, at = P(0, -0.3f, -0.3f), stretch = 0.07f, burstEvery = 0.7f, burstMin = 2, burstMax = 4, burstChance = 0.55f, max = 20 }),

            new AuraDef("hero_tubey", "TV static pixels flickering off the screen",
                new Layer { name = "Static", colors = "FFFFFF,2ED3C0,FF3FB4,FFE23A,8C8C9A", life = V(0.25f, 0.5f), size = V(0.05f, 0.09f), speed = V(0f, 0.1f),
                            perSecond = 8f, perUnit = 1.8f, box = P(1.15f, 1.15f, 1.15f), upright = true, fade = Fade.Flicker, grow = Grow.Hold, max = 45 }),

            new AuraDef("hero_cotton", "candy sprinkles popping out of the puffs",
                new Layer { name = "Sprinkles", look = Look.Bar, colors = "FF8FC7,7FD4FF,FFFFFF,FFE68A,B98CFF", alpha = 0.15f, life = V(0.6f, 1f), size = V(0.1f, 0.15f),
                            speed = V(0.8f, 1.5f), perUnit = 1.6f, perSecond = 3f, gravity = 0.9f, at = P(0, 0.7f, 0), box = P(0.8f, 0.2f, 0.5f), spin = 500, grow = Grow.Pop, max = 35 }),

            new AuraDef("hero_funk", "disco-ball glints round the afro, confetti behind",
                new Layer { name = "Glints", look = Look.Star, colors = "FFC83A,FFE9A0,FF4FD8,3FE0FF,FFFFFF", alpha = 0.7f, life = V(0.4f, 0.7f), size = V(0.1f, 0.18f),
                            perSecond = 10f, local = true, radius = 0.9f, at = P(0, 0.95f, 0), orbit = 2.5f, spin = 150, grow = Grow.Pulse, max = 25 },
                new Layer { name = "Confetti", look = Look.Chip, colors = "7A2BE2,FFC83A,FF4FD8,3FE0FF", alpha = 0.25f, life = V(0.7f, 1.1f), size = V(0.06f, 0.09f),
                            speed = V(0.2f, 0.5f), perUnit = 1.2f, perSecond = 2f, gravity = 0.35f, noise = 0.5f, at = P(0, 0.7f, -0.2f), box = P(0.9f, 0.3f, 0.5f),
                            spin = 500, grow = Grow.Pop, max = 30 }),

            new AuraDef("hero_kasa", "leaves blown off the straw hat",
                new Layer { name = "Leaves", look = Look.Leaf, colors = "5CFF4A,3FBF3A,2F8F5F,C8E86A,D9B45A", alpha = 0.05f, life = V(0.9f, 1.5f), size = V(0.1f, 0.16f),
                            speed = V(0.2f, 0.5f), perUnit = 1.4f, perSecond = 2.5f, gravity = 0.22f, noise = 0.7f, noiseFreq = 0.8f, at = P(0, 0.6f, 0), box = P(1f, 0.1f, 1f),
                            spin = 220, grow = Grow.Pop, max = 35 }),

            new AuraDef("hero_nyx", "neon wisps and a few night stars",
                new Layer { name = "Wisps", colors = "FF4FA3,FF9BD0,B07BFF,5A2BE2", life = V(0.6f, 1.1f), size = V(0.05f, 0.1f), speed = V(0.1f, 0.3f),
                            perUnit = 2.2f, perSecond = 5f, gravity = -0.1f, noise = 0.8f, noiseFreq = 1.6f, box = P(0.9f, 0.9f, 0.9f), spin = 120, fade = Fade.Twinkle, max = 45 },
                new Layer { name = "Stars", look = Look.Star, colors = "FFFFFF,FFD6F0", alpha = 0.8f, life = V(0.4f, 0.6f), size = V(0.07f, 0.12f),
                            perSecond = 3f, local = true, radius = 0.85f, at = P(0, 0.3f, 0), grow = Grow.Pulse, max = 8 }),

            new AuraDef("hero_sparta", "crimson crest feathers streaming back, battle dust underfoot",
                new Layer { name = "Feathers", look = Look.Petal, colors = "D0223E,A8102A,FF5A5A,E0A24A", alpha = 0.1f, life = V(0.6f, 1f), size = V(0.1f, 0.16f),
                            speed = V(0.2f, 0.5f), perUnit = 1.6f, perSecond = 2.5f, gravity = 0.2f, noise = 0.5f, at = P(0, 0.8f, -0.2f), box = P(0.12f, 0.25f, 0.6f),
                            spin = 200, grow = Grow.Pop, max = 30 },
                new Layer { name = "Dust", colors = "B8A08A,8A7A6A,D8C8B0", alpha = 0.5f, life = V(0.35f, 0.6f), size = V(0.1f, 0.2f), speed = V(0.2f, 0.5f),
                            perUnit = 1.2f, gravity = -0.05f, at = P(0, -0.45f, -0.3f), box = P(0.8f, 0.05f, 0.3f), grow = Grow.Puff, max = 25 }),

            new AuraDef("hero_jade", "jade beads bouncing off the locs, green sparkle",
                new Layer { name = "Beads", look = Look.Gem, colors = "6CFF2A,2FBF6A,D8FF9A,FFD84A", alpha = 0.45f, life = V(0.5f, 0.9f), size = V(0.07f, 0.11f),
                            speed = V(0.8f, 1.4f), perUnit = 1.3f, perSecond = 2.5f, gravity = 1f, at = P(0, 0.4f, -0.45f), box = P(0.6f, 0.4f, 0.15f), spin = 400, grow = Grow.Pop, max = 30 },
                new Layer { name = "Sparkle", colors = "FFFFFF,D8FF9A", life = V(0.3f, 0.6f), size = V(0.03f, 0.06f), speed = V(0.05f, 0.2f),
                            perSecond = 5f, perUnit = 0.8f, box = P(1f, 1f, 1f), fade = Fade.Twinkle, max = 25 }),

            new AuraDef("hero_ash", "slow grey ash drifting up, a few orange cinders",
                new Layer { name = "Ash", look = Look.Chip, colors = "E8E4DE,B0ADA8,8A8784,F4F0E8", alpha = 0f, life = V(1f, 1.6f), size = V(0.06f, 0.1f),
                            speed = V(0.1f, 0.3f), perUnit = 1.4f, perSecond = 3f, gravity = -0.12f, noise = 0.5f, noiseFreq = 0.6f, at = P(0, 0.5f, 0), box = P(0.9f, 0.3f, 0.9f),
                            spin = 120, grow = Grow.Pop, max = 40 },
                new Layer { name = "Cinders", colors = "F28A1A,FFD27A,FF5A1A", life = V(0.5f, 0.9f), size = V(0.03f, 0.06f), perSecond = 2.5f, perUnit = 0.7f,
                            gravity = -0.3f, noise = 0.3f, fade = Fade.Twinkle, max = 20 }),

            new AuraDef("hero_raijin", "lightning crackling round the gold box",
                new Layer { name = "Crackle", look = Look.Streak, colors = "FFFFFF,FFF6C0,FFD040,FF6A9A", life = V(0.08f, 0.18f), size = V(0.03f, 0.05f), speed = V(2.5f, 4.5f),
                            perUnit = 0.6f, local = true, radius = 0.55f, stretch = 0.06f, length = 1.5f, burstEvery = 0.3f, burstMin = 3, burstMax = 6, burstChance = 0.75f, max = 40 },
                new Layer { name = "Static", colors = "FFE070,FFFFFF", life = V(0.3f, 0.6f), size = V(0.03f, 0.06f), perSecond = 12f, local = true, radius = 0.85f,
                            orbit = 4f, fade = Fade.Flicker, max = 20 }),

            new AuraDef("hero_baron", "monocle glints and a little champagne fizz",
                new Layer { name = "Glints", look = Look.Star, colors = "FFFFFF,FFE9A0,BFE6FF,FFC83A", alpha = 0.8f, life = V(0.35f, 0.6f), size = V(0.1f, 0.17f),
                            perSecond = 8f, local = true, radius = 0.8f, at = P(0, 0.15f, 0.1f), spin = 120, grow = Grow.Pulse, max = 10 },
                new Layer { name = "Fizz", colors = "FFE9A0,FFFFFF,BFE6FF", life = V(0.6f, 1f), size = V(0.03f, 0.055f), speed = V(0.05f, 0.2f),
                            perSecond = 4f, perUnit = 1.3f, gravity = -0.35f, noise = 0.25f, max = 30 }),

            new AuraDef("hero_koi", "koi scales fluttering like petals, water droplets",
                new Layer { name = "Scales", look = Look.Petal, colors = "F8951E,FFFFFF,E8453A,FFC6A0", alpha = 0.12f, life = V(0.9f, 1.4f), size = V(0.09f, 0.14f),
                            speed = V(0.2f, 0.5f), perUnit = 1.5f, perSecond = 3f, gravity = 0.15f, noise = 0.7f, noiseFreq = 0.9f, at = P(0, 0.5f, -0.2f), box = P(0.9f, 0.4f, 0.6f),
                            spin = 240, grow = Grow.Pop, max = 40 },
                new Layer { name = "Droplets", look = Look.Bubble, colors = "9FEFFF,E0FFFF,5FC8FF", alpha = 0.4f, life = V(0.45f, 0.75f), size = V(0.04f, 0.07f),
                            speed = V(1f, 1.6f), perUnit = 1f, perSecond = 2f, gravity = 1.1f, at = P(0, -0.35f, -0.3f), box = P(0.7f, 0.1f, 0.3f), grow = Grow.Pop, max = 25 }),

            new AuraDef("hero_volt", "charge orbiting the locs, pink zaps",
                new Layer { name = "Charge", colors = "FF3FA0,FFF59A,B05BFF,FFFFFF", life = V(0.4f, 0.8f), size = V(0.04f, 0.08f), perSecond = 14f, local = true,
                            radius = 0.85f, at = P(0, 0.2f, 0), orbit = 5f, noise = 0.3f, fade = Fade.Twinkle, max = 30 },
                new Layer { name = "Zaps", look = Look.Streak, colors = "FFF59A,FF3FA0,FFFFFF", life = V(0.1f, 0.2f), size = V(0.03f, 0.05f), speed = V(2.5f, 4f),
                            perUnit = 0.8f, radius = 0.5f, stretch = 0.07f, length = 1.4f, burstEvery = 0.45f, burstMin = 2, burstMax = 4, burstChance = 0.7f, max = 25 }),

            // ---------------------------------------------------------------- imported characters
            new AuraDef("moocow", "grass kicked up by the hooves, meadow petals",
                new Layer { name = "Grass", look = Look.Leaf, colors = "6BCB3A,9BE05A,3E9A2E", alpha = 0f, life = V(0.5f, 0.85f), size = V(0.07f, 0.11f),
                            speed = V(1f, 1.6f), perUnit = 1.8f, perSecond = 2f, gravity = 1.1f, at = P(0, -0.45f, -0.3f), box = P(0.8f, 0.05f, 0.3f), spin = 500, grow = Grow.Pop, max = 35 },
                new Layer { name = "Petals", look = Look.Petal, colors = "FFFFFF,FFF2B0,F2A7C3", alpha = 0.2f, life = V(0.9f, 1.4f), size = V(0.07f, 0.11f),
                            speed = V(0.2f, 0.4f), perUnit = 0.8f, perSecond = 2.5f, gravity = 0.15f, noise = 0.6f, box = P(1f, 1f, 1f), spin = 200, grow = Grow.Pop, max = 25 }),

            new AuraDef("lovely", "hearts floating up, pink sparkle",
                new Layer { name = "Hearts", look = Look.Heart, colors = "FF4F8B,FF8FB8,FFFFFF,C07BFF", alpha = 0.45f, life = V(0.8f, 1.3f), size = V(0.1f, 0.17f),
                            speed = V(0.1f, 0.3f), perSecond = 4f, perUnit = 1.4f, gravity = -0.18f, noise = 0.35f, noiseFreq = 0.8f, at = P(0, 0.2f, 0), box = P(0.9f, 0.9f, 0.9f),
                            spin = 40, grow = Grow.Pop, max = 30 },
                new Layer { name = "Sparkle", colors = "FFD6E6,FFFFFF,FF8FB8", life = V(0.4f, 0.7f), size = V(0.03f, 0.06f), perSecond = 5f, perUnit = 0.8f,
                            box = P(1f, 1f, 1f), fade = Fade.Twinkle, max = 25 }),

            new AuraDef("curly", "sunset sparks swirling round the locs, wind streaks",
                new Layer { name = "Swirl", colors = "FF5A2E,FFB35A,FFE6C8,FF2E6A", life = V(0.6f, 1f), size = V(0.04f, 0.08f), perSecond = 10f, local = true,
                            radius = 0.95f, at = P(0, 0.55f, 0), orbit = 3.5f, noise = 0.2f, gravity = -0.1f, fade = Fade.Twinkle, max = 30 },
                new Layer { name = "Wind", look = Look.Streak, colors = "FFFFFF,FFE6C8", alpha = 0.55f, life = V(0.2f, 0.35f), size = V(0.025f, 0.04f), speed = V(0f, 0.1f),
                            drift = P(0, 0, -4f), perUnit = 0.8f, perSecond = 4f, at = P(0, 0.6f, -0.4f), box = P(1.1f, 0.6f, 0.2f), stretch = 0.05f, length = 0.8f, max = 20 }),

            new AuraDef("dreadeye", "cold blue flames off the locks (Ember's fire, frozen)",
                new Layer { name = "ColdFlame", colors = "2EE6FF,9AF6FF,FFFFFF,2E7BFF", life = V(0.45f, 0.9f), size = V(0.06f, 0.13f), speed = V(0.3f, 0.9f),
                            perUnit = 3f, perSecond = 4f, gravity = -0.25f, max = 70 },
                new Layer { name = "Sparks", colors = "FFFFFF,B8F8FF", life = V(0.3f, 0.5f), size = V(0.03f, 0.05f), perSecond = 3f, perUnit = 0.6f, fade = Fade.Flicker, max = 15 }),

            new AuraDef("computerguy", "binary ones and zeros left in the air",
                new Layer { name = "Zeros", colors = "4FC3FF,E6F8FF,1A6FD0", life = V(0.4f, 0.8f), size = V(0.05f, 0.08f), speed = V(0f, 0.05f), perUnit = 1.6f, perSecond = 4f,
                            at = P(0, 0.1f, -0.3f), box = P(1f, 1f, 0.3f), upright = true, fade = Fade.Flicker, grow = Grow.Hold, max = 35 },
                new Layer { name = "Ones", look = Look.Bar, colors = "4FC3FF,E6F8FF", alpha = 0.7f, life = V(0.4f, 0.8f), size = V(0.1f, 0.14f), speed = V(0f, 0.05f),
                            perUnit = 0.9f, perSecond = 2f, at = P(0, 0.1f, -0.3f), box = P(1f, 1f, 0.3f), upright = true, grow = Grow.Hold, max = 20 }),

            new AuraDef("greenscreen", "green code raining off the screen",
                new Layer { name = "Rain", look = Look.Streak, colors = "4CFF7A,B8FFC8,1E9A3A", alpha = 0.9f, life = V(0.35f, 0.6f), size = V(0.035f, 0.05f), speed = V(0f, 0f),
                            perUnit = 1.6f, perSecond = 9f, gravity = 0.9f, at = P(0, 0.9f, -0.1f), box = P(1.2f, 0.1f, 1f), stretch = 0.09f, length = 1.2f, max = 45 },
                new Layer { name = "Glyphs", colors = "4CFF7A,B8FFC8", life = V(0.3f, 0.6f), size = V(0.04f, 0.07f), perSecond = 4f, perUnit = 0.8f, box = P(1f, 1f, 1f),
                            upright = true, fade = Fade.Flicker, max = 20 }),

            new AuraDef("neonbyte", "synthwave speed lines, neon grid pops at the feet",
                new Layer { name = "Lines", look = Look.Streak, colors = "FF4FD8,3FE6FF,FFE6FA,9A5BFF", alpha = 0.9f, life = V(0.18f, 0.32f), size = V(0.03f, 0.05f), speed = V(0f, 0.1f),
                            drift = P(0, 0, -6f), perUnit = 1.3f, perSecond = 10f, at = P(0, 0.05f, -0.35f), box = P(1.1f, 1.1f, 0.2f), stretch = 0.05f, max = 35 },
                new Layer { name = "Grid", colors = "FF4FD8,3FE6FF", life = V(0.3f, 0.55f), size = V(0.05f, 0.09f), perUnit = 1.2f, perSecond = 3f, at = P(0, -0.45f, -0.3f),
                            box = P(1f, 0.05f, 0.4f), upright = true, fade = Fade.Twinkle, grow = Grow.Pop, max = 25 }),

            new AuraDef("toby", "welding sparks spraying off, a puff of smoke",
                new Layer { name = "Sparks", look = Look.Streak, colors = "FFFFFF,FFD27A,FF9A1F", life = V(0.25f, 0.5f), size = V(0.025f, 0.045f), speed = V(1.8f, 3.5f),
                            perUnit = 0.9f, gravity = 1.6f, radius = 0.3f, at = P(0, -0.35f, -0.4f), burstEvery = 0.3f, burstMin = 2, burstMax = 5, burstChance = 0.8f, max = 45 },
                new Layer { name = "Smoke", colors = "7A7A80,5A5A60,9A9AA0", alpha = 0.35f, life = V(0.5f, 0.9f), size = V(0.1f, 0.18f), perUnit = 0.7f, perSecond = 2f,
                            gravity = -0.2f, at = P(0, -0.3f, -0.4f), box = P(0.6f, 0.1f, 0.2f), grow = Grow.Puff, max = 20 }),

            new AuraDef("nova", "hologram lines rising, target glints",
                new Layer { name = "Holo", look = Look.Streak, colors = "29E3FF,E6FCFF,6A7BFF", alpha = 0.85f, life = V(0.35f, 0.6f), size = V(0.03f, 0.045f), speed = V(0f, 0f),
                            perUnit = 1.6f, perSecond = 8f, gravity = -0.6f, at = P(0, -0.45f, 0), box = P(1.1f, 0.05f, 1.1f), stretch = 0.1f, length = 1.2f, max = 40 },
                new Layer { name = "Target", look = Look.Star, colors = "29E3FF,FFFFFF", alpha = 0.8f, life = V(0.3f, 0.5f), size = V(0.09f, 0.14f), perSecond = 3f,
                            local = true, radius = 0.85f, at = P(0, 0.3f, 0), upright = true, grow = Grow.Pulse, max = 8 }),

            // ---------------------------------------------------------------- soul cubes (lighter)
            new AuraDef("soul_pip", "little warm hearts (big heart, small hat)",
                new Layer { name = "Hearts", look = Look.Heart, colors = "FF6A4A,FF9E4D,FFD0B0", alpha = 0.35f, life = V(0.7f, 1.1f), size = V(0.07f, 0.11f),
                            perSecond = 2f, perUnit = 1f, gravity = -0.15f, noise = 0.3f, spin = 40, grow = Grow.Pop, max = 15 }),
            new AuraDef("soul_momo", "soft pink purr-sparkles",
                new Layer { name = "Sparkle", colors = "FF9EB3,FFFFFF,FFD6E0", life = V(0.5f, 0.9f), size = V(0.04f, 0.07f), perSecond = 4f, perUnit = 1.2f,
                            gravity = -0.05f, noise = 0.4f, fade = Fade.Twinkle, max = 25 }),
            new AuraDef("soul_nori", "sleepy dream bubbles",
                new Layer { name = "Dreams", look = Look.Bubble, colors = "C8D0FF,9EA8FF,FFFFFF", alpha = 0.3f, life = V(1f, 1.6f), size = V(0.05f, 0.1f),
                            perSecond = 1.5f, perUnit = 0.8f, gravity = -0.08f, noise = 0.35f, noiseFreq = 0.7f, at = P(0, 0.55f, 0), box = P(0.5f, 0.1f, 0.5f), grow = Grow.Pop, max = 15 }),
            new AuraDef("soul_cubert", "knightly gold glints",
                new Layer { name = "Glints", look = Look.Star, colors = "FFD15C,FFFFFF,F26650", alpha = 0.7f, life = V(0.35f, 0.6f), size = V(0.08f, 0.13f), perSecond = 6f,
                            local = true, radius = 0.8f, grow = Grow.Pulse, max = 10 }),
            new AuraDef("soul_zuri", "pink and teal glitter",
                new Layer { name = "Glitter", look = Look.Gem, colors = "F573C7,4DCCC2,FFFFFF", alpha = 0.5f, life = V(0.5f, 0.9f), size = V(0.05f, 0.08f), speed = V(0.5f, 1f),
                            perUnit = 1.5f, perSecond = 2.5f, gravity = 0.6f, spin = 500, grow = Grow.Pop, max = 25 }),
            new AuraDef("soul_fuzzo", "fur fluff floating off",
                new Layer { name = "Fluff", colors = "FF8C4D,FFC8A0,FFE6D0", alpha = 0.7f, life = V(0.6f, 1f), size = V(0.06f, 0.1f), perUnit = 1.4f, perSecond = 2f,
                            gravity = 0.02f, noise = 0.5f, fade = Fade.Soft, grow = Grow.Puff, max = 25 }),
            new AuraDef("soul_bolt", "loose nuts and bolts rattling off",
                new Layer { name = "Bolts", look = Look.Cube, colors = "B3BDC7,8A939C,B3733F", alpha = 0f, life = V(0.5f, 0.9f), size = V(0.05f, 0.08f), speed = V(0.6f, 1.2f),
                            perUnit = 1.2f, perSecond = 1.5f, gravity = 1f, at = P(0, -0.2f, -0.4f), spin = 500, grow = Grow.Pop, max = 20 }),
            new AuraDef("soul_gloop", "nervous slime drips",
                new Layer { name = "Drips", look = Look.Bubble, colors = "9ED952,7BC23A,C8F08A", alpha = 0.2f, life = V(0.5f, 0.9f), size = V(0.05f, 0.09f), speed = V(0f, 0.2f),
                            perUnit = 1.5f, perSecond = 2f, gravity = 0.9f, at = P(0, -0.1f, -0.3f), box = P(0.9f, 0.6f, 0.3f), grow = Grow.Pop, max = 20 }),
            new AuraDef("soul_parcel", "airmail confetti",
                new Layer { name = "Confetti", look = Look.Chip, colors = "D94A3A,FFFFFF,3A6AD9,D9A766", alpha = 0.05f, life = V(0.6f, 1f), size = V(0.06f, 0.1f), speed = V(0.5f, 1f),
                            perUnit = 1.3f, perSecond = 2f, gravity = 0.7f, noise = 0.3f, at = P(0, 0.2f, -0.3f), spin = 450, grow = Grow.Pop, max = 25 }),
            new AuraDef("soul_heech", "hot fumes (zero chill)",
                new Layer { name = "Fumes", colors = "ED6B45,FFB070,6A3A2A", alpha = 0.75f, life = V(0.4f, 0.7f), size = V(0.06f, 0.11f), speed = V(0.2f, 0.5f),
                            perSecond = 4f, perUnit = 0.8f, gravity = -0.4f, noise = 0.3f, at = P(0, 0.6f, 0), box = P(0.5f, 0.05f, 0.4f), grow = Grow.Puff,
                            burstEvery = 0.9f, burstMin = 2, burstMax = 4, max = 25 }),

            // ---------------------------------------------------------------- F1 racers (F1Racers/Editor/F1RacerBuilder, model scaled 0.94-1.29, positions below already scaled):
            // rear wing tips ~(+-0.48, 0.75, -0.95), exhaust ~(0, -0.05, -0.62), floor rear ~(0, -0.48, -0.6). Every car trails
            // wingtip vortices; each has its own exhaust / floor effect.
            new AuraDef("f1_blaze", "exhaust flames and titanium skid-block sparks off the floor, wingtip vortices",
                new Layer { name = "Exhaust", colors = "FF4A1A,FFB020,FFF3C4,E3122C", life = V(0.25f, 0.45f), size = V(0.07f, 0.13f), speed = V(0.2f, 0.6f),
                            drift = P(0, 0, -1.5f), perUnit = 2.2f, perSecond = 6f, gravity = -0.2f, at = P(0, -0.05f, -0.65f), box = P(0.12f, 0.08f, 0.05f), grow = Grow.Puff, max = 45 },
                new Layer { name = "Skid", look = Look.Streak, colors = "FFFFFF,FFE08A,FFB040", life = V(0.2f, 0.4f), size = V(0.025f, 0.04f), speed = V(1.8f, 3.2f),
                            perUnit = 0.8f, gravity = 1.8f, radius = 0.25f, at = P(0, -0.48f, -0.6f), burstEvery = 0.35f, burstMin = 2, burstMax = 5, burstChance = 0.7f, max = 40 },
                new Layer { name = "VortexL", look = Look.Streak, colors = "FFFFFF,FFE0D0", alpha = 0.6f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(-0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 },
                new Layer { name = "VortexR", look = Look.Streak, colors = "FFFFFF,FFE0D0", alpha = 0.6f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 }),

            new AuraDef("f1_nitro", "blue nitrous flame and cyan speed lines, wingtip vortices",
                new Layer { name = "Nitrous", colors = "2CE6FF,9AF6FF,FFFFFF,1458FF", life = V(0.2f, 0.4f), size = V(0.06f, 0.12f), speed = V(0.3f, 0.8f),
                            drift = P(0, 0, -2.5f), perUnit = 2.4f, perSecond = 6f, gravity = -0.1f, at = P(0, -0.05f, -0.65f), box = P(0.1f, 0.06f, 0.05f), grow = Grow.Puff, max = 45 },
                new Layer { name = "Lines", look = Look.Streak, colors = "2CE6FF,E6FCFF,FFE21A", alpha = 0.85f, life = V(0.15f, 0.28f), size = V(0.025f, 0.04f), speed = V(0f, 0.1f),
                            drift = P(0, 0, -6f), perUnit = 1.1f, perSecond = 6f, at = P(0, 0.1f, -0.6f), box = P(0.9f, 0.7f, 0.2f), stretch = 0.05f, max = 30 },
                new Layer { name = "VortexL", look = Look.Streak, colors = "E6FCFF,2CE6FF", alpha = 0.7f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(-0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 },
                new Layer { name = "VortexR", look = Look.Streak, colors = "E6FCFF,2CE6FF", alpha = 0.7f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 }),

            new AuraDef("f1_viper", "toxic green exhaust puffs, magenta venom sparks, wingtip vortices",
                new Layer { name = "Toxic", colors = "6FE01E,B8FF6A,3E9A12", alpha = 0.7f, life = V(0.35f, 0.6f), size = V(0.08f, 0.14f), speed = V(0.2f, 0.5f),
                            drift = P(0, 0, -1.2f), perUnit = 1.6f, perSecond = 4f, gravity = -0.15f, noise = 0.3f, at = P(0, -0.05f, -0.65f), box = P(0.14f, 0.08f, 0.05f),
                            fade = Fade.Soft, grow = Grow.Puff, max = 35 },
                new Layer { name = "Venom", look = Look.Gem, colors = "FF2BD6,FF8AEB,FFFFFF", alpha = 0.6f, life = V(0.35f, 0.6f), size = V(0.04f, 0.07f), speed = V(0.6f, 1.2f),
                            perUnit = 0.9f, perSecond = 2f, gravity = 0.8f, at = P(0, -0.3f, -0.62f), box = P(0.7f, 0.1f, 0.1f), spin = 500, grow = Grow.Pop, max = 20 },
                new Layer { name = "VortexL", look = Look.Streak, colors = "F2FFD6,FF8AEB", alpha = 0.7f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(-0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 },
                new Layer { name = "VortexR", look = Look.Streak, colors = "F2FFD6,FF8AEB", alpha = 0.7f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 }),

            new AuraDef("f1_sunset", "golden-hour heat shimmer and purple star glints, wingtip vortices",
                new Layer { name = "Heat", colors = "FF7A1A,FFB35A,FF2E88,FFF0D6", life = V(0.3f, 0.55f), size = V(0.06f, 0.11f), speed = V(0.2f, 0.5f),
                            drift = P(0, 0, -1.5f), perUnit = 2f, perSecond = 5f, gravity = -0.25f, at = P(0, -0.05f, -0.65f), box = P(0.14f, 0.08f, 0.05f),
                            fade = Fade.Twinkle, grow = Grow.Puff, max = 40 },
                new Layer { name = "Stars", look = Look.Star, colors = "8B2CFF,C69BFF,FFFFFF,FFB35A", alpha = 0.7f, life = V(0.4f, 0.7f), size = V(0.07f, 0.11f), speed = V(0.2f, 0.5f),
                            perUnit = 0.8f, perSecond = 2f, gravity = -0.1f, at = P(0, 0.3f, -0.7f), box = P(0.8f, 0.5f, 0.2f), spin = 120, grow = Grow.Pop, max = 18 },
                new Layer { name = "VortexL", look = Look.Streak, colors = "FFF0D6,FF2E88", alpha = 0.7f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(-0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 },
                new Layer { name = "VortexR", look = Look.Streak, colors = "FFF0D6,FF2E88", alpha = 0.7f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 }),

            // ---------------------------------------------------------------- Lively one-eyed characters (Lively/Editor/LivelyBuilder, model scaled 0.94-1.29, positions below already scaled):
            // body round the block, tops ~0.6-0.9 (Frizz's afro / Peeka's periscope / Orbit's antenna ~1.1); Peeka's propeller (0, -0.1, -0.6);
            // Orbit's jetpack nozzles (+-0.18, -0.42, -0.47). Light touches - the character is the show.
            new AuraDef("lv_shroom", "glowing spores puffing off the cap, a few drifting up",
                new Layer { name = "Spores", colors = "6FFFE9,B8FFF5,FFFFFF,A3F7B5", alpha = 0.85f, life = V(0.8f, 1.4f), size = V(0.035f, 0.06f), speed = V(0.05f, 0.2f),
                            drift = P(0, 0, -0.6f), perUnit = 0.9f, perSecond = 4f, gravity = -0.12f, noise = 0.35f, at = P(0, 0.2f, 0), radius = 0.55f,
                            fade = Fade.Twinkle, grow = Grow.Pulse, max = 30 }),
            new AuraDef("lv_peeka", "bubbles churned off the propeller",
                new Layer { name = "Bubbles", look = Look.Bubble, colors = "E6FCFF,7FF0FF,FFFFFF", alpha = 0.75f, life = V(0.5f, 0.9f), size = V(0.05f, 0.1f), speed = V(0.1f, 0.4f),
                            drift = P(0, 0, -1.2f), perUnit = 1.4f, perSecond = 5f, gravity = -0.35f, noise = 0.25f, at = P(0, -0.12f, -0.77f), box = P(0.3f, 0.3f, 0.05f),
                            grow = Grow.Pop, max = 30 }),
            new AuraDef("lv_glim", "deep-sea glow motes flickering round the lure, a little plankton trail",
                new Layer { name = "Lure", colors = "FFF06A,FFFFFF,FFE14D", alpha = 0.9f, life = V(0.4f, 0.7f), size = V(0.03f, 0.05f), speed = V(0.02f, 0.1f),
                            perSecond = 6f, local = true, at = P(0, 0.97f, 0.9f), radius = 0.1f, fade = Fade.Flicker, grow = Grow.Pulse, max = 10 },
                new Layer { name = "Plankton", colors = "B9A2FF,7FF0FF,FF4FA3", alpha = 0.7f, life = V(0.6f, 1f), size = V(0.025f, 0.045f), speed = V(0.05f, 0.2f),
                            drift = P(0, 0, -0.8f), perUnit = 0.8f, perSecond = 2f, gravity = -0.05f, noise = 0.4f, at = P(0, 0.1f, -0.3f), box = P(0.9f, 0.8f, 0.3f),
                            fade = Fade.Twinkle, max = 24 }),
            new AuraDef("lv_inky", "little ink puffs off the tentacles, sparkly bubbles",
                new Layer { name = "Ink", colors = "4B1FA8,7B3FFF,2B6BFF", alpha = 0.55f, life = V(0.5f, 0.9f), size = V(0.08f, 0.15f), speed = V(0.05f, 0.2f),
                            drift = P(0, 0, -0.8f), perUnit = 1.1f, at = P(0, -0.35f, -0.4f), box = P(0.9f, 0.15f, 0.3f), fade = Fade.Soft, grow = Grow.Puff, max = 25 },
                new Layer { name = "Bubbles", look = Look.Bubble, colors = "FFE6FF,C49BFF,FFFFFF", alpha = 0.7f, life = V(0.6f, 1f), size = V(0.04f, 0.08f), speed = V(0.1f, 0.3f),
                            drift = P(0, 0, -0.6f), perUnit = 0.6f, perSecond = 2.5f, gravity = -0.3f, noise = 0.2f, at = P(0, 0.2f, 0), radius = 0.5f, grow = Grow.Pop, max = 18 }),
            new AuraDef("lv_knut", "snowflakes swirling round the horns, gold glints",
                new Layer { name = "Snow", look = Look.Star, colors = "FFFFFF,DDF2FF,BFE3FF", alpha = 0.85f, life = V(0.7f, 1.2f), size = V(0.04f, 0.07f), speed = V(0.05f, 0.2f),
                            drift = P(0, 0, -0.8f), perUnit = 0.9f, perSecond = 3f, gravity = 0.15f, noise = 0.4f, at = P(0, 0.6f, 0), box = P(1.3f, 0.4f, 0.8f), spin = 90, max = 28 },
                new Layer { name = "Glints", look = Look.Gem, colors = "FFC83A,FFF1D0", alpha = 0.6f, life = V(0.25f, 0.45f), size = V(0.03f, 0.05f), speed = V(0.1f, 0.3f),
                            perSecond = 2f, perUnit = 0.3f, at = P(0, 0.3f, 0), radius = 0.5f, fade = Fade.Twinkle, grow = Grow.Pop, max = 8 }),
            new AuraDef("lv_mopsy", "fluff tufts and frosty sparkle shaken out of the fringe",
                new Layer { name = "Fluff", colors = "5FF2D2,B8FFF0,2EC6FF,FFFFFF", alpha = 0.8f, life = V(0.6f, 1f), size = V(0.05f, 0.09f), speed = V(0.1f, 0.3f),
                            drift = P(0, 0, -0.9f), perUnit = 1f, perSecond = 2f, gravity = 0.05f, noise = 0.5f, at = P(0, 0.3f, -0.2f), radius = 0.55f,
                            spin = 120, fade = Fade.Soft, grow = Grow.Puff, max = 25 },
                new Layer { name = "Hearts", look = Look.Heart, colors = "FF3FA4,FFB3D9", alpha = 0.7f, life = V(0.6f, 0.9f), size = V(0.05f, 0.08f), speed = V(0.05f, 0.15f),
                            perSecond = 0.8f, gravity = -0.2f, at = P(0, 0.75f, 0), radius = 0.3f, grow = Grow.Pop, max = 4 }),
            new AuraDef("lv_frizz", "cotton-candy puffs and sugar sparkle bouncing off the afro",
                new Layer { name = "Candy", colors = "FF9AD5,8FD8FF,C9A2FF,FFFFFF", alpha = 0.8f, life = V(0.6f, 1f), size = V(0.06f, 0.11f), speed = V(0.1f, 0.3f),
                            drift = P(0, 0, -0.9f), perUnit = 1.1f, perSecond = 3f, gravity = 0.1f, noise = 0.3f, at = P(0, 0.8f, 0), box = P(1f, 0.3f, 0.8f),
                            fade = Fade.Soft, grow = Grow.Puff, max = 28 },
                new Layer { name = "Sugar", look = Look.Star, colors = "FFFFFF,FFE14D,FF3FA4", alpha = 0.8f, life = V(0.3f, 0.55f), size = V(0.035f, 0.06f), speed = V(0.2f, 0.5f),
                            perSecond = 3f, perUnit = 0.5f, at = P(0, 0.8f, 0), radius = 0.6f, spin = 200, fade = Fade.Twinkle, grow = Grow.Pop, max = 14 }),
            new AuraDef("lv_orbit", "twin jetpack flames and a trail of tiny stars",
                new Layer { name = "JetL", colors = "FF7A1A,FFB020,FFF3C4,3BA0FF", life = V(0.15f, 0.3f), size = V(0.05f, 0.1f), speed = V(0.3f, 0.7f),
                            drift = P(0, -0.6f, -1.2f), perUnit = 1.4f, perSecond = 8f, at = P(-0.21f, -0.53f, -0.55f), box = P(0.05f, 0.03f, 0.05f), grow = Grow.Puff, max = 25 },
                new Layer { name = "JetR", colors = "FF7A1A,FFB020,FFF3C4,3BA0FF", life = V(0.15f, 0.3f), size = V(0.05f, 0.1f), speed = V(0.3f, 0.7f),
                            drift = P(0, -0.6f, -1.2f), perUnit = 1.4f, perSecond = 8f, at = P(0.21f, -0.53f, -0.55f), box = P(0.05f, 0.03f, 0.05f), grow = Grow.Puff, max = 25 },
                new Layer { name = "Stars", look = Look.Star, colors = "FFFFFF,67E8F9,FFE14D", alpha = 0.8f, life = V(0.5f, 0.9f), size = V(0.04f, 0.07f), speed = V(0.05f, 0.2f),
                            drift = P(0, 0, -0.7f), perUnit = 0.6f, perSecond = 2f, at = P(0, 0.2f, -0.3f), box = P(1f, 1f, 0.3f), spin = 90, fade = Fade.Twinkle, grow = Grow.Pop, max = 16 }),

            // ---------------------------------------------------------------- Pals (12-07): light signatures, the painted trail does the rest
            new AuraDef("pal_bloop", "little bubbles popping off the jelly",
                new Layer { name = "Bubbles", look = Look.Bubble, colors = "BFF4FF,FFFFFF,6FE6FF", alpha = 0.5f, life = V(0.5f, 0.9f), size = V(0.04f, 0.08f), speed = V(0.05f, 0.2f), gravity = -0.2f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.5f, perSecond = 2f, grow = Grow.Pop, max = 14 }),
            new AuraDef("pal_chirp", "tiny feathers fluttering off",
                new Layer { name = "Feathers", look = Look.Leaf, colors = "FFE45C,FFF6C8,FFB300", alpha = 0.9f, life = V(0.6f, 1f), size = V(0.05f, 0.08f), speed = V(0.05f, 0.2f), gravity = 0.15f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.4f, perSecond = 1.5f, spin = 200, noise = 0.6f, grow = Grow.Hold, max = 12 }),
            new AuraDef("pal_pebble", "snowflakes swirling behind",
                new Layer { name = "Snow", look = Look.Star, colors = "FFFFFF,DFF4FF,BFE6FF", alpha = 0.9f, life = V(0.6f, 1.1f), size = V(0.04f, 0.07f), speed = V(0.05f, 0.2f), gravity = 0.1f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.7f, perSecond = 3f, spin = 120, noise = 0.5f, fade = Fade.Twinkle, grow = Grow.Hold, max = 20 }),
            new AuraDef("pal_thunder", "electric sparks crackling round the hammer, gold glints",
                new Layer { name = "Sparks", look = Look.Streak, colors = "7CF7FF,FFFFFF,BFF8FF", alpha = 1f, life = V(0.08f, 0.16f), size = V(0.025f, 0.04f), speed = V(1.5f, 3f), perSecond = 14f, perUnit = 0.6f, local = true, at = P(-0.75f, 0.4f, 0), radius = 0.3f, stretch = 0.04f, fade = Fade.Flicker, max = 24 },
                new Layer { name = "Glints", look = Look.Star, colors = "FFD84A,FFFFFF", alpha = 0.9f, life = V(0.4f, 0.7f), size = V(0.05f, 0.08f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.4f, perSecond = 1.5f, fade = Fade.Twinkle, grow = Grow.Pop, max = 10 }),
            new AuraDef("pal_boo", "ghostly wisps rising and fading",
                new Layer { name = "Wisps", colors = "E8E0FF,C9BCFF,FFFFFF", alpha = 0.45f, life = V(0.6f, 1.1f), size = V(0.08f, 0.16f), speed = V(0.05f, 0.15f), gravity = -0.25f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.6f, perSecond = 3f, fade = Fade.Soft, grow = Grow.Puff, max = 20 }),
            new AuraDef("pal_wobble", "jelly bubbles wobbling off",
                new Layer { name = "Jelly", look = Look.Bubble, colors = "FF9AB5,FFE4EC,FF3B6B", alpha = 0.6f, life = V(0.5f, 0.9f), size = V(0.05f, 0.1f), speed = V(0.1f, 0.3f), gravity = 0.4f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.5f, perSecond = 2f, grow = Grow.Pulse, max = 14 }),
            new AuraDef("pal_sprinkles", "sprinkles tumbling off the frosting",
                new Layer { name = "Sprinkles", look = Look.Bar, colors = "FFFFFF,FFD21F,2FD3FF,7CFF4F,6E5CFF,FF8A1F", alpha = 0.6f, life = V(0.5f, 0.9f), size = V(0.03f, 0.05f), speed = V(0.2f, 0.5f), gravity = 0.8f, at = P(0, 0.5f, -0.2f), box = P(0.8f, 0.1f, 0.6f), perUnit = 1f, perSecond = 3f, spin = 300, grow = Grow.Hold, max = 24 }),
            new AuraDef("pal_jack", "candle embers drifting up out of the pumpkin",
                new Layer { name = "Embers", colors = "FFD21F,FF8A1F,FFF06A", alpha = 0.9f, life = V(0.4f, 0.8f), size = V(0.03f, 0.06f), speed = V(0.1f, 0.3f), gravity = -0.5f, at = P(0, 0.45f, -0.1f), box = P(0.6f, 0.1f, 0.6f), drift = P(0, 0, -0.6f), perUnit = 0.6f, perSecond = 4f, fade = Fade.Flicker, max = 20 }),
            new AuraDef("pal_fang", "violet night sparkles",
                new Layer { name = "Night", look = Look.Star, colors = "B34DFF,8CFF4A,FFFFFF", alpha = 0.8f, life = V(0.4f, 0.8f), size = V(0.04f, 0.07f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.6f, perSecond = 2.5f, fade = Fade.Twinkle, grow = Grow.Pop, max = 16 }),
            new AuraDef("pal_punchy", "hearts popping with every jab",
                new Layer { name = "Hearts", look = Look.Heart, colors = "FF4F9E,5CE8FF,FFFFFF", alpha = 0.9f, life = V(0.5f, 0.8f), size = V(0.06f, 0.1f), speed = V(0.1f, 0.3f), gravity = -0.3f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.5f, perSecond = 2f, spin = 60, grow = Grow.Pop, max = 14 }),
            new AuraDef("pal_splash", "sea spray off the tail",
                new Layer { name = "Spray", look = Look.Bubble, colors = "BFEAFF,FFFFFF,6CC4FF", alpha = 0.55f, life = V(0.3f, 0.6f), size = V(0.03f, 0.06f), speed = V(0.4f, 0.9f), gravity = 1.2f, at = P(0, 0.1f, -0.75f), box = P(0.4f, 0.2f, 0.1f), perUnit = 0.8f, perSecond = 3f, grow = Grow.Shrink, max = 20 }),
            new AuraDef("pal_ribbit", "pond leaves and a bubble or two",
                new Layer { name = "Leaves", look = Look.Leaf, colors = "6BE04A,2E9A22,CFFF8A", alpha = 0.9f, life = V(0.6f, 1f), size = V(0.05f, 0.08f), speed = V(0.05f, 0.2f), gravity = 0.15f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.4f, perSecond = 1.5f, spin = 180, noise = 0.5f, grow = Grow.Hold, max = 12 }),
            new AuraDef("pal_kit", "autumn leaves whirling off the tail",
                new Layer { name = "Leaves", look = Look.Leaf, colors = "FF8A2E,FFC04A,D9481A", alpha = 0.9f, life = V(0.6f, 1.1f), size = V(0.05f, 0.09f), speed = V(0.05f, 0.25f), gravity = 0.2f, at = P(0, 0.1f, -0.7f), box = P(0.5f, 0.4f, 0.2f), drift = P(0, 0.05f, -0.9f), perUnit = 0.5f, perSecond = 2f, spin = 220, noise = 0.6f, grow = Grow.Hold, max = 14 }),
            new AuraDef("pal_buzz", "pollen twinkling round the wings",
                new Layer { name = "Pollen", colors = "FFE14D,FFF6C8,FFC300", alpha = 0.9f, life = V(0.5f, 0.9f), size = V(0.02f, 0.04f), speed = V(0.05f, 0.15f), perSecond = 6f, local = true, radius = 0.8f, fade = Fade.Twinkle, grow = Grow.Pulse, max = 16 }),
            new AuraDef("pal_drako", "smoke puffs and embers",
                new Layer { name = "Smoke", colors = "DDE6EA,FFFFFF,B8C4CC", alpha = 0.35f, life = V(0.5f, 0.9f), size = V(0.08f, 0.15f), speed = V(0.05f, 0.15f), gravity = -0.2f, at = P(0, 0.2f, 0.55f), box = P(0.2f, 0.1f, 0.05f), drift = P(0, 0.2f, -0.9f), perUnit = 0f, perSecond = 0f, burstEvery = 2.2f, burstMin = 3, burstMax = 5, fade = Fade.Soft, grow = Grow.Puff, max = 12 },
                new Layer { name = "Embers", colors = "FF6A1A,FFB347,FFE680", alpha = 0.9f, life = V(0.3f, 0.6f), size = V(0.03f, 0.05f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.5f, perSecond = 2f, fade = Fade.Flicker, max = 14 }),
            new AuraDef("pal_bamboo", "bamboo leaves drifting",
                new Layer { name = "Leaves", look = Look.Leaf, colors = "8AE85A,2FA82A,CFFF9A", alpha = 0.9f, life = V(0.7f, 1.1f), size = V(0.06f, 0.09f), speed = V(0.05f, 0.2f), gravity = 0.15f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.4f, perSecond = 1.5f, spin = 160, noise = 0.5f, grow = Grow.Hold, max = 12 }),
            new AuraDef("pal_mochi", "sakura petals",
                new Layer { name = "Petals", look = Look.Petal, colors = "FFB3D1,FFFFFF,FF8AB8", alpha = 0.95f, life = V(0.7f, 1.1f), size = V(0.05f, 0.08f), speed = V(0.05f, 0.2f), gravity = 0.1f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.5f, perSecond = 2f, spin = 180, noise = 0.5f, grow = Grow.Hold, max = 16 }),
            new AuraDef("pal_beep", "data bits blinking off",
                new Layer { name = "Bits", look = Look.Cube, colors = "9FF6FF,1E7BFF,FFFFFF", alpha = 0.9f, life = V(0.4f, 0.7f), size = V(0.03f, 0.05f), speed = V(0.1f, 0.3f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.8f, perSecond = 3f, upright = true, fade = Fade.Flicker, grow = Grow.Hold, max = 20 }),
            new AuraDef("pal_hammer", "storm sparks crackling off the head, rune glints",
                new Layer { name = "Sparks", look = Look.Streak, colors = "8FF6FF,FFFFFF,BFF8FF", alpha = 1f, life = V(0.08f, 0.16f), size = V(0.025f, 0.04f), speed = V(1.5f, 3f), perSecond = 12f, perUnit = 0.5f, local = true, radius = 0.55f, stretch = 0.04f, fade = Fade.Flicker, max = 22 },
                new Layer { name = "Glints", look = Look.Star, colors = "8FF6FF,FFFFFF", alpha = 0.9f, life = V(0.4f, 0.7f), size = V(0.05f, 0.08f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.4f, perSecond = 1.5f, fade = Fade.Twinkle, grow = Grow.Pop, max = 10 }),
            new AuraDef("pal_waddle", "snowflakes and ice glints",
                new Layer { name = "Snow", look = Look.Star, colors = "FFFFFF,DFF4FF,BFE6FF", alpha = 0.9f, life = V(0.6f, 1.1f), size = V(0.04f, 0.07f), speed = V(0.05f, 0.2f), gravity = 0.1f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.6f, perSecond = 2.5f, spin = 120, noise = 0.5f, fade = Fade.Twinkle, grow = Grow.Hold, max = 18 }),
            new AuraDef("pal_chomp", "sea bubbles and spray",
                new Layer { name = "Bubbles", look = Look.Bubble, colors = "BFEAFF,FFFFFF,6CC4FF", alpha = 0.55f, life = V(0.4f, 0.8f), size = V(0.03f, 0.07f), speed = V(0.1f, 0.3f), gravity = -0.3f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.6f, perSecond = 2.5f, grow = Grow.Pop, max = 16 }),
            new AuraDef("pal_leo", "warm sun motes drifting off the mane",
                new Layer { name = "Motes", colors = "FFE08A,FFFFFF,FFB21C", alpha = 0.9f, life = V(0.5f, 0.9f), size = V(0.03f, 0.05f), speed = V(0.05f, 0.2f), gravity = -0.2f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.6f, perSecond = 3f, fade = Fade.Twinkle, grow = Grow.Pulse, max = 16 }),
            new AuraDef("pal_shinobi", "smoke puffs and red streaks",
                new Layer { name = "Smoke", colors = "B8C0D0,FFFFFF,8A92A8", alpha = 0.35f, life = V(0.4f, 0.8f), size = V(0.08f, 0.14f), speed = V(0.05f, 0.15f), gravity = -0.1f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.5f, perSecond = 1.5f, fade = Fade.Soft, grow = Grow.Puff, max = 12 },
                new Layer { name = "Streaks", look = Look.Streak, colors = "FF4D5E,FFFFFF", alpha = 0.9f, life = V(0.15f, 0.3f), size = V(0.02f, 0.035f), speed = V(1f, 2f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.4f, perSecond = 1f, stretch = 0.06f, max = 10 }),
            new AuraDef("pal_stacky", "sesame seeds tumbling off the bun",
                new Layer { name = "Seeds", look = Look.Bar, colors = "FFF6DC,FFFFFF,FFE8B0", alpha = 0.9f, life = V(0.5f, 0.9f), size = V(0.025f, 0.04f), speed = V(0.2f, 0.5f), gravity = 0.8f, at = P(0, 0.5f, -0.2f), box = P(0.8f, 0.1f, 0.6f), perUnit = 0.8f, perSecond = 2.5f, spin = 300, grow = Grow.Hold, max = 18 }),
            new AuraDef("pal_volt", "energy bits off the jets",
                new Layer { name = "Energy", look = Look.Cube, colors = "3FE0FF,FFA52E,FFFFFF", alpha = 0.9f, life = V(0.3f, 0.6f), size = V(0.03f, 0.05f), speed = V(0.2f, 0.5f), at = P(0, 0.1f, -0.65f), box = P(0.5f, 0.2f, 0.1f), drift = P(0, 0.05f, -0.9f), perUnit = 0.8f, perSecond = 4f, upright = true, fade = Fade.Flicker, grow = Grow.Hold, max = 22 }),
            new AuraDef("pal_bulwark", "golden sparkles off the shield",
                new Layer { name = "Gold", look = Look.Star, colors = "FFD84A,FFF2A8,FFFFFF", alpha = 0.9f, life = V(0.4f, 0.8f), size = V(0.05f, 0.08f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.5f, perSecond = 2f, spin = 90, fade = Fade.Twinkle, grow = Grow.Pop, max = 14 }),
            new AuraDef("pal_boulder", "embers and grit",
                new Layer { name = "Embers", colors = "FF6A1A,FFB347,FFE680", alpha = 0.9f, life = V(0.3f, 0.7f), size = V(0.03f, 0.05f), speed = V(0.1f, 0.3f), gravity = -0.4f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.6f, perSecond = 3f, fade = Fade.Flicker, max = 16 },
                new Layer { name = "Grit", look = Look.Cube, colors = "8F88A2,6A6478,A39CB2", alpha = 0.9f, life = V(0.4f, 0.7f), size = V(0.03f, 0.05f), speed = V(0.2f, 0.4f), gravity = 1f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.4f, perSecond = 1f, spin = 200, grow = Grow.Hold, max = 10 }),
            new AuraDef("pal_nightpaw", "gold glints in the dark",
                new Layer { name = "Glints", look = Look.Star, colors = "FFD24A,FFF2A8,8FA8FF", alpha = 0.9f, life = V(0.4f, 0.8f), size = V(0.04f, 0.07f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.6f, perSecond = 2.5f, fade = Fade.Twinkle, grow = Grow.Pop, max = 16 }),
            new AuraDef("pal_zip", "speed streaks whipping past",
                new Layer { name = "Streaks", look = Look.Streak, colors = "FFFFFF,7BFFD8,FF8A9A", alpha = 0.9f, life = V(0.12f, 0.25f), size = V(0.02f, 0.035f), speed = V(1.5f, 3f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.8f, perSecond = 3f, stretch = 0.08f, max = 16 }),
            new AuraDef("pal_vroom", "tyre smoke and chequered bits",
                new Layer { name = "Smoke", colors = "FFFFFF,F2E8EC,D8D0DC", alpha = 0.35f, life = V(0.4f, 0.8f), size = V(0.1f, 0.16f), speed = V(0.05f, 0.15f), gravity = -0.15f, at = P(0, -0.35f, -0.45f), box = P(1.1f, 0.1f, 0.3f), drift = P(0, 0.1f, -0.6f), perUnit = 0.6f, perSecond = 1.5f, fade = Fade.Soft, grow = Grow.Puff, max = 14 },
                new Layer { name = "Checks", look = Look.Cube, colors = "FFFFFF,1E1E26", alpha = 0.95f, life = V(0.4f, 0.7f), size = V(0.03f, 0.045f), speed = V(0.2f, 0.5f), gravity = 0.6f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.5f, perSecond = 1.5f, spin = 240, grow = Grow.Hold, max = 14 }),
            new AuraDef("pal_rumble", "dirt puffs and bouncing pebbles",
                new Layer { name = "Dust", colors = "E8DCF8,FFFFFF,CDB8F0", alpha = 0.35f, life = V(0.5f, 0.9f), size = V(0.12f, 0.2f), speed = V(0.05f, 0.2f), gravity = -0.1f, at = P(0, -0.35f, -0.45f), box = P(1.1f, 0.1f, 0.3f), drift = P(0, 0.1f, -0.6f), perUnit = 0.7f, perSecond = 2f, fade = Fade.Soft, grow = Grow.Puff, max = 16 },
                new Layer { name = "Pebbles", look = Look.Cube, colors = "B4FF2A,8A3CFF,FFFFFF", alpha = 0.95f, life = V(0.4f, 0.7f), size = V(0.03f, 0.05f), speed = V(0.4f, 0.8f), gravity = 1.4f, at = P(0, -0.35f, -0.45f), box = P(1.1f, 0.1f, 0.3f), drift = P(0, 0.1f, -0.6f), perUnit = 0.5f, perSecond = 1.5f, spin = 260, grow = Grow.Hold, max = 14 }),
            new AuraDef("pal_hotshot", "exhaust sparks and flame licks",
                new Layer { name = "Sparks", colors = "FF6A1A,FFB347,FFE680", alpha = 0.95f, life = V(0.25f, 0.5f), size = V(0.03f, 0.05f), speed = V(0.3f, 0.7f), gravity = -0.3f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.8f, perSecond = 3.5f, fade = Fade.Flicker, max = 20 }),
            new AuraDef("pal_twinkle", "rainbow stars and sparkles",
                new Layer { name = "Stars", look = Look.Star, colors = "FF4F6D,FF9F1C,FFE14D,5BE37D,3DB2FF,A66CFF", alpha = 0.95f, life = V(0.5f, 0.9f), size = V(0.05f, 0.09f), speed = V(0.05f, 0.25f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.8f, perSecond = 3f, spin = 120, fade = Fade.Twinkle, grow = Grow.Pop, max = 22 },
                new Layer { name = "Glitter", colors = "FFFFFF,FFE6F6", alpha = 0.9f, life = V(0.3f, 0.6f), size = V(0.02f, 0.035f), perSecond = 6f, local = true, radius = 0.85f, fade = Fade.Twinkle, grow = Grow.Pulse, max = 14 }),

            // ---------------------------------------------------------------- Pals round 4 (2026-12-11): the cheap early buddies
            new AuraDef("pal_raffi", "golden leaf flutter and sun glints up by the head",
                new Layer { name = "Leaves", look = Look.Cube, colors = "7FE05A,FFD23A,B4F07A", alpha = 0.95f, life = V(0.5f, 0.9f), size = V(0.03f, 0.05f), speed = V(0.1f, 0.3f), gravity = 0.35f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.8f, -0.1f), box = P(0.5f, 0.3f, 0.3f), perUnit = 0.5f, perSecond = 1.5f, spin = 200, grow = Grow.Hold, max = 12 },
                new Layer { name = "Glints", look = Look.Star, colors = "FFF2A8,FFFFFF", alpha = 0.9f, life = V(0.35f, 0.7f), size = V(0.04f, 0.06f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.5f, 0.3f), perUnit = 0.4f, perSecond = 1.5f, fade = Fade.Twinkle, grow = Grow.Pop, max = 10 }),
            new AuraDef("pal_stompy", "dust puffs on every stomp, a few green leaves",
                new Layer { name = "Dust", colors = "F2EEDC,FFFFFF,E0F0C8", alpha = 0.4f, life = V(0.4f, 0.8f), size = V(0.1f, 0.18f), speed = V(0.05f, 0.2f), gravity = -0.1f, at = P(0, -0.4f, -0.4f), box = P(1f, 0.1f, 0.3f), drift = P(0, 0.1f, -0.6f), perUnit = 0.6f, perSecond = 1.5f, fade = Fade.Soft, grow = Grow.Puff, max = 14 },
                new Layer { name = "Leaves", look = Look.Cube, colors = "5ED13A,2E9A2E,C8FF8A", alpha = 0.95f, life = V(0.4f, 0.7f), size = V(0.03f, 0.05f), speed = V(0.3f, 0.6f), gravity = 0.9f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.6f, 0.3f), perUnit = 0.4f, perSecond = 1f, spin = 220, grow = Grow.Hold, max = 10 }),
            new AuraDef("pal_flossy", "pink feathers floating off, tropical sparkle",
                new Layer { name = "Feathers", look = Look.Bar, colors = "FFC2DC,FF6FAE,FFFFFF", alpha = 0.9f, life = V(0.6f, 1f), size = V(0.03f, 0.05f), speed = V(0.05f, 0.2f), gravity = 0.15f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.3f, -0.35f), box = P(0.9f, 0.6f, 0.3f), perUnit = 0.5f, perSecond = 1.5f, spin = 120, grow = Grow.Hold, max = 12 },
                new Layer { name = "Sparkle", look = Look.Star, colors = "FFFFFF,FFE14D,1FC46A", alpha = 0.9f, life = V(0.3f, 0.6f), size = V(0.035f, 0.055f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.4f, perSecond = 1.5f, fade = Fade.Twinkle, grow = Grow.Pop, max = 10 }),
            new AuraDef("pal_lolly", "rainbow pom-pom fluff",
                new Layer { name = "Fluff", colors = "FF3B5C,FFD21F,18C2C2,8A3CFF,FFFFFF", alpha = 0.9f, life = V(0.5f, 0.9f), size = V(0.04f, 0.07f), speed = V(0.05f, 0.25f), gravity = 0.2f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.1f, -0.35f), box = P(0.9f, 0.5f, 0.3f), perUnit = 0.6f, perSecond = 2f, grow = Grow.Pop, max = 16 }),
            new AuraDef("pal_shelby", "sea bubbles and little shell glints",
                new Layer { name = "Bubbles", colors = "BFF4FF,FFFFFF,8AF0A6", alpha = 0.7f, life = V(0.5f, 0.9f), size = V(0.03f, 0.06f), speed = V(0.05f, 0.2f), gravity = -0.35f, drift = P(0, 0.05f, -0.8f), at = P(0, 0.1f, -0.35f), box = P(0.9f, 0.5f, 0.3f), perUnit = 0.5f, perSecond = 2f, fade = Fade.Soft, grow = Grow.Pop, max = 14 },
                new Layer { name = "Glints", look = Look.Star, colors = "FFF0A0,FFFFFF", alpha = 0.9f, life = V(0.3f, 0.6f), size = V(0.035f, 0.05f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.3f, -0.3f), box = P(0.8f, 0.4f, 0.3f), perUnit = 0.3f, perSecond = 1f, fade = Fade.Twinkle, grow = Grow.Pop, max = 8 }),
            new AuraDef("pal_swirl", "glitter slime sparkles left behind",
                new Layer { name = "Glitter", look = Look.Star, colors = "FFF06A,FFFFFF,FF9AD0,5FE3CF", alpha = 0.95f, life = V(0.5f, 1f), size = V(0.035f, 0.06f), speed = V(0f, 0.05f), at = P(0, -0.42f, -0.4f), box = P(0.8f, 0.05f, 0.3f), drift = P(0, 0.02f, -0.3f), perUnit = 1f, perSecond = 2.5f, spin = 90, fade = Fade.Twinkle, grow = Grow.Pop, max = 22 }),
            new AuraDef("pal_melon", "juicy pink drops and black seeds",
                new Layer { name = "Juice", colors = "FF3B55,FF9AA8,FFFFFF", alpha = 0.9f, life = V(0.3f, 0.6f), size = V(0.03f, 0.05f), speed = V(0.3f, 0.6f), gravity = 1.2f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.6f, 0.3f), perUnit = 0.5f, perSecond = 1.5f, grow = Grow.Hold, max = 14 },
                new Layer { name = "Seeds", look = Look.Bar, colors = "1A0E10,3A2A2A", alpha = 0.95f, life = V(0.4f, 0.7f), size = V(0.02f, 0.03f), speed = V(0.3f, 0.6f), gravity = 1.4f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.6f, 0.3f), perUnit = 0.4f, perSecond = 1f, spin = 300, grow = Grow.Hold, max = 10 }),
            new AuraDef("pal_toasty", "warm crumbs and toaster steam",
                new Layer { name = "Steam", colors = "FFFFFF,FFF2DC", alpha = 0.35f, life = V(0.5f, 0.9f), size = V(0.08f, 0.14f), speed = V(0.05f, 0.15f), gravity = -0.3f, at = P(0, 0.45f, -0.1f), box = P(0.4f, 0.05f, 0.2f), drift = P(0, 0.1f, -0.6f), perUnit = 0.4f, perSecond = 1.5f, fade = Fade.Soft, grow = Grow.Puff, max = 12 },
                new Layer { name = "Crumbs", look = Look.Cube, colors = "C8782A,FFE3A8,FFE14D", alpha = 0.95f, life = V(0.4f, 0.7f), size = V(0.025f, 0.04f), speed = V(0.3f, 0.6f), gravity = 1.2f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.6f, 0.3f), perUnit = 0.5f, perSecond = 1.2f, spin = 260, grow = Grow.Hold, max = 12 }),
            // ---- round 5 (2026-12-11 pm): Iggy, Nessa, Plume, Duchess + the Soul friends 2 (Sudsy, Pomp, Zizi, Frosty)
            new AuraDef("pal_iggy", "hot-pink hair flicks and yellow stars",
                new Layer { name = "Flicks", look = Look.Bar, colors = "FF2F9A,FF8AC8,FFFFFF", alpha = 0.9f, life = V(0.4f, 0.7f), size = V(0.03f, 0.05f), speed = V(0.1f, 0.3f), gravity = 0.3f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.45f, -0.3f), box = P(0.9f, 0.2f, 0.3f), perUnit = 0.5f, perSecond = 1.5f, spin = 200, grow = Grow.Hold, max = 12 },
                new Layer { name = "Stars", look = Look.Star, colors = "FFE14D,FFFFFF", alpha = 0.95f, life = V(0.3f, 0.6f), size = V(0.04f, 0.06f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.3f, -0.35f), box = P(0.9f, 0.6f, 0.3f), perUnit = 0.4f, perSecond = 1.5f, fade = Fade.Twinkle, grow = Grow.Pop, max = 10 }),
            new AuraDef("pal_nessa", "lake splashes and rising bubbles",
                new Layer { name = "Splash", colors = "BFFFF6,FFFFFF,12B8B0", alpha = 0.85f, life = V(0.3f, 0.6f), size = V(0.03f, 0.05f), speed = V(0.4f, 0.8f), gravity = 1.4f, drift = P(0, 0.05f, -0.9f), at = P(0, -0.35f, -0.3f), box = P(0.9f, 0.1f, 0.3f), perUnit = 0.7f, perSecond = 2f, grow = Grow.Hold, max = 16 },
                new Layer { name = "Bubbles", colors = "FFFFFF,BFFFF6", alpha = 0.7f, life = V(0.5f, 0.9f), size = V(0.03f, 0.06f), speed = V(0.05f, 0.15f), gravity = -0.35f, drift = P(0, 0.05f, -0.8f), at = P(0, 0.2f, -0.35f), box = P(0.8f, 0.5f, 0.3f), perUnit = 0.4f, perSecond = 1.5f, fade = Fade.Soft, grow = Grow.Pop, max = 12 }),
            new AuraDef("pal_plume", "white plume fluff and pink sparkles",
                new Layer { name = "Fluff", colors = "FFFFFF,EDE6FF,C8B4FF", alpha = 0.85f, life = V(0.6f, 1f), size = V(0.04f, 0.07f), speed = V(0.05f, 0.2f), gravity = 0.1f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.25f, -0.35f), box = P(0.9f, 0.5f, 0.3f), perUnit = 0.6f, perSecond = 2f, fade = Fade.Soft, grow = Grow.Puff, max = 16 },
                new Layer { name = "Sparkle", look = Look.Star, colors = "FFC0D2,FFFFFF", alpha = 0.9f, life = V(0.3f, 0.6f), size = V(0.035f, 0.05f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.4f, -0.35f), box = P(0.8f, 0.6f, 0.3f), perUnit = 0.3f, perSecond = 1.2f, fade = Fade.Twinkle, grow = Grow.Pop, max = 8 }),
            new AuraDef("pal_duchess", "royal gold glints and white feathers",
                new Layer { name = "Feathers", look = Look.Bar, colors = "FFFFFF,EEF2FF,DCCFFF", alpha = 0.9f, life = V(0.6f, 1f), size = V(0.035f, 0.055f), speed = V(0.05f, 0.2f), gravity = 0.15f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.25f, -0.35f), box = P(0.9f, 0.5f, 0.3f), perUnit = 0.5f, perSecond = 1.5f, spin = 120, grow = Grow.Hold, max = 12 },
                new Layer { name = "Gold", look = Look.Star, colors = "FFC21F,FFE680,FFFFFF", alpha = 0.95f, life = V(0.3f, 0.6f), size = V(0.035f, 0.055f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.6f, -0.3f), box = P(0.6f, 0.6f, 0.3f), perUnit = 0.4f, perSecond = 1.5f, fade = Fade.Twinkle, grow = Grow.Pop, max = 10 }),
            new AuraDef("soul_sudsy", "soap bubbles everywhere",
                new Layer { name = "Bubbles", colors = "FFFFFF,DFF6FF,BFF0FF", alpha = 0.75f, life = V(0.6f, 1.1f), size = V(0.04f, 0.09f), speed = V(0.05f, 0.2f), gravity = -0.3f, drift = P(0, 0.05f, -0.8f), at = P(0, 0.3f, -0.35f), box = P(0.9f, 0.6f, 0.3f), perUnit = 0.9f, perSecond = 2.5f, fade = Fade.Soft, grow = Grow.Pop, max = 20 },
                new Layer { name = "Suds", colors = "FFFFFF", alpha = 0.5f, life = V(0.4f, 0.7f), size = V(0.06f, 0.1f), speed = V(0.02f, 0.08f), at = P(0, -0.42f, -0.4f), box = P(0.8f, 0.05f, 0.3f), drift = P(0, 0.02f, -0.3f), perUnit = 0.6f, perSecond = 1f, fade = Fade.Soft, grow = Grow.Puff, max = 12 }),
            new AuraDef("soul_pomp", "pom-pom fluff and little hearts",
                new Layer { name = "Fluff", colors = "FF4FA8,FFE14D,FFFFFF", alpha = 0.9f, life = V(0.5f, 0.9f), size = V(0.04f, 0.07f), speed = V(0.05f, 0.25f), gravity = 0.2f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.3f, -0.35f), box = P(0.9f, 0.6f, 0.3f), perUnit = 0.6f, perSecond = 2f, grow = Grow.Pop, max = 16 },
                new Layer { name = "Hearts", look = Look.Star, colors = "FF2F7A,FFFFFF", alpha = 0.9f, life = V(0.3f, 0.6f), size = V(0.035f, 0.05f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.6f, -0.3f), box = P(0.6f, 0.3f, 0.3f), perUnit = 0.3f, perSecond = 1f, fade = Fade.Twinkle, grow = Grow.Pop, max = 8 }),
            new AuraDef("soul_zizi", "antenna zaps and lime fizz",
                new Layer { name = "Zaps", look = Look.Star, colors = "FFF06A,FF4FD8,FFFFFF", alpha = 0.95f, life = V(0.2f, 0.4f), size = V(0.04f, 0.06f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.85f, -0.2f), box = P(0.6f, 0.15f, 0.2f), perUnit = 0.5f, perSecond = 2.5f, fade = Fade.Twinkle, grow = Grow.Pop, max = 12 },
                new Layer { name = "Fizz", colors = "7FE02A,C08AFF,FFFFFF", alpha = 0.85f, life = V(0.4f, 0.7f), size = V(0.03f, 0.05f), speed = V(0.1f, 0.3f), gravity = 0.4f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.6f, 0.3f), perUnit = 0.5f, perSecond = 1.5f, grow = Grow.Hold, max = 12 }),
            new AuraDef("swift_totem", "pink speed streaks and sparkle dust (the capeless Totem, SwiftTotemBuilder)",
                new Layer { name = "Streaks", look = Look.Bar, colors = "FFFFFF,FFB0D8,FF6FA8", alpha = 0.85f, life = V(0.2f, 0.35f), size = V(0.03f, 0.05f), speed = V(0f, 0.05f), drift = P(0, 0f, -1.4f), at = P(0, 0.1f, -0.45f), box = P(0.9f, 0.8f, 0.1f), perUnit = 0.8f, perSecond = 2f, grow = Grow.Hold, max = 14 },
                new Layer { name = "Dust", look = Look.Star, colors = "FFFFFF,FFE14D,C08AFF", alpha = 0.95f, life = V(0.3f, 0.6f), size = V(0.035f, 0.055f), drift = P(0, 0.05f, -0.9f), at = P(0, 0.2f, -0.35f), box = P(0.9f, 0.7f, 0.3f), perUnit = 0.4f, perSecond = 1.5f, fade = Fade.Twinkle, grow = Grow.Pop, max = 10 }),
            new AuraDef("soul_frosty", "snowflakes and frosty puffs",
                new Layer { name = "Flakes", look = Look.Star, colors = "FFFFFF,E6F6FF,8FD8FF", alpha = 0.95f, life = V(0.6f, 1f), size = V(0.035f, 0.06f), speed = V(0.02f, 0.1f), gravity = 0.15f, drift = P(0, 0.05f, -0.9f), at = P(0, 0.4f, -0.35f), box = P(1f, 0.7f, 0.3f), perUnit = 0.7f, perSecond = 2.5f, spin = 90, fade = Fade.Twinkle, grow = Grow.Pop, max = 18 },
                new Layer { name = "Frost", colors = "FFFFFF,E6F6FF", alpha = 0.35f, life = V(0.5f, 0.9f), size = V(0.08f, 0.14f), speed = V(0.02f, 0.08f), at = P(0, -0.4f, -0.35f), box = P(0.8f, 0.05f, 0.3f), drift = P(0, 0.05f, -0.5f), perUnit = 0.4f, perSecond = 1f, fade = Fade.Soft, grow = Grow.Puff, max = 10 }),

            // ---------------------------------------------------------------- the F1 team cars (F1TeamBuilder, 2026-12-04)
            new AuraDef("f1_midnight", "red and yellow exhaust, white speed lines, skid sparks, wingtip vortices",
                new Layer { name = "Exhaust", colors = "E3122C,FFC21A,FFF3C4,FF7A1A", life = V(0.22f, 0.4f), size = V(0.06f, 0.12f), speed = V(0.2f, 0.6f),
                            drift = P(0, 0, -1.6f), perUnit = 2f, perSecond = 6f, gravity = -0.2f, at = P(0, -0.05f, -0.65f), box = P(0.12f, 0.08f, 0.05f), grow = Grow.Puff, max = 40 },
                new Layer { name = "SpeedLines", look = Look.Streak, colors = "FFFFFF,FFC21A,E3122C", alpha = 0.75f, life = V(0.14f, 0.26f), size = V(0.018f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -6f), perUnit = 1.6f, perSecond = 5f, at = P(0, 0.15f, -0.2f), box = P(1.1f, 0.9f, 0.6f), stretch = 0.08f, max = 26 },
                new Layer { name = "Skid", look = Look.Streak, colors = "FFFFFF,FFE08A,FFB040", life = V(0.2f, 0.35f), size = V(0.022f, 0.035f), speed = V(1.6f, 3f),
                            perUnit = 0.7f, gravity = 1.8f, radius = 0.25f, at = P(0, -0.48f, -0.6f), burstEvery = 0.4f, burstMin = 2, burstMax = 4, burstChance = 0.6f, max = 30 },
                new Layer { name = "VortexL", look = Look.Streak, colors = "FFFFFF,E0ECFF", alpha = 0.6f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(-0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 },
                new Layer { name = "VortexR", look = Look.Streak, colors = "FFFFFF,E0ECFF", alpha = 0.6f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 }),
            new AuraDef("f1_rosso", "red-gold exhaust, white speed lines, skid sparks, wingtip vortices",
                new Layer { name = "Exhaust", colors = "D7141A,FF4A1A,FFD21F,FFF3C4", life = V(0.22f, 0.4f), size = V(0.06f, 0.12f), speed = V(0.2f, 0.6f),
                            drift = P(0, 0, -1.6f), perUnit = 2f, perSecond = 6f, gravity = -0.2f, at = P(0, -0.05f, -0.65f), box = P(0.12f, 0.08f, 0.05f), grow = Grow.Puff, max = 40 },
                new Layer { name = "SpeedLines", look = Look.Streak, colors = "FFFFFF,FFD21F,FF2A2A", alpha = 0.75f, life = V(0.14f, 0.26f), size = V(0.018f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -6f), perUnit = 1.6f, perSecond = 5f, at = P(0, 0.15f, -0.2f), box = P(1.1f, 0.9f, 0.6f), stretch = 0.08f, max = 26 },
                new Layer { name = "Skid", look = Look.Streak, colors = "FFFFFF,FFE08A,FFB040", life = V(0.2f, 0.35f), size = V(0.022f, 0.035f), speed = V(1.6f, 3f),
                            perUnit = 0.7f, gravity = 1.8f, radius = 0.25f, at = P(0, -0.48f, -0.6f), burstEvery = 0.4f, burstMin = 2, burstMax = 4, burstChance = 0.6f, max = 30 },
                new Layer { name = "VortexL", look = Look.Streak, colors = "FFFFFF,E0ECFF", alpha = 0.6f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(-0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 },
                new Layer { name = "VortexR", look = Look.Streak, colors = "FFFFFF,E0ECFF", alpha = 0.6f, life = V(0.18f, 0.3f), size = V(0.02f, 0.03f), speed = V(0f, 0.05f),
                            drift = P(0, 0, -5f), perUnit = 0.7f, perSecond = 4f, at = P(0.48f, 0.75f, -0.95f), box = P(0.03f, 0.03f, 0.03f), stretch = 0.06f, max = 12 }),

            // ---------------------------------------------------------------- the tribe totems (TotemTribeBuilder, 2026-12-04)
            new AuraDef("soul_duo", "jade and gold feathers drifting off, with sparkles round both faces",
                new Layer { name = "Feathers", look = Look.Leaf, colors = "2FD3B0,F4FFF9,FFC83A", alpha = 0.9f, life = V(0.6f, 1.0f), size = V(0.07f, 0.11f), speed = V(0.1f, 0.3f),
                            drift = P(0, 0.1f, -0.9f), perUnit = 0.5f, perSecond = 2f, at = P(0, 0.75f, -0.2f), box = P(0.7f, 0.2f, 0.5f), spin = 160, noise = 0.4f, grow = Grow.Hold, max = 16 },
                new Layer { name = "Glints", look = Look.Star, colors = "FFD54A,FFFFFF,FF6F91", alpha = 0.85f, life = V(0.3f, 0.55f), size = V(0.05f, 0.09f), perSecond = 5f,
                            local = true, radius = 0.8f, upright = true, fade = Fade.Twinkle, grow = Grow.Pulse, max = 10 }),
            new AuraDef("soul_jinx", "crackling cyan sparks and hot-pink streaks",
                new Layer { name = "Zaps", look = Look.Streak, colors = "4DF2FF,FFFFFF,FF4FB8", alpha = 0.95f, life = V(0.12f, 0.24f), size = V(0.025f, 0.04f), speed = V(0.4f, 1.2f),
                            drift = P(0, 0, -3.5f), perUnit = 1.2f, perSecond = 5f, at = P(0, 0.3f, -0.4f), box = P(0.9f, 0.7f, 0.2f), stretch = 0.05f, fade = Fade.Flicker, max = 24 },
                new Layer { name = "Sparks", look = Look.Square, colors = "4DF2FF,FFE04A", life = V(0.25f, 0.45f), size = V(0.03f, 0.05f), speed = V(0.5f, 1.2f), gravity = 0.8f,
                            perSecond = 3f, at = P(0, 0.85f, 0), box = P(0.15f, 0.1f, 0.6f), burstEvery = 1.1f, burstMin = 3, burstMax = 6, grow = Grow.Shrink, max = 24 }),
            new AuraDef("soul_solara", "sun motes and warm rays streaming back",
                new Layer { name = "Motes", look = Look.Square, colors = "FFF3B0,FFD23F,FF8A1F", alpha = 0.85f, life = V(0.5f, 0.9f), size = V(0.04f, 0.08f), speed = V(0.1f, 0.3f),
                            drift = P(0, 0.35f, -0.8f), perUnit = 0.9f, perSecond = 4f, at = P(0, 0.6f, -0.1f), box = P(0.9f, 0.3f, 0.6f), fade = Fade.Soft, grow = Grow.Puff, max = 28 },
                new Layer { name = "Rays", look = Look.Streak, colors = "FFE066,FFFBE0", alpha = 0.7f, life = V(0.2f, 0.35f), size = V(0.03f, 0.05f), speed = V(0f, 0.1f),
                            drift = P(0, 0, -4f), perUnit = 0.8f, perSecond = 3f, at = P(0, 0.2f, -0.45f), box = P(1f, 1f, 0.2f), stretch = 0.06f, max = 16 }),
            new AuraDef("soul_glacio", "snow flurries and frost glints",
                new Layer { name = "Snow", look = Look.Star, colors = "FFFFFF,C8FBFF,8FE3FF", alpha = 0.9f, life = V(0.6f, 1.1f), size = V(0.04f, 0.08f), speed = V(0.05f, 0.25f),
                            drift = P(0, -0.2f, -0.8f), perUnit = 1.0f, perSecond = 4f, at = P(0, 0.7f, -0.2f), box = P(1f, 0.3f, 0.7f), spin = 120, noise = 0.5f, grow = Grow.Hold, max = 30 },
                new Layer { name = "Shards", look = Look.Gem, colors = "B8F4FF,FFFFFF", alpha = 0.6f, life = V(0.3f, 0.5f), size = V(0.04f, 0.06f), speed = V(0.4f, 0.9f), gravity = 1f,
                            perSecond = 0f, at = P(0, -0.45f, 0), box = P(0.8f, 0.05f, 0.8f), burstEvery = 1.4f, burstMin = 2, burstMax = 4, spin = 200, max = 12 }),
            new AuraDef("soul_bloom", "petals and pollen tumbling behind",
                new Layer { name = "Petals", look = Look.Petal, colors = "FF6FA8,FFFFFF,FFD23F,FFB3D1", alpha = 0.95f, life = V(0.7f, 1.2f), size = V(0.06f, 0.1f), speed = V(0.1f, 0.3f),
                            drift = P(0, 0.05f, -0.9f), perUnit = 0.8f, perSecond = 3f, at = P(0, 0.85f, -0.1f), box = P(0.6f, 0.25f, 0.5f), spin = 180, noise = 0.5f, grow = Grow.Hold, max = 26 },
                new Layer { name = "Pollen", look = Look.Square, colors = "FFE14D,FFF6C8", alpha = 0.8f, life = V(0.5f, 0.9f), size = V(0.02f, 0.035f), speed = V(0.05f, 0.15f),
                            perSecond = 5f, local = true, radius = 0.75f, fade = Fade.Twinkle, grow = Grow.Pulse, max = 14 }),

            // ---------------------------------------------------------------- plain cube skins that had none
            new AuraDef("neon", "neon edge lines streaking back",
                new Layer { name = "Lines", look = Look.Streak, colors = "33FFEB,FF33D9,B8FFF8", alpha = 0.9f, life = V(0.15f, 0.28f), size = V(0.03f, 0.045f), speed = V(0f, 0.1f),
                            drift = P(0, 0, -5f), perUnit = 1.2f, perSecond = 6f, at = P(0, 0, -0.4f), box = P(1f, 1f, 0.2f), stretch = 0.05f, max = 25 }),
            new AuraDef("glass", "light glints",
                new Layer { name = "Glints", look = Look.Star, colors = "FFFFFF,CFEFFF", alpha = 0.8f, life = V(0.3f, 0.55f), size = V(0.09f, 0.15f), perSecond = 6f,
                            local = true, radius = 0.85f, upright = true, grow = Grow.Pulse, max = 8 }),
            new AuraDef("pixel", "8-bit pixels falling off",
                new Layer { name = "Pixels", colors = "FF5790,47D6FF,FFD93D,FFFFFF", life = V(0.5f, 0.8f), size = V(0.06f, 0.1f), speed = V(0.3f, 0.8f), perUnit = 1.6f,
                            perSecond = 2.5f, gravity = 0.6f, at = P(0, -0.1f, -0.4f), upright = true, grow = Grow.Hold, max = 30 }),

            // ---- Emoji Squad + Gadget Crew (curve RESCUE finds): each its own mood in particles
            new AuraDef("emo_grinny", "sunny sparkles and little yellow stars",
                new Layer { name = "Sun", look = Look.Star, colors = "FFE14D,FFF6C8,FFB800", alpha = 0.6f, life = V(0.5f, 0.9f), size = V(0.08f, 0.13f), perSecond = 4f, perUnit = 1.2f,
                            box = P(1f, 1f, 1f), gravity = -0.1f, spin = 90, grow = Grow.Pop, max = 24 }),
            new AuraDef("emo_giggles", "tears of joy flicked off backward",
                new Layer { name = "Joy", look = Look.Bubble, colors = "7FD4FF,BFEFFF,FFFFFF", alpha = 0.5f, life = V(0.5f, 0.8f), size = V(0.06f, 0.1f), speed = V(0.6f, 1.2f),
                            perSecond = 5f, perUnit = 1.6f, gravity = 0.9f, at = P(0, 0.2f, 0), box = P(1.1f, 0.2f, 0.3f), grow = Grow.Shrink, max = 30 }),
            new AuraDef("emo_fury", "hot embers and steam puffs",
                new Layer { name = "Embers", colors = "FF4A1C,FFB13B,FFE14D", alpha = 0.9f, life = V(0.35f, 0.7f), size = V(0.04f, 0.08f), speed = V(0.3f, 0.8f),
                            perSecond = 8f, perUnit = 2f, gravity = -0.5f, noise = 0.6f, box = P(0.9f, 0.6f, 0.9f), fade = Fade.Flicker, max = 40 },
                new Layer { name = "Steam", look = Look.Bubble, colors = "FFFFFF,FFE6DA", alpha = 0.35f, life = V(0.6f, 1f), size = V(0.12f, 0.2f), perSecond = 3f,
                            gravity = -0.6f, at = P(0, 0.65f, 0), box = P(0.5f, 0.1f, 0.5f), grow = Grow.Puff, max = 12 }),
            new AuraDef("emo_sobby", "a little rain cloud's drops",
                new Layer { name = "Drops", look = Look.Streak, colors = "62C6FF,B8E3FF", alpha = 0.7f, life = V(0.35f, 0.6f), size = V(0.03f, 0.05f), speed = V(1.2f, 1.8f),
                            perSecond = 10f, perUnit = 1.5f, gravity = 1.4f, at = P(0, 0.9f, 0), box = P(0.9f, 0.05f, 0.9f), stretch = 0.12f, max = 40 }),
            new AuraDef("emo_zany", "spinning swirls and wobbly confetti",
                new Layer { name = "Wobble", look = Look.Chip, colors = "FF9F1C,FF5D7A,3A86FF,2EC4B6", alpha = 0.8f, life = V(0.6f, 1f), size = V(0.06f, 0.1f), speed = V(0.3f, 0.7f),
                            perSecond = 5f, perUnit = 1.5f, gravity = 0.3f, noise = 1.2f, noiseFreq = 1.4f, spin = 500, max = 30 }),
            new AuraDef("emo_partyo", "confetti burst every few seconds",
                new Layer { name = "Confetti", look = Look.Chip, colors = "FFE14D,33E1FF,FF4FA3,7CFF6B,B57BFF", alpha = 0.9f, life = V(0.8f, 1.3f), size = V(0.05f, 0.09f),
                            speed = V(0.8f, 1.6f), perUnit = 1.2f, gravity = 0.7f, spin = 600, burstEvery = 2.4f, burstMin = 14, burstMax = 20, at = P(0, 0.8f, 0), box = P(0.3f, 0.1f, 0.3f), max = 60 }),
            new AuraDef("emo_howdy", "dust kicked up and a glint off the sheriff star",
                new Layer { name = "Dust", look = Look.Bubble, colors = "E8B06A,C9792F,F2D3A0", alpha = 0.3f, life = V(0.5f, 0.9f), size = V(0.1f, 0.18f), perUnit = 2.2f,
                            gravity = -0.05f, at = P(0, -0.45f, -0.3f), box = P(0.9f, 0.1f, 0.3f), grow = Grow.Puff, max = 30 },
                new Layer { name = "Glint", look = Look.Star, colors = "FFD54A,FFFFFF", alpha = 0.8f, life = V(0.3f, 0.5f), size = V(0.08f, 0.12f), perSecond = 2f, local = true,
                            radius = 0.8f, upright = true, grow = Grow.Pulse, max = 4 }),
            new AuraDef("emo_imp", "purple sparks and tiny devilish flames",
                new Layer { name = "Hex", colors = "C026D3,FF5C8A,7A0A25", alpha = 0.85f, life = V(0.4f, 0.7f), size = V(0.05f, 0.09f), speed = V(0.2f, 0.5f), perSecond = 7f, perUnit = 1.8f,
                            gravity = -0.4f, noise = 0.7f, box = P(0.9f, 0.6f, 0.9f), fade = Fade.Flicker, max = 36 }),
            new AuraDef("emo_starry", "a galaxy of twinkling stars round it",
                new Layer { name = "Stars", look = Look.Star, colors = "FFF3A8,FFFFFF,FFD84D", alpha = 0.85f, life = V(0.6f, 1f), size = V(0.08f, 0.15f), perSecond = 6f, perUnit = 1.2f,
                            local = true, radius = 0.9f, orbit = 60f, upright = true, fade = Fade.Twinkle, grow = Grow.Pulse, max = 20 }),
            new AuraDef("emo_bling", "gold coins and gem glints spilling out",
                new Layer { name = "Coins", look = Look.Chip, colors = "FFC94A,FFE88A,E0A100", alpha = 0.6f, life = V(0.6f, 1f), size = V(0.07f, 0.11f), speed = V(0.4f, 0.9f),
                            perUnit = 1.4f, perSecond = 2f, gravity = 1.1f, spin = 700, at = P(0, 0.2f, -0.3f), max = 28 },
                new Layer { name = "Gems", look = Look.Gem, colors = "6EE7A0,BFF4FF,FFFFFF", alpha = 0.7f, life = V(0.4f, 0.7f), size = V(0.06f, 0.1f), perSecond = 3f,
                            box = P(1f, 1f, 1f), spin = 200, grow = Grow.Pop, max = 14 }),
            new AuraDef("emo_volt", "SUPER RARE: crackling electric arcs and gold sparks",
                new Layer { name = "Arcs", look = Look.Streak, colors = "7DF9FF,FFFFFF,BFFCFF", alpha = 1f, life = V(0.12f, 0.25f), size = V(0.025f, 0.04f), speed = V(2f, 4f),
                            perSecond = 18f, perUnit = 2.5f, box = P(1f, 1f, 1f), noise = 2f, noiseFreq = 3f, stretch = 0.1f, fade = Fade.Flicker, max = 50 },
                new Layer { name = "Gold", look = Look.Star, colors = "FFE14D,FFCF2E,FFFFFF", alpha = 0.9f, life = V(0.5f, 0.9f), size = V(0.08f, 0.13f), perSecond = 5f,
                            local = true, radius = 0.95f, orbit = 90f, upright = true, fade = Fade.Twinkle, grow = Grow.Pulse, max = 16 }),
            new AuraDef("emo_pip", "little leaves drifting off its sprouts",
                new Layer { name = "Leaves", look = Look.Leaf, colors = "9BF06A,5CD65C,C8FF9A", alpha = 0.1f, life = V(0.8f, 1.3f), size = V(0.08f, 0.13f), speed = V(0.2f, 0.5f),
                            perSecond = 2.5f, perUnit = 1.2f, gravity = 0.2f, noise = 0.6f, at = P(0, 0.7f, 0), box = P(0.5f, 0.1f, 0.5f), spin = 200, grow = Grow.Pop, max = 24 }),
            new AuraDef("emo_nib", "copper sparks from the workshop",
                new Layer { name = "Sparks", look = Look.Streak, colors = "FFB25C,FFE0A0,FFFFFF", alpha = 0.95f, life = V(0.25f, 0.45f), size = V(0.02f, 0.035f), speed = V(1f, 2f),
                            perSecond = 8f, perUnit = 1.8f, gravity = 1.2f, at = P(0, 0f, -0.3f), box = P(0.6f, 0.4f, 0.2f), stretch = 0.08f, max = 36 }),
            new AuraDef("emo_tock", "puffs of breeze from its scarf and tiny clouds",
                new Layer { name = "Breeze", look = Look.Bubble, colors = "FFFFFF,E0F4FF", alpha = 0.3f, life = V(0.6f, 1f), size = V(0.1f, 0.16f), perUnit = 1.8f, perSecond = 1.5f,
                            drift = P(0, 0, -0.6f), box = P(0.9f, 0.6f, 0.4f), grow = Grow.Puff, max = 24 }),
        };

        // ================================================================== build

        /// <summary>The aura prefab for a skin id, or null (character builders call this so a rebuild keeps the aura).</summary>
        public static GameObject Find(string skinId)
        {
            if (string.IsNullOrEmpty(skinId)) return null;
            return AssetDatabase.LoadAssetAtPath<GameObject>(Gen + "/Aura_" + skinId + ".prefab");
        }

        [MenuItem("Tools/Characters/Auras/Build All Auras")]
        public static void BuildAllMenu() { Debug.Log(Build(null)); }

        /// <summary>Builds the named auras ("hero_kasa,lovely") or all, and hands each to its skin.</summary>
        public static string Build(string ids)
        {
            var want = string.IsNullOrEmpty(ids) ? null : new HashSet<string>(ids.Split(','));
            Ensure(Root); Ensure(Gen); Ensure(MeshDir);
            Dictionary<string, CubeSkin> skins = Skins();
            Material mote = MoteMaterial(), solid = SolidMaterial("M_AuraSolid", 2f), flat = SolidMaterial("M_AuraFlat", 0f);
            var meshes = new Dictionary<Look, Mesh>();
            int built = 0, wired = 0;
            string missing = "", kept = "";
            foreach (AuraDef d in All)
            {
                if (want != null && !want.Contains(d.id)) continue;
                skins.TryGetValue(d.id, out CubeSkin skin);
                float k = skin != null ? RarityScale(skin.rarity) : 1f;
                var root = new GameObject("Aura_" + d.id);
                root.AddComponent<CharacterAura>();
                foreach (Layer L in d.layers) MakeLayer(root.transform, L, k, mote, solid, flat, meshes);
                string path = Gen + "/Aura_" + d.id + ".prefab";
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);
                built++;
                if (skin == null) { missing += d.id + " "; continue; }
                // never take over particles a skin already had from elsewhere (Ember's lava, Comet's galaxy...)
                string cur = skin.attachedParticles != null ? AssetDatabase.GetAssetPath(skin.attachedParticles) : null;
                if (cur != null && !cur.StartsWith(Gen)) { kept += d.id + " "; continue; }
                skin.attachedParticles = prefab;
                EditorUtility.SetDirty(skin);
                wired++;
            }
            AssetDatabase.SaveAssets();
            return "[Auras] built " + built + ", on " + wired + " skin(s)" + (missing.Length > 0 ? "; no skin for: " + missing : "") +
                   (kept.Length > 0 ? "; kept their own particles: " + kept : "");
        }

        // ================================================================== preview

        /// <summary>Edit-mode contact sheet, no scene touched: per aura two cells - standing (the shop) and running at the start
        /// speed for 1.5 s seen from the game's camera side. Skinned characters show in bind pose (preview scenes do not skin).</summary>
        public static string Sheet(string ids, string file, int cell = 256, int perRow = 4)
        {
            var want = string.IsNullOrEmpty(ids) ? null : new List<string>(ids.Split(','));
            var list = new List<AuraDef>();
            foreach (AuraDef d in All) if (want == null || want.Contains(d.id)) list.Add(d);
            if (want != null) foreach (string id in want) if (!list.Exists(d => d.id == id)) list.Add(new AuraDef(id, "its own particles"));   // e.g. hero_ember, to compare
            if (list.Count == 0) return "no auras";
            Dictionary<string, CubeSkin> skins = Skins();
            int cols = Mathf.Min(perRow, list.Count) * 2, rows = Mathf.CeilToInt(list.Count / (float)perRow);
            var sheet = new Texture2D(cols * cell, rows * cell, TextureFormat.RGB24, false);
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("AuraCam");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.17f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 80f;
            cam.allowHDR = false;
            var rt = new RenderTexture(cell, cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            string order = "";
            for (int i = 0; i < list.Count; i++)
            {
                skins.TryGetValue(list[i].id, out CubeSkin skin);
                GameObject aura = Find(list[i].id);
                if (aura == null && skin != null) aura = skin.attachedParticles;
                if (aura == null) continue;
                order += list[i].id + " ";
                for (int vi = 0; vi < 2; vi++)
                {
                    var runner = new GameObject("Runner");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(runner, scene);
                    if (skin != null && skin.characterPrefab != null)
                    {
                        var ch = (GameObject)PrefabUtility.InstantiatePrefab(skin.characterPrefab, scene);
                        ch.transform.SetParent(runner.transform, false);
                        var hero = ch.GetComponent<HeroCharacter>();
                        if (hero != null) hero.PoseStill(0);
                    }
                    else
                    {
                        var c = new GameObject("Cube");
                        c.transform.SetParent(runner.transform, false);
                        c.AddComponent<MeshFilter>().sharedMesh = cube;
                        c.AddComponent<MeshRenderer>().sharedMaterial = skin != null ? skin.material : null;
                    }
                    var fx = (GameObject)PrefabUtility.InstantiatePrefab(aura, scene);
                    fx.transform.SetParent(runner.transform, false);
                    ParticleSystem[] systems = fx.GetComponentsInChildren<ParticleSystem>();
                    const float dt = 1f / 30f;
                    float speed = vi == 0 ? 0f : 14f;
                    runner.transform.position = new Vector3(0f, 0f, -speed * 1.5f);
                    for (int s = 0; s < 45; s++)
                    {
                        runner.transform.position += Vector3.forward * speed * dt;
                        foreach (ParticleSystem ps in systems) ps.Simulate(dt, false, s == 0, false);
                    }
                    Vector3 toCam = vi == 0 ? new Vector3(0.52f, 0.35f, 0.78f).normalized : new Vector3(-0.58f, 0.57f, -0.58f).normalized;
                    cam.orthographicSize = vi == 0 ? 1.25f : 3.2f;
                    Vector3 target = runner.transform.position + (vi == 0 ? new Vector3(0f, 0.25f, 0f) : new Vector3(0f, 0f, -2.4f));
                    cam.transform.position = target + toCam * 20f;
                    cam.transform.rotation = Quaternion.LookRotation(-toCam, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt;
                    int cx = (i % perRow) * 2 + vi, cy = rows - 1 - i / perRow;
                    sheet.ReadPixels(new Rect(0, 0, cell, cell), cx * cell, cy * cell);
                    RenderTexture.active = null;
                    Object.DestroyImmediate(runner);
                }
            }
            sheet.Apply();
            cam.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(rt);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            System.IO.File.WriteAllBytes(file, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            return "sheet (" + cols + "x" + rows + " cells, standing | running): " + order;
        }

        static float RarityScale(SkinRarity r)
        {
            switch (r)
            {
                case SkinRarity.Common: return 0.7f;
                case SkinRarity.Rare: return 0.85f;
                case SkinRarity.Legendary: return 1.15f;
                default: return 1f;
            }
        }

        static Dictionary<string, CubeSkin> Skins()
        {
            var map = new Dictionary<string, CubeSkin>();
            foreach (string g in AssetDatabase.FindAssets("t:CubeSkin"))
            {
                var s = AssetDatabase.LoadAssetAtPath<CubeSkin>(AssetDatabase.GUIDToAssetPath(g));
                if (s != null && !string.IsNullOrEmpty(s.id) && !map.ContainsKey(s.id)) map[s.id] = s;
            }
            return map;
        }

        static bool Solid(Look l) => l != Look.Square && l != Look.Streak;
        static bool FacesCamera(Layer L) => L.look == Look.Heart || L.look == Look.Star || (L.look == Look.Bar && L.upright);

        static void MakeLayer(Transform parent, Layer L, float k, Material mote, Material solid, Material flat, Dictionary<Look, Mesh> meshes)
        {
            var go = new GameObject(string.IsNullOrEmpty(L.name) ? L.look.ToString() : L.name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            bool isSolid = Solid(L.look), faces = FacesCamera(L);

            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.duration = 3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(L.life.x, L.life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(L.speed.x, L.speed.y);
            float sz = isSolid ? SolidSize : 1f;   // meshes fill less of their box than a square
            main.startSize = new ParticleSystem.MinMaxCurve(L.size.x * sz, L.size.y * sz);
            main.gravityModifier = L.gravity;
            main.simulationSpace = L.local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Min(110, Mathf.RoundToInt(L.max * 1.7f));   // room for the run density
            main.startColor = new ParticleSystem.MinMaxGradient(Palette(L.colors, L.alpha)) { mode = ParticleSystemGradientMode.RandomColor };
            if (isSolid && !faces)
            {
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            }
            else if (L.upright) main.startRotation = 0f;
            else if (L.look == Look.Heart) main.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            else main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = L.perSecond * k;
            em.rateOverDistance = L.perUnit * k * RunDensity;
            if (L.burstEvery > 0f)
            {
                int cycles = Mathf.CeilToInt(main.duration / L.burstEvery);
                var b = new ParticleSystem.Burst(0f, (short)Mathf.Max(1, Mathf.RoundToInt(L.burstMin * k)), (short)Mathf.Max(1, Mathf.RoundToInt(L.burstMax * k)), cycles, L.burstEvery);
                b.probability = L.burstChance;
                em.SetBursts(new[] { b });
            }

            var sh = ps.shape;
            sh.enabled = true;
            sh.position = L.at;
            if (L.radius > 0f)
            {
                sh.shapeType = ParticleSystemShapeType.Sphere;
                sh.radius = L.radius;
                sh.radiusThickness = 0.3f;
            }
            else
            {
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = L.box;
                sh.randomDirectionAmount = 1f;
            }

            if (L.drift != Vector3.zero || L.orbit != 0f)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = L.drift.x; vel.y = L.drift.y; vel.z = L.drift.z;
                if (L.orbit != 0f) { vel.orbitalX = 0f; vel.orbitalY = L.orbit; vel.orbitalZ = 0f; }
            }

            if (L.noise > 0f)
            {
                var nz = ps.noise;
                nz.enabled = true;
                nz.strength = L.noise;
                nz.frequency = L.noiseFreq;
                nz.scrollSpeed = 0.3f;
                nz.octaveCount = 1;
                nz.quality = ParticleSystemNoiseQuality.Low;
                nz.damping = true;
            }

            if (L.spin > 0f)
            {
                float r = L.spin * Mathf.Deg2Rad;
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                if (isSolid && !faces)
                {
                    rot.separateAxes = true;
                    rot.x = new ParticleSystem.MinMaxCurve(-r, r); rot.y = new ParticleSystem.MinMaxCurve(-r, r); rot.z = new ParticleSystem.MinMaxCurve(-r, r);
                }
                else rot.z = new ParticleSystem.MinMaxCurve(-r, r);
            }

            // solid meshes keep alpha for glow, so they leave by shrinking; billboards fade
            if (!isSolid)
            {
                var col = ps.colorOverLifetime;
                col.enabled = true;
                col.color = new ParticleSystem.MinMaxGradient(AlphaCurve(L.fade));
            }
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, SizeCurve(isSolid && L.grow == Grow.Shrink ? Grow.Pop : L.grow, isSolid));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.maxParticleSize = 0.5f;
            if (L.look == Look.Square)
            {
                rend.renderMode = ParticleSystemRenderMode.Billboard;
                rend.sharedMaterial = mote;
            }
            else if (L.look == Look.Streak)
            {
                rend.renderMode = ParticleSystemRenderMode.Stretch;
                rend.velocityScale = L.stretch;
                rend.lengthScale = L.length;
                rend.cameraVelocityScale = 0f;
                rend.sharedMaterial = mote;
            }
            else
            {
                rend.renderMode = ParticleSystemRenderMode.Mesh;
                rend.mesh = MeshFor(L.look, meshes);
                rend.alignment = faces ? ParticleSystemRenderSpace.View : ParticleSystemRenderSpace.World;
                bool flatShape = L.look == Look.Leaf || L.look == Look.Petal || L.look == Look.Heart || L.look == Look.Star;
                rend.sharedMaterial = flatShape ? flat : solid;
            }
        }

        // ================================================================== curves and colours

        static Gradient Palette(string hexes, float alpha)
        {
            string[] parts = hexes.Split(',');
            int n = Mathf.Min(parts.Length, 8);
            var keys = new GradientColorKey[n];
            for (int i = 0; i < n; i++)
            {
                ColorUtility.TryParseHtmlString("#" + parts[i].Trim(), out Color c);
                keys[i] = new GradientColorKey(c, n == 1 ? 0f : (i + 1f) / n);
            }
            var g = new Gradient { mode = GradientMode.Fixed };
            g.SetKeys(keys, new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha, 1f) });
            return g;
        }

        static Gradient AlphaCurve(Fade f)
        {
            GradientAlphaKey[] a;
            switch (f)
            {
                case Fade.Soft:
                    a = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) }; break;
                case Fade.Twinkle:
                    a = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.3f, 0.35f), new GradientAlphaKey(1f, 0.55f),
                                new GradientAlphaKey(0.25f, 0.75f), new GradientAlphaKey(0.8f, 0.88f), new GradientAlphaKey(0f, 1f) }; break;
                case Fade.Flicker:
                    a = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.1f, 0.12f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.15f, 0.4f),
                                new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0.2f, 0.7f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) }; break;
                default:   // Ember's: full, then out over the last 40 %
                    a = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) }; break;
            }
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, a);
            return g;
        }

        static AnimationCurve SizeCurve(Grow g, bool solid)
        {
            switch (g)
            {
                case Grow.Puff: return solid ? new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f))
                                              : new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.8f));
                case Grow.Pop: return new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, 1.15f), new Keyframe(0.25f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f));
                case Grow.Pulse: return new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f));
                case Grow.Hold: return new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f));
                default: return new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f));   // Ember's
            }
        }

        // ================================================================== materials

        static Material MoteMaterial()
        {
            string path = Gen + "/M_AuraMote.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            // the same plain see-through squares Ember's flames use (Checkpoints/Menu/M_MenuMote)
            var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Checkpoints/Menu/M_MenuMote.mat");
            m = src != null ? new Material(src) : new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material SolidMaterial(string name, float cull)
        {
            string path = Gen + "/" + name + ".mat";
            Shader sh = Shader.Find("Heroes/HeroPart");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetFloat("_Cull", cull);
            m.SetFloat("_Brightness", 1.15f);
            m.SetFloat("_Glow", 0.18f);
            m.SetFloat("_Rim", 0.35f);
            m.SetFloat("_Emission", 1.4f);
            m.SetFloat("_TopSharpness", 3f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================== meshes (all about -0.5..0.5, flat shaded)

        static Mesh MeshFor(Look look, Dictionary<Look, Mesh> cache)
        {
            if (cache.TryGetValue(look, out Mesh have)) return have;
            var b = new MeshBuild();
            switch (look)
            {
                case Look.Cube: b.Box(Vector3.one); break;
                case Look.Chip: b.Box(new Vector3(1f, 0.22f, 0.8f)); break;
                case Look.Bar: b.Box(new Vector3(0.3f, 1f, 0.3f)); break;
                case Look.Gem: b.Octahedron(0.36f, 0.5f); break;
                case Look.Bubble: b.Icosahedron(0.5f); break;
                case Look.Leaf: b.Folded(LeafOutline(), 0.08f); break;
                case Look.Petal: b.Folded(PetalOutline(), 0.1f); break;
                case Look.Heart: b.Fan(HeartOutline()); break;
                case Look.Star: b.Fan(StarOutline()); break;
            }
            Mesh mesh = b.ToMesh("AuraMesh_" + look);
            string path = MeshDir + "/AuraMesh_" + look + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) AssetDatabase.CreateAsset(mesh, path);
            else { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; EditorUtility.SetDirty(mesh); }
            cache[look] = mesh;
            return mesh;
        }

        static List<Vector2> LeafOutline()
        {
            var pts = new List<Vector2>();
            for (int i = 0; i <= 12; i++)   // pointed ellipse, tip at +y, stem at -y
            {
                float t = i / 12f * Mathf.PI * 2f;
                float y = Mathf.Cos(t) * 0.5f;
                float w = 0.24f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t)), 0.85f);
                pts.Add(new Vector2(Mathf.Sin(t) >= 0 ? w : -w, y));
            }
            pts.RemoveAt(pts.Count - 1);
            return pts;
        }

        static List<Vector2> PetalOutline()
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < 14; i++)    // teardrop: pointed tip at +y, round at -y
            {
                float t = i / 14f * Mathf.PI * 2f;
                float x = Mathf.Sin(t) * Mathf.Pow(Mathf.Sin(t * 0.5f), 1.2f) * 0.34f;
                float y = Mathf.Cos(t) * 0.5f;
                pts.Add(new Vector2(x, y));
            }
            return pts;
        }

        static List<Vector2> HeartOutline()
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < 24; i++)
            {
                float t = i / 24f * Mathf.PI * 2f;
                float x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                pts.Add(new Vector2(x / 34f, (y + 2.5f) / 34f));
            }
            return pts;
        }

        static List<Vector2> StarOutline()
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < 8; i++)   // four-point sparkle
            {
                float a = i / 8f * Mathf.PI * 2f + Mathf.PI * 0.5f;
                float r = i % 2 == 0 ? 0.5f : 0.12f;
                pts.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            return pts;
        }

        class MeshBuild
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector3> n = new List<Vector3>();
            readonly List<int> t = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 nn = Vector3.Cross(b - a, c - a).normalized;
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c);
                n.Add(nn); n.Add(nn); n.Add(nn);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(a, b, c); Tri(a, c, d); }

            public void Box(Vector3 s)
            {
                Vector3 h = s * 0.5f;
                Vector3 P(float x, float y, float z) => new Vector3(x * h.x, y * h.y, z * h.z);
                Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));      // +z
                Quad(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1));  // -z
                Quad(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1));      // +x
                Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1));  // -x
                Quad(P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1));      // +y
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1));  // -y
            }

            public void Octahedron(float w, float h)
            {
                Vector3 top = new Vector3(0, h, 0), bot = new Vector3(0, -h, 0);
                Vector3[] ring = { new Vector3(w, 0, 0), new Vector3(0, 0, w), new Vector3(-w, 0, 0), new Vector3(0, 0, -w) };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = ring[i], b = ring[(i + 1) % 4];
                    Tri(top, b, a);
                    Tri(bot, a, b);
                }
            }

            public void Icosahedron(float r)
            {
                float p = (1f + Mathf.Sqrt(5f)) * 0.5f;
                Vector3[] q =
                {
                    new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                    new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                    new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1),
                };
                for (int i = 0; i < q.Length; i++) q[i] = q[i].normalized * r;
                int[] f =
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
                };
                for (int i = 0; i < f.Length; i += 3)
                {
                    Vector3 a = q[f[i]], b = q[f[i + 1]], c = q[f[i + 2]];
                    // keep every face pointing out whatever the table's winding
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f) Tri(a, c, b); else Tri(a, b, c);
                }
            }

            /// <summary>A flat outline folded along its long (y) axis, edges lifted by `fold`: the halves catch the light differently.</summary>
            public void Folded(List<Vector2> o, float fold)
            {
                Vector3 c = Vector3.zero;
                foreach (Vector2 p in o) c += (Vector3)p;
                c /= o.Count;
                c.x = 0f;
                Vector3 Lift(Vector2 p) => new Vector3(p.x, p.y, Mathf.Abs(p.x) * fold / 0.25f);
                for (int i = 0; i < o.Count; i++) Tri(c, Lift(o[(i + 1) % o.Count]), Lift(o[i]));
            }

            public void Fan(List<Vector2> o)
            {
                Vector3 c = Vector3.zero;
                foreach (Vector2 p in o) c += (Vector3)p;
                c /= o.Count;
                for (int i = 0; i < o.Count; i++) Tri(c, o[(i + 1) % o.Count], o[i]);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static void Ensure(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int cut = path.LastIndexOf('/');
            Ensure(path.Substring(0, cut));
            AssetDatabase.CreateFolder(path.Substring(0, cut), path.Substring(cut + 1));
        }
    }
}
#endif
