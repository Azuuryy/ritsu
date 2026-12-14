// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Platform;
using osu.Framework.Input.Events;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Legacy;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Ranking.Arranged;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;
using osuTK.Input;

namespace osu.Game.Screens.InterfaceWorkshop
{
    public partial class WorkshopResultsLayoutEditor : WorkshopInterfaceEditor, IWorkshopPictureSource
    {
        private readonly WorkshopResultsEditor styles;
        private RitsuInterfaceEditSession? observedSession;
        private RitsuArrangedResults preview = null!;
        private Container canvas = null!;
        private WorkshopScreenSurround surround = null!;

        [Resolved]
        private RitsuInterfaceLayoutSet interfaces { get; set; } = null!;

        private IRulesetStore rulesets = null!;

        protected override RitsuInterfaceLayouts Layouts => interfaces.Results;

        public override string DefaultName => "Results";

        public override bool HasPlayfield => false;

        internal bool CanReset => Session is { ReloadPending: false, Draft: { } draft }
                                  && draft.Layers.Any(l => l.Elements.Count > 0) && !Comparing.Value && styles.CanArrange;

        public WorkshopResultsLayoutEditor(WorkshopResultsEditor styles)
        {
            this.styles = styles;
        }

        // Ritsu: the library's pictures of the blocks, and what takes them from the preview.
        private RitsuLibraryPictures pictures = null!;

        internal WorkshopComponentPhotographer Photographer { get; private set; } = null!;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            rulesets = parent.Get<IRulesetStore>();
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.Cache(pictures = new RitsuLibraryPictures(parent.Get<Storage>()));
            return dependencies;
        }

        IEnumerable<(string id, RitsuComponentVersion version)> IWorkshopPictureSource.WantedPictures
            => RitsuResultsBlocks.All.SelectMany(id => RitsuResultsBlocks.VersionsOf(id).Select(version => (id, version)));

        RitsuMainComponentSlot? IWorkshopPictureSource.PictureSlot(string id)
            => preview.IsLoaded ? preview.Slots.GetValueOrDefault(id) : null;

        Drawable? IWorkshopPictureSource.PictureSubject(RitsuMainComponentSlot slot, RitsuComponentVersion version) => preview.PictureSubject(slot, version);

        // The example score already shows everything.
        IDisposable? IWorkshopPictureSource.ShowPictureSample(string id) => null;

        protected override Drawable CreatePreview()
        {
            var ruleset = rulesets.GetRuleset(0)!.CreateInstance();
            var beatmap = new Beatmap
            {
                BeatmapInfo = new BeatmapInfo(ruleset.RulesetInfo, metadata: new BeatmapMetadata
                {
                    Title = "Example beatmap",
                    Artist = "Example artist",
                })
                {
                    DifficultyName = "Insane",
                    StarRating = 5.2,
                },
                HitObjects = Enumerable.Range(0, 96).Select(i => (HitObject)new ConvertHitCircle
                {
                    StartTime = 500 + i * 240,
                    Position = new Vector2(70 + 59 * (i % 7), 55 + 53 * (i / 7 % 6)),
                }).ToList(),
            };

            var playable = ruleset.CreateBeatmapConverter(beatmap).Convert();
            foreach (var hit in playable.HitObjects)
                hit.ApplyDefaults(playable.ControlPointInfo, playable.Difficulty);

            ScoreInfo exampleScore(string player, long total, int misses, double pp)
            {
                return new ScoreInfo(beatmap.BeatmapInfo, ruleset.RulesetInfo)
                {
                    User = new APIUser { Username = player },
                    Passed = true,
                    Rank = misses == 2 ? ScoreRank.A : ScoreRank.B,
                    PP = pp,
                    TotalScore = total,
                    Accuracy = (88 - misses + 8.0 / 3) / 96,
                    MaxCombo = 52 - misses,
                    Mods = new[] { ruleset.CreateModFromAcronym("HD")!, ruleset.CreateModFromAcronym("HR")! },
                    MaximumStatistics = new Dictionary<HitResult, int> { [HitResult.Great] = 96 },
                    Statistics = new Dictionary<HitResult, int> { [HitResult.Great] = 88 - misses, [HitResult.Ok] = 8, [HitResult.Miss] = misses },
                    HitEvents = playable.HitObjects.Select((hit, i) => new HitEvent(
                        i % 11 * 7 - 34, 1, i < misses ? HitResult.Miss : i < misses + 8 ? HitResult.Ok : HitResult.Great, hit, hit, null)).ToList(),
                };
            }

            var first = exampleScore("Example player", 865_400, 2, 214);
            preview = new RitsuArrangedResults(RitsuComponentVersion.Lazer, new Bindable<ScoreInfo>(first), new[]
            {
                first,
                exampleScore("Player two", 825_600, 4, 192),
                exampleScore("Player three", 720_200, 8, 151),
            })
            {
                PreviewBeatmap = playable,
                // Stand-ins for the real screen's buttons: the editor takes the clicks.
                Buttons = new Drawable[] { exampleButton("Watch replay"), exampleButton("Retry") },
            };

            return canvas = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.Both,
                FillMode = FillMode.Fit,
                FillAspectRatio = 16f / 9,
                AlwaysPresent = true,
                Children = new Drawable[]
                {
                    preview,
                    surround = new WorkshopScreenSurround { RelativeSizeAxes = Axes.Both },
                },
            };
        }

        private static Drawable exampleButton(string text) => new RoundedButton
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Width = 180,
            Text = text,
            Action = () => { },
        };

        protected override void LoadComplete()
        {
            base.LoadComplete();
            AddInternal(new BlockPicker(selectAt) { RelativeSizeAxes = Axes.Both, Depth = float.MinValue });
            Previewing.BindValueChanged(p => surround.ShowOutline = !p.NewValue, true);

            AddInternal(Photographer = new WorkshopComponentPhotographer(this, pictures) { RelativeSizeAxes = Axes.Both });

            // The library hides the preview, so the versions are switched behind it.
            ShowLibrary.BindValueChanged(_ =>
            {
                if (ShowLibrary.Value)
                    Photographer.Start();
                else
                    Photographer.Stop();
            }, true);
            styles.Style.BindValueChanged(_ => canvas.Alpha = styles.CanArrange ? 1 : 0, true);
        }

        protected override IEnumerable<SkinnableContainer> Targets()
            => AttachedPreview != null ? new[] { preview.Zone } : Array.Empty<SkinnableContainer>();

        protected override void Update()
        {
            base.Update();

            // The preview follows the style, and an undo which changes it.
            if (RitsuResultsBlocks.StartingPointFor(styles.Style.Value) is RitsuComponentVersion shown)
                preview.SetStart(shown);
            if (AttachedPreview != null || !preview.Zone.ComponentsLoaded || preview.Zone.InterfaceReloadScheduled)
                return;

            AttachTargets(preview);
            observedSession = Session;
            observedSession!.DraftChanged += restoreStyleFromDraft;
            var start = RitsuResultsBlocks.StartingPointFor(styles.Style.Value);
            if (start == null || observedSession.Draft?.StartingPoint != start)
                observedSession.Show(emptyDraft(start ?? RitsuComponentVersion.Stable));
        }

        internal void ChangeStyle(ResultsScreenStyle previous, ResultsScreenStyle next)
        {
            var start = RitsuResultsBlocks.StartingPointFor(next);
            var previousStart = RitsuResultsBlocks.StartingPointFor(previous);

            if (Session == null || start == previousStart)
                return;

            Comparing.Value = false;
            ShowLibrary.Value = false;

            if (start is RitsuComponentVersion supported)
            {
                if (Layouts.Store.Sets.Active.Results == previous && Layouts.Store.Active is { } saved && saved.StartingPoint == supported)
                {
                    SaveState();
                    SelectedComponents.Clear();
                    Session.Show(RitsuInterfaceEditSession.Clone(saved));
                }
                else
                    SetStartingPoint(supported);
            }
            else
                showEmptyDraft(RitsuComponentVersion.Stable);
        }

        public override bool SetStartingPoint(RitsuComponentVersion start)
        {
            if (Session == null || start != RitsuResultsBlocks.StartingPointFor(styles.Style.Value))
                return false;

            showEmptyDraft(start);
            return true;
        }

        private void showEmptyDraft(RitsuComponentVersion start)
        {
            SaveState();
            SelectedComponents.Clear();
            Session!.Show(emptyDraft(start));
        }

        private RitsuInterfaceVersion emptyDraft(RitsuComponentVersion start) => new RitsuInterfaceVersion
        {
            ID = Layouts.Store.ActiveID,
            Name = Layouts.Store.Sets.Active.Name,
            StartingPoint = start,
        };

        private void restoreStyleFromDraft()
        {
            var start = observedSession?.Draft?.StartingPoint;

            // A style without blocks shows an empty stable draft: that says nothing about the style.
            if (start == null || start == RitsuResultsBlocks.StartingPointFor(styles.Style.Value) || !styles.CanArrange && start == RitsuComponentVersion.Stable)
                return;

            styles.RestoreStyle(start == RitsuComponentVersion.Lazer ? ResultsScreenStyle.Default : ResultsScreenStyle.Legacy);
        }

        internal void ResetLayout()
        {
            if (CanReset)
                SetStartingPoint(RitsuResultsBlocks.StartingPointFor(styles.Style.Value)!.Value);
        }

        internal void ReloadSaved()
        {
            if (Session == null)
                return;

            stopObserving();
            Comparing.Value = false;
            Session.MarkEdited();
            Discard();
        }

        private void stopObserving()
        {
            if (observedSession != null)
                observedSession.DraftChanged -= restoreStyleFromDraft;

            observedSession = null;
        }

        public override void Stop()
        {
            // Null if the editor never loaded.
            Photographer?.Stop();
            stopObserving();
            base.Stop();
        }

        protected override void Dispose(bool isDisposing)
        {
            stopObserving();
            base.Dispose(isDisposing);
        }

        internal RitsuInterfaceVersion? LayoutToSave()
        {
            Session?.Capture();
            if (Session?.Draft is not { } draft || draft.StartingPoint is not RitsuComponentVersion start)
                return null;

            bool hasChanges = draft.Layers.Any(layer => layer.Readable().Any(e =>
            {
                string? id = RitsuMainComponent.StoredComponentID(e.info);
                if (id == null || !preview.Slots.TryGetValue(id, out var slot) || e.info.CreateInstance() is not RitsuMainComponent frame)
                    return false;

                bool atDefaultPlace = frame.FollowsDefault.Value == true || (frame.Anchor == Anchor.TopLeft && frame.Origin == Anchor.TopLeft
                    && Vector2.Distance(frame.Position, preview.Zone.ToLocalSpace(slot.DefaultScreenBounds.TopLeft)) < 0.1f);

                return layer.Hidden || layer.Locked || !atDefaultPlace || !slot.ShownByDefault.Value || frame.Version.Value != slot.Offered(start)
                       || frame.Opacity.Value != 1 || frame.Tint.Value != Colour4.White || frame.Scale != Vector2.One || frame.Rotation != 0;
            }));

            return hasChanges ? RitsuInterfaceEditSession.Clone(draft) : null;
        }

        private bool selectAt(Vector2 position)
        {
            if (!styles.CanArrange || Testing.Value || Comparing.Value || ShowLibrary.Value)
                return false;

            var slot = preview.Slots.Values.LastOrDefault(s => s.Driver == null && s.ShownByDefault.Value && s.DefaultScreenBounds.Contains(position));
            return slot != null && SetVersion(slot.ID, slot.Offered(slot.DefaultVersion.Value));
        }

        public override bool SetVersion(string componentID, RitsuComponentVersion version)
        {
            if (!styles.CanArrange
                || Session is not { ReloadPending: false } session || !CanPlace(out var target)
                || !target.ComponentsLoaded || !preview.Slots.TryGetValue(componentID, out var slot) || slot.PartOf(version) == null)
                return false;

            var frame = target.Components.OfType<RitsuMainComponent>().FirstOrDefault(f => f.ComponentID.Value == componentID);
            if (frame == null)
            {
                if (RitsuSongSelectFrames.StoredFrameIDs(session).Contains(componentID))
                    return false;

                frame = RitsuMainComponent.For(componentID, version);
                // A frame for what the screen already shows changes nothing: it is not an undo step, so selecting saves nothing.
                if (slot.ShownByDefault.Value && version == slot.Offered(slot.DefaultVersion.Value))
                    target.Add(frame);
                else
                {
                    BeginChange();
                    target.Add(frame);
                    EndChange();
                }
            }

            if (session.IsLocked(frame))
                return false;

            if (frame.Version.Value != version)
            {
                BeginChange();
                frame.Version.Value = version;
                frame.Scale = Vector2.One;
                frame.Rotation = 0;
                frame.ResetToDefaultPlace();
                EndChange();
            }

            SelectedComponents.Clear();
            SelectedComponents.Add(frame);
            return true;
        }

        protected override Drawable? CreateLibrary()
        {
            if (!styles.CanArrange || PlacementTarget is not SkinnableContainer target)
                return null;

            var entries = RitsuResultsBlocks.All.SelectMany(id => RitsuResultsBlocks.VersionsOf(id).Select(v => new MainComponentEntry(id, v))).ToArray();
            var library = new WorkshopComponentLibrary(target, entries);
            library.Picked += entry =>
            {
                if (entry is MainComponentEntry main)
                {
                    ShowLibrary.Value = false;
                    SetVersion(main.ComponentID, main.Version);
                }
            };
            return library;
        }

        protected override void UpdateLibrarySelection(Drawable drawable)
        {
            if (drawable is WorkshopComponentLibrary library)
                library.MarkedKey.Value = SelectedComponents.Count == 1 && SelectedComponents[0] is Drawable selected
                    ? WorkshopComponentLibrary.KeyOf(selected, null)
                    : null;
        }

        private partial class BlockPicker : CompositeDrawable
        {
            private readonly Func<Vector2, bool> select;

            public BlockPicker(Func<Vector2, bool> select)
            {
                this.select = select;
            }

            protected override bool OnClick(ClickEvent e) => e.Button == MouseButton.Left && select(e.ScreenSpaceMousePosition);
        }
    }
}
