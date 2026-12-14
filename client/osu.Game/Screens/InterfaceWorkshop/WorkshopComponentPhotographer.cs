// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Visualisation;
using osu.Game.Configuration;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// Ritsu: takes the library's missing or outdated component pictures from the workshop's preview (part 2c). One version at a time is
    /// shown where the screen puts it, captured alone on a transparent background, and given back. It runs only while the library hides the
    /// preview, and touches neither the draft nor the game.
    /// </summary>
    internal partial class WorkshopComponentPhotographer : CompositeDrawable
    {
        /// <summary>Captures one drawable alone: gives the drawable doing it, to be added to the tree, and calls back with the image or null.</summary>
        public Func<Drawable, Action<Image<Rgba32>?>, Drawable> Capture;

        /// <summary>How long a version is shown before it is captured, so it is built and its fades are over.</summary>
        public double SettleTime = 800;

        /// <summary>After this long without an image, the version is left for the next time.</summary>
        public double Timeout = 3000;

        /// <summary>Whether pictures are still being taken.</summary>
        public bool Running => queue.Count > 0 || job != null;

        private readonly IWorkshopPictureSource preview;
        private readonly RitsuLibraryPictures pictures;
        private readonly Queue<(string id, RitsuComponentVersion version)> queue = new Queue<(string, RitsuComponentVersion)>();

        private Job? job;

        [Resolved]
        private OsuGameBase game { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private IRenderer renderer { get; set; } = null!;

        public WorkshopComponentPhotographer(IWorkshopPictureSource preview, RitsuLibraryPictures pictures)
        {
            this.preview = preview;
            this.pictures = pictures;

            Capture = (target, received) => new DrawableScreenshotter(target, image => received(straighten(image)));
        }

        public void Start()
        {
            if (Running)
                return;

            foreach (var wanted in preview.WantedPictures)
                queue.Enqueue(wanted);
        }

        /// <summary>Stops and puts the preview back; what is left is taken the next time.</summary>
        public void Stop()
        {
            queue.Clear();
            finish();
        }

        protected override void Update()
        {
            base.Update();

            if (job == null)
            {
                next();
                return;
            }

            job.Elapsed += Time.Elapsed;

            if (job.Elapsed >= Timeout)
            {
                finish();
                return;
            }

            if (job.Capturing || job.Elapsed < SettleTime)
                return;

            if (preview.PictureSubject(job.Slot, job.Version) is not { IsLoaded: true, IsPresent: true } subject)
                return;

            var taking = job;
            taking.Capturing = true;

            // The capture may answer while the draw nodes are being made: the answer waits for the next update.
            AddInternal(Capture(subject, image => Schedule(() => receive(taking, image))));
        }

        private void next()
        {
            if (!queue.TryDequeue(out var wanted) || preview.PictureSlot(wanted.id) is not RitsuMainComponentSlot slot)
                return;

            Guid? skin = null;
            string key;

            if (wanted.version == RitsuComponentVersion.Stable)
            {
                var info = skins.CurrentSkinInfo.Value;
                skin = info.ID;
                key = RitsuLibraryPictures.KeyOf(info.PerformRead(s => s.Hash), JsonConvert.SerializeObject(skins.RetouchStore.Load(info.ID)));
            }
            else
                key = lazerKey();

            if (pictures.IsCurrent(wanted.id, wanted.version, skin, key))
                return;

            job = new Job(slot, wanted.version, skin, key, slot.Photograph(wanted.version), preview.ShowPictureSample(wanted.id));
        }

        // A local build keeps its version number, so the executable's hash says which build drew the picture.
        private string lazerKey() => RitsuLibraryPictures.KeyOf(
            game.VersionHash,
            config.Get<bool>(OsuSetting.CustomUIHueEnabled),
            config.Get<float>(OsuSetting.CustomUIHue),
            config.Get<bool>(OsuSetting.CustomUIHueApplyToMenu),
            config.Get<bool>(OsuSetting.CustomUIHueApplyToOverlays),
            config.Get<bool>(OsuSetting.CustomUIHueApplyToSettingsPanel),
            config.Get<bool>(OsuSetting.CustomUIAccentEnabled),
            config.Get<float>(OsuSetting.CustomUIAccentHue),
            config.Get<bool>(OsuSetting.CustomUIAccentUnlocked));

        private void receive(Job taken, Image<Rgba32>? image)
        {
            using (image)
            {
                // Stopped or timed out in the meantime.
                if (job != taken)
                    return;

                // A g0v0 block covers the whole screen and draws a part of it: its picture is that part.
                if (image != null && (taken.Version != RitsuComponentVersion.G0v0 || CropToDrawn(image)))
                {
                    try
                    {
                        pictures.Save(taken.Slot.ID, taken.Version, taken.Skin, taken.Key, image);
                    }
                    catch (Exception e)
                    {
                        osu.Framework.Logging.Logger.Error(e, "Ritsu: could not keep a library picture.");
                    }
                }

                finish();
            }
        }

        /// <summary>Cuts the image down to what is drawn on it, or returns false if nothing is.</summary>
        internal static bool CropToDrawn(Image<Rgba32> image)
        {
            int left = image.Width, top = image.Height, right = -1, bottom = -1;

            image.ProcessPixelRows(rows =>
            {
                for (int y = 0; y < rows.Height; y++)
                {
                    var row = rows.GetRowSpan(y);

                    for (int x = 0; x < row.Length; x++)
                    {
                        if (row[x].A == 0)
                            continue;

                        left = Math.Min(left, x);
                        right = Math.Max(right, x);
                        top = Math.Min(top, y);
                        bottom = y;
                    }
                }
            });

            if (right < 0)
                return false;

            image.Mutate(context => context.Crop(new Rectangle(left, top, right - left + 1, bottom - top + 1)));
            return true;
        }

        private void finish()
        {
            job?.Mods?.Dispose();
            job?.Shown.Dispose();
            job = null;
        }

        /// <summary>
        /// The capture's image as a picture: upright, with straight alpha. Drawing on a transparent buffer leaves the colours multiplied by
        /// their alpha, and renderers whose textures start at the bottom give them upside down.
        /// </summary>
        private Image<Rgba32>? straighten(Image<Rgba32>? image)
        {
            if (image == null)
                return null;

            if (!renderer.IsUvOriginTopLeft)
                image.Mutate(context => context.Flip(FlipMode.Vertical));

            image.ProcessPixelRows(rows =>
            {
                for (int y = 0; y < rows.Height; y++)
                {
                    foreach (ref var pixel in rows.GetRowSpan(y))
                    {
                        if (pixel.A is 0 or 255)
                            continue;

                        pixel.R = (byte)Math.Min(255, pixel.R * 255 / pixel.A);
                        pixel.G = (byte)Math.Min(255, pixel.G * 255 / pixel.A);
                        pixel.B = (byte)Math.Min(255, pixel.B * 255 / pixel.A);
                    }
                }
            });

            return image;
        }

        private class Job
        {
            public readonly RitsuMainComponentSlot Slot;
            public readonly RitsuComponentVersion Version;
            public readonly Guid? Skin;
            public readonly string Key;
            public readonly IDisposable Shown;
            public readonly IDisposable? Mods;

            public double Elapsed;
            public bool Capturing;

            public Job(RitsuMainComponentSlot slot, RitsuComponentVersion version, Guid? skin, string key, IDisposable shown, IDisposable? mods)
            {
                Slot = slot;
                Version = version;
                Skin = skin;
                Key = key;
                Shown = shown;
                Mods = mods;
            }
        }
    }
}
