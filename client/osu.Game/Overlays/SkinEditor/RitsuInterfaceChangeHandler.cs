// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Framework.Bindables;
using osu.Game.Screens.Edit;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Overlays.SkinEditor
{
    /// <summary>
    /// Ritsu: undo and redo for an interface version as a whole, all its zones and layers.
    /// </summary>
    public partial class RitsuInterfaceChangeHandler : EditorChangeHandler
    {
        private readonly RitsuInterfaceEditSession session;
        private readonly List<BindableList<ISerialisableDrawable>> components = new List<BindableList<ISerialisableDrawable>>();

        public RitsuInterfaceChangeHandler(RitsuInterfaceEditSession session, IEnumerable<SkinnableContainer> targets)
        {
            this.session = session;

            foreach (var target in targets.Where(t => session.ZoneFor(t) != null))
            {
                var list = new BindableList<ISerialisableDrawable> { BindTarget = target.Components };
                // Rebuilding the zones from the draft also changes these lists; that is not an edit.
                list.BindCollectionChanged((_, _) =>
                {
                    if (!session.ReloadPending && target.ComponentsLoaded)
                        SaveState();
                });
                components.Add(list);
            }

            session.DraftChanged += onDraftChanged;
            session.Reloaded += onReloaded;
            SaveState();
        }

        private bool restoring;

        // After an edit to the layers, the rebuilt zones are the new state; after an undo or redo, the restored state is already stored.
        private void onReloaded()
        {
            if (restoring)
                restoring = false;
            else
                SaveState();
        }

        private void onDraftChanged()
        {
            if (!session.ReloadPending)
                SaveState();
        }

        protected override void WriteCurrentStateToStream(MemoryStream stream)
        {
            session.Capture();

            if (session.Draft is not RitsuInterfaceVersion draft)
                return;

            var state = JObject.FromObject(draft);
            state.Remove(nameof(RitsuInterfaceVersion.ID));
            state.Remove(nameof(RitsuInterfaceVersion.Name));
            stream.Write(Encoding.UTF8.GetBytes(state.ToString(Formatting.None)));
        }

        protected override void ApplyStateChange(byte[] previousState, byte[] newState)
        {
            if (newState.Length == 0)
                return;

            var draft = RitsuInterfaceEditSession.Deserialise(Encoding.UTF8.GetString(newState));
            if (session.Draft is RitsuInterfaceVersion current)
            {
                draft.ID = current.ID;
                draft.Name = current.Name;
            }

            restoring = true;
            session.Show(draft);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            session.DraftChanged -= onDraftChanged;
            session.Reloaded -= onReloaded;

            foreach (var list in components)
                list.UnbindAll();
        }
    }
}
