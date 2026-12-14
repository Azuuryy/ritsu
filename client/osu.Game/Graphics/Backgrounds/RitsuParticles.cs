// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Utils;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Graphics.Backgrounds
{
    /// <summary>
    /// Ritsu: slow particles drawn over a main menu background: rising bubbles, rising triangles and shooting stars.
    /// Positions are in pixels of this drawable, which fills its parent. It moves only while it is updated, so a background
    /// with animation off never creates one.
    /// </summary>
    public partial class RitsuParticles : CompositeDrawable
    {
        [Flags]
        public enum Kinds
        {
            None = 0,
            Bubbles = 1,
            Triangles = 2,
            ShootingStars = 4,
        }

        private const int bubble_count = 16;
        private const int triangle_count = 18;
        private const int max_streaks = 4;

        private static readonly Color4 blue = Color4Extensions.FromHex(@"8fc0fb");
        private static readonly Color4 lilac = Color4Extensions.FromHex(@"cdb0fb");

        private readonly Kinds kinds;
        private readonly List<Mote> motes = new List<Mote>();
        private readonly List<Streak> streaks = new List<Streak>();
        private double streakCountdown;
        private float time;

        public RitsuParticles(Kinds kinds)
        {
            this.kinds = kinds;

            RelativeSizeAxes = Axes.Both;
            Masking = true;

            if ((kinds & Kinds.Bubbles) != 0)
            {
                for (int i = 0; i < bubble_count; i++)
                {
                    float diameter = RNG.NextSingle(14, 70);

                    addMote(new Circle
                    {
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.Centre,
                        Size = new Vector2(diameter),
                        Colour = pickColour(RNG.NextSingle(0.12f, 0.3f)),
                    }, RNG.NextSingle(0.02f, 0.06f));
                }
            }

            if ((kinds & Kinds.Triangles) != 0)
            {
                for (int i = 0; i < triangle_count; i++)
                {
                    float size = RNG.NextSingle(30, 120);

                    addMote(new osu.Framework.Graphics.Shapes.Triangle
                    {
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.Centre,
                        // An equilateral triangle: its height is the side times the square root of three over two.
                        Size = new Vector2(size, size * MathF.Sqrt(3) / 2),
                        Colour = pickColour(RNG.NextSingle(0.08f, 0.2f)),
                    }, RNG.NextSingle(0.02f, 0.06f));
                }
            }

            streakCountdown = RNG.NextSingle(0.6f, 2f);
        }

        protected override void Update()
        {
            base.Update();

            if (DrawWidth <= 0 || DrawHeight <= 0)
                return;

            float seconds = (float)Math.Min(Time.Elapsed, 100) / 1000;
            time += seconds;

            foreach (var mote in motes)
                updateMote(mote, seconds);

            if ((kinds & Kinds.ShootingStars) != 0)
                updateStreaks(seconds);
        }

        private void addMote(Drawable drawable, float rise)
        {
            var mote = new Mote
            {
                Drawable = drawable,
                X = RNG.NextSingle(),
                Y = RNG.NextSingle(),
                Rise = rise,
                Phase = RNG.NextSingle(MathF.PI * 2),
            };

            motes.Add(mote);
            AddInternal(drawable);
        }

        private void updateMote(Mote mote, float seconds)
        {
            mote.Y -= mote.Rise * seconds;

            // Once it has risen above the top, it returns from below at a new place.
            float extent = mote.Drawable.Height / 2 / DrawHeight;

            if (mote.Y < -extent)
            {
                mote.Y = 1 + extent;
                mote.X = RNG.NextSingle();
            }

            float x = mote.X + 0.01f * MathF.Sin(mote.Phase + time * 0.5f);
            mote.Drawable.Position = new Vector2(x * DrawWidth, mote.Y * DrawHeight);
        }

        private void updateStreaks(float seconds)
        {
            streakCountdown -= seconds;

            if (streakCountdown <= 0)
            {
                if (streaks.Count < max_streaks)
                    spawnStreak();

                streakCountdown = RNG.NextSingle(0.6f, 2f);
            }

            for (int i = streaks.Count - 1; i >= 0; i--)
            {
                var streak = streaks[i];

                streak.Age += seconds;
                streak.Position += streak.Velocity * seconds;
                streak.Box.Position = streak.Position;
                streak.Box.Alpha = (float)Math.Clamp(1 - streak.Age / streak.Life, 0, 1);

                if (streak.Age >= streak.Life || streak.Position.Y > DrawHeight || streak.Position.X < -streak.Box.Width)
                {
                    streak.Box.Expire();
                    streaks.RemoveAt(i);
                }
            }
        }

        private void spawnStreak()
        {
            // The streak lies along its own x axis, tilted 30 degrees up to the right; it travels down-left along that axis.
            const float angle = -MathF.PI / 6;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));

            var box = new Box
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.Centre,
                Size = new Vector2(RNG.NextSingle(160, 420), RNG.NextSingle(2, 4)),
                Rotation = -30,
                // The bright end leads, so it is on the left, the end it moves towards; the tail fades to transparent on the right.
                Colour = ColourInfo.GradientHorizontal(Color4.White, pickColour(0)),
            };

            var streak = new Streak
            {
                Box = box,
                Position = new Vector2(RNG.NextSingle(0.2f, 1f) * DrawWidth, RNG.NextSingle(0f, 0.6f) * DrawHeight),
                Velocity = -direction * RNG.NextSingle(900, 1400),
                Life = RNG.NextSingle(0.9f, 1.5f),
            };

            streaks.Add(streak);
            AddInternal(box);
        }

        private static Color4 pickColour(float alpha) => (RNG.Next(2) == 0 ? blue : lilac).Opacity(alpha);

        private sealed class Mote
        {
            public Drawable Drawable = null!;

            /// <summary>Fraction of the width.</summary>
            public float X;

            /// <summary>Fraction of the height, from the top.</summary>
            public float Y;

            /// <summary>Fractions of the height per second.</summary>
            public float Rise;

            public float Phase;
        }

        private sealed class Streak
        {
            public Box Box = null!;
            public Vector2 Position;
            public Vector2 Velocity;
            public double Age;
            public double Life;
        }
    }
}
