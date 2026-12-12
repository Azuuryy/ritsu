// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Rendering.Vertices;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Shaders.Types;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.Visualisation;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Framework.Timing;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Graphics;
using osuTK.Graphics.ES30;

namespace osu.Game.Rulesets.Osu.UI.Cursor
{
    [DrawVisualiserHidden]
    public partial class CursorTrail : Drawable, IRequireHighFrequencyMousePosition
    {
        internal const int MAX_SPRITES = 2048;

        private const int max_sprites = MAX_SPRITES;

        /// <summary>
        /// An exponentiating factor to ease the trail fade.
        /// </summary>
        protected virtual float FadeExponent => 1.7f;

        /// <summary>
        /// The scale used on creation of a new trail part.
        /// </summary>
        public Vector2 NewPartScale { get; set; } = Vector2.One;

        /// <summary>
        /// The rotation (in degrees) to apply to trail parts when <see cref="AllowPartRotation"/> is <c>true</c>.
        /// </summary>
        public float PartRotation { get; set; }

        /// <summary>
        /// Whether to rotate trail parts based on the value of <see cref="PartRotation"/>.
        /// </summary>
        protected bool AllowPartRotation { get; set; }

        private Vector2 cursorScale = Vector2.One;

        public Vector2 CursorScale
        {
            get => cursorScale;
            set
            {
                cursorScale = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        /// <summary>
        /// The trail part texture origin.
        /// </summary>
        protected Anchor TrailOrigin
        {
            get => trailOrigin;
            set
            {
                trailOrigin = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        private readonly TrailPart[] parts = new TrailPart[max_sprites];
        private Anchor trailOrigin = Anchor.Centre;
        private int currentIndex;

        // The live parts are the ring from tailIndex, activeCount long: parts are added in time order, so the oldest is at the tail.
        private int tailIndex;
        private int activeCount;
        private bool hadActiveParts;
        private IShader shader;

        // Ritsu: used instead of shader while a retouched trail colour applies, so the colour replaces the texture's hue.
        private IShader recolourShader;
        private bool recolour;

        private double timeOffset;
        private float time;

        public CursorTrail()
        {
            // as we are currently very dependent on having a running clock, let's make our own clock for the time being.
            Clock = new FramedClock();

            RelativeSizeAxes = Axes.Both;

            for (int i = 0; i < max_sprites; i++)
            {
                // -1 signals that the part is unusable, and should not be drawn
                parts[i].InvalidationID = -1;
            }
        }

        [BackgroundDependencyLoader]
        private void load(IRenderer renderer, ShaderManager shaders)
        {
            texture ??= renderer.WhitePixel;
            shader = shaders.Load(@"CursorTrail", FragmentShaderDescriptor.TEXTURE);
            recolourShader = shaders.Load(@"CursorTrail", @"RitsuRecolourTexture");
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            resetTime();
        }

        private Texture texture;

        public Texture Texture
        {
            get => texture;
            set
            {
                if (texture == value)
                    return;

                texture = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        /// <summary>
        /// The amount of time to fade the cursor trail pieces.
        /// </summary>
        protected virtual double FadeDuration => 300;

        /// <summary>
        /// Ritsu: multiplier applied to <see cref="FadeDuration"/>, from the retouched trail length (Skin Workshop).
        /// </summary>
        protected float FadeDurationMultiplier { get; set; } = 1;

        /// <summary>
        /// Ritsu: the fade duration actually used, <see cref="FadeDuration"/> times <see cref="FadeDurationMultiplier"/>.
        /// </summary>
        public double EffectiveFadeDuration => FadeDuration * FadeDurationMultiplier;

        /// <summary>Ritsu: the Skin Workshop trail density, a multiplier of how often parts appear (1 unless retouched).</summary>
        public float Density { get; private set; } = 1;

        /// <summary>Ritsu: the Skin Workshop trail width, a multiplier of each part's size (1 unless retouched).</summary>
        public float PartWidth { get; private set; } = 1;

#nullable enable annotations
        // Ritsu: the Skin Workshop gradient sampled from the newest trail part to the fully faded tail.
        internal RitsuColour? Gradient { get; private set; }
#nullable disable annotations

        /// <summary>
        /// Ritsu: reads the retouched trail length and colour from <paramref name="skin"/>. Without retouches, nothing changes.
        /// </summary>
        protected void ApplyRetouches(ISkin skin)
        {
            // Clamped here too: a draft from the workshop preview never goes through SkinRetouches.Clamp, and 0 would divide by zero.
            FadeDurationMultiplier = SkinRetouches.Clamp(skin.GetConfig<RitsuSkinSetting, float>(RitsuSkinSetting.CursorTrailLength)?.Value ?? 1, SkinRetouches.CURSOR_TRAIL_LENGTH);
            Density = SkinRetouches.Clamp(skin.GetConfig<RitsuSkinSetting, float>(RitsuSkinSetting.CursorTrailDensity)?.Value ?? 1, SkinRetouches.CURSOR_TRAIL_DENSITY);
            PartWidth = SkinRetouches.Clamp(skin.GetConfig<RitsuSkinSetting, float>(RitsuSkinSetting.CursorTrailWidth)?.Value ?? 1, SkinRetouches.CURSOR_TRAIL_WIDTH);

            Gradient = skin.GetRitsuColour(RitsuColourElement.CursorTrail) is { Kind: RitsuColourKind.Gradient } gradient ? gradient : null;
            var trailColour = skin.GetConfig<RitsuSkinSetting, Color4>(RitsuSkinSetting.CursorTrailColour)?.Value;

            recolour = Gradient is not null || trailColour.HasValue;

            if (Gradient is not null)
                Colour = Color4.White;
            else if (trailColour.HasValue)
                Colour = trailColour.Value;
        }

        /// <summary>
        /// The colour of a trail part: the gradient's first stop at birth, its last stop at <paramref name="oldest"/>, the life left to the
        /// oldest part shown (0 unless every slot is taken and the trail is cut before its parts fade).
        /// </summary>
        internal static Color4 PartColour(RitsuColour gradient, float partTime, float fadeClock, float oldest = 0)
        {
            float age = 1 - Math.Clamp(partTime - fadeClock, 0, 1);
            return gradient.At(Math.Clamp(age / Math.Max(1 - oldest, 1e-4f), 0, 1));
        }

        /// <summary>
        /// The life left to the oldest part shown when every slot holds a live part (the trail is cut before its parts fade), so the gradient
        /// still reaches its last stop; 0 otherwise.
        /// </summary>
        internal static float OldestRemaining(TrailPart[] parts, float fadeClock) => OldestRemaining(parts, parts.Length, fadeClock);

        /// <summary>
        /// As <see cref="OldestRemaining(TrailPart[], float)"/>, but only the first <paramref name="count"/> parts are the live ones.
        /// </summary>
        internal static float OldestRemaining(TrailPart[] parts, int count, float fadeClock)
        {
            // a slot outside the live parts is empty, so every slot is only live when the count covers the whole ring.
            if (count < parts.Length)
                return 0;

            float oldest = 1;

            for (int i = 0; i < count; i++)
            {
                var part = parts[i];

                if (part.InvalidationID == -1 || fadeClock - part.Time >= 1)
                    return 0;

                oldest = Math.Min(oldest, part.Time - fadeClock);
            }

            return Math.Clamp(oldest, 0, 1);
        }

        public override bool IsPresent => true;

        protected override void Update()
        {
            base.Update();

            const int fade_clock_reset_threshold = 1000000;

            // Ritsu: the retouched trail length scales the fade.
            time = (float)((Time.Current - timeOffset) / EffectiveFadeDuration);
            if (time > fade_clock_reset_threshold)
                resetTime();

            // drop the parts that have faded from the tail, so that only live parts are copied and drawn.
            while (activeCount > 0 && (parts[tailIndex].InvalidationID == -1 || time - parts[tailIndex].Time >= 1))
            {
                tailIndex = (tailIndex + 1) % max_sprites;
                activeCount--;
            }

            // the draw node is refreshed while parts are live, and once more when the last of them fades.
            if (activeCount > 0 || hadActiveParts)
            {
                Invalidate(Invalidation.DrawNode);
                hadActiveParts = activeCount > 0;
            }
        }

        private void resetTime()
        {
            for (int i = 0; i < parts.Length; ++i)
            {
                parts[i].Time -= time;

                if (parts[i].InvalidationID != -1)
                    ++parts[i].InvalidationID;
            }

            time = 0;
            timeOffset = Time.Current;
        }

        /// <summary>
        /// Whether to interpolate mouse movements and add trail pieces at intermediate points.
        /// </summary>
        protected virtual bool InterpolateMovements => true;

        protected virtual float IntervalMultiplier => 1.0f;
        protected virtual bool AvoidDrawingNearCursor => false;

        private Vector2? lastPosition;
        private readonly InputResampler resampler = new InputResampler();

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => true;

        protected override bool OnMouseMove(MouseMoveEvent e)
        {
            AddTrail(e.ScreenSpaceMousePosition);
            return base.OnMouseMove(e);
        }

        protected void AddTrail(Vector2 position)
        {
            position = ToLocalSpace(position);

            if (InterpolateMovements)
            {
                if (!lastPosition.HasValue)
                {
                    lastPosition = position;
                    resampler.AddPosition(lastPosition.Value);
                    return;
                }

                foreach (Vector2 pos2 in resampler.AddPosition(position))
                {
                    Trace.Assert(lastPosition.HasValue);

                    Vector2 pos1 = lastPosition.Value;
                    Vector2 diff = pos2 - pos1;
                    float distance = diff.Length;
                    Vector2 direction = diff / distance;

                    // Ritsu: parts closer than a pixel add nothing visible, so a very high density stops there.
                    float interval = Math.Max(Texture.DisplayWidth * CursorScale.X / 2.5f * IntervalMultiplier / Density, 1);
                    float stopAt = distance - (AvoidDrawingNearCursor ? interval : 0);

                    for (float d = interval; d < stopAt; d += interval)
                    {
                        lastPosition = pos1 + direction * d;
                        addPart(lastPosition.Value);
                    }
                }
            }
            else
            {
                lastPosition = position;
                addPart(lastPosition.Value);
            }
        }

        private void addPart(Vector2 localSpacePosition)
        {
            parts[currentIndex].Position = localSpacePosition;
            parts[currentIndex].Time = time + 1;
            parts[currentIndex].Scale = NewPartScale * PartWidth;
            ++parts[currentIndex].InvalidationID;

            currentIndex = (currentIndex + 1) % max_sprites;

            // a full ring reuses its oldest slot, which is now the one after the new part; otherwise the live parts grow by one.
            if (activeCount == max_sprites)
                tailIndex = currentIndex;
            else
                activeCount++;
        }

        protected override DrawNode CreateDrawNode() => new TrailDrawNode(this);

        internal struct TrailPart
        {
            public Vector2 Position;
            public float Time;
            public Vector2 Scale;
            public long InvalidationID;
        }

        private class TrailDrawNode : DrawNode
        {
            protected new CursorTrail Source => (CursorTrail)base.Source;

            private IShader shader;
            private Texture texture;
            private RitsuColour gradient;

            private float time;
            private float fadeExponent;
            private float angle;
            private Vector2 cursorScale;

            private readonly TrailPart[] parts = new TrailPart[max_sprites];
            private int activeCount;
            private Vector2 originPosition;

            private IVertexBatch<TexturedTrailVertex> vertexBatch;

            public TrailDrawNode(CursorTrail source)
                : base(source)
            {
            }

            public override void ApplyState()
            {
                base.ApplyState();

                shader = Source.recolour ? Source.recolourShader : Source.shader;
                texture = Source.texture;
                gradient = Source.Gradient;
                time = Source.time;
                fadeExponent = Source.FadeExponent;
                angle = Source.AllowPartRotation ? float.DegreesToRadians(Source.PartRotation) : 0;
                cursorScale = Source.cursorScale;

                originPosition = Vector2.Zero;

                if (Source.TrailOrigin.HasFlag(Anchor.x1))
                    originPosition.X = 0.5f;
                else if (Source.TrailOrigin.HasFlag(Anchor.x2))
                    originPosition.X = 1f;

                if (Source.TrailOrigin.HasFlag(Anchor.y1))
                    originPosition.Y = 0.5f;
                else if (Source.TrailOrigin.HasFlag(Anchor.y2))
                    originPosition.Y = 1f;

                // only the live parts are copied, from the tail, wrapping around the ring.
                int count = Source.activeCount;
                activeCount = count;

                if (count > 0)
                {
                    int start = Source.tailIndex;
                    int firstChunk = Math.Min(count, max_sprites - start);
                    Array.Copy(Source.parts, start, parts, 0, firstChunk);

                    int remaining = count - firstChunk;
                    if (remaining > 0)
                        Array.Copy(Source.parts, 0, parts, firstChunk, remaining);
                }
            }

            private IUniformBuffer<CursorTrailParameters> cursorTrailParameters;

            protected override void Draw(IRenderer renderer)
            {
                base.Draw(renderer);

                if (activeCount == 0)
                    return;

                vertexBatch ??= renderer.CreateQuadBatch<TexturedTrailVertex>(max_sprites, 1);

                cursorTrailParameters ??= renderer.CreateUniformBuffer<CursorTrailParameters>();
                cursorTrailParameters.Data = cursorTrailParameters.Data with
                {
                    FadeClock = time,
                    FadeExponent = fadeExponent
                };

                shader.Bind();
                shader.BindUniformBlock("m_CursorTrailParameters", cursorTrailParameters);

                texture.Bind();

                RectangleF textureRect = texture.GetTextureRect();

                renderer.PushLocalMatrix(DrawInfo.Matrix);

                float sin = MathF.Sin(angle);
                float cos = MathF.Cos(angle);

                var drawColour = DrawColourInfo.Colour;
                var corners = (drawColour.BottomLeft.Linear, drawColour.BottomRight.Linear, drawColour.TopRight.Linear, drawColour.TopLeft.Linear);

                // Ritsu: a trail cut before its parts fade still ends on the gradient's last stop.
                float oldest = gradient is null ? 0 : OldestRemaining(parts, activeCount, time);

                for (int i = 0; i < activeCount; i++)
                {
                    var part = parts[i];

                    if (part.InvalidationID == -1)
                        continue;

                    if (time - part.Time >= 1)
                        continue;

                    var (bottomLeft, bottomRight, topRight, topLeft) = corners;

                    if (gradient is RitsuColour trailGradient)
                    {
                        Color4 tint = PartColour(trailGradient, part.Time, time, oldest).ToLinear();
                        bottomLeft = Color4Extensions.Multiply(bottomLeft, tint);
                        bottomRight = Color4Extensions.Multiply(bottomRight, tint);
                        topRight = Color4Extensions.Multiply(topRight, tint);
                        topLeft = Color4Extensions.Multiply(topLeft, tint);
                    }

                    vertexBatch.Add(new TexturedTrailVertex
                    {
                        Position = rotateAround(
                            new Vector2(
                                part.Position.X - texture.DisplayWidth * originPosition.X * part.Scale.X * cursorScale.X,
                                part.Position.Y + texture.DisplayHeight * (1 - originPosition.Y) * part.Scale.Y * cursorScale.Y),
                            part.Position, sin, cos),
                        TexturePosition = textureRect.BottomLeft,
                        TextureRect = new Vector4(0, 0, 1, 1),
                        Colour = bottomLeft,
                        Time = part.Time
                    });

                    vertexBatch.Add(new TexturedTrailVertex
                    {
                        Position = rotateAround(
                            new Vector2(
                                part.Position.X + texture.DisplayWidth * (1 - originPosition.X) * part.Scale.X * cursorScale.X,
                                part.Position.Y + texture.DisplayHeight * (1 - originPosition.Y) * part.Scale.Y * cursorScale.Y),
                            part.Position, sin, cos),
                        TexturePosition = textureRect.BottomRight,
                        TextureRect = new Vector4(0, 0, 1, 1),
                        Colour = bottomRight,
                        Time = part.Time
                    });

                    vertexBatch.Add(new TexturedTrailVertex
                    {
                        Position = rotateAround(
                            new Vector2(
                                part.Position.X + texture.DisplayWidth * (1 - originPosition.X) * part.Scale.X * cursorScale.X,
                                part.Position.Y - texture.DisplayHeight * originPosition.Y * part.Scale.Y * cursorScale.Y),
                            part.Position, sin, cos),
                        TexturePosition = textureRect.TopRight,
                        TextureRect = new Vector4(0, 0, 1, 1),
                        Colour = topRight,
                        Time = part.Time
                    });

                    vertexBatch.Add(new TexturedTrailVertex
                    {
                        Position = rotateAround(
                            new Vector2(
                                part.Position.X - texture.DisplayWidth * originPosition.X * part.Scale.X * cursorScale.X,
                                part.Position.Y - texture.DisplayHeight * originPosition.Y * part.Scale.Y * cursorScale.Y),
                            part.Position, sin, cos),
                        TexturePosition = textureRect.TopLeft,
                        TextureRect = new Vector4(0, 0, 1, 1),
                        Colour = topLeft,
                        Time = part.Time
                    });
                }

                renderer.PopLocalMatrix();

                vertexBatch.Draw();
                shader.Unbind();
            }

            private static Vector2 rotateAround(Vector2 input, Vector2 origin, float sin, float cos)
            {
                float xTranslated = input.X - origin.X;
                float yTranslated = input.Y - origin.Y;

                return new Vector2(xTranslated * cos - yTranslated * sin, xTranslated * sin + yTranslated * cos) + origin;
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);

                vertexBatch?.Dispose();
                cursorTrailParameters?.Dispose();
            }

            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            private record struct CursorTrailParameters
            {
                public UniformFloat FadeClock;
                public UniformFloat FadeExponent;
                private readonly UniformPadding8 pad1;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TexturedTrailVertex : IEquatable<TexturedTrailVertex>, IVertex
        {
            [VertexMember(2, VertexAttribPointerType.Float)]
            public Vector2 Position;

            [VertexMember(4, VertexAttribPointerType.Float)]
            public Color4 Colour;

            [VertexMember(2, VertexAttribPointerType.Float)]
            public Vector2 TexturePosition;

            [VertexMember(4, VertexAttribPointerType.Float)]
            public Vector4 TextureRect;

            [VertexMember(1, VertexAttribPointerType.Float)]
            public float Time;

            public bool Equals(TexturedTrailVertex other)
            {
                return Position.Equals(other.Position)
                       && TexturePosition.Equals(other.TexturePosition)
                       && Colour.Equals(other.Colour)
                       && Time.Equals(other.Time);
            }
        }
    }
}
