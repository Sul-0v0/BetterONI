namespace OxygenOptional {
    // Each window owns one edit session. A dismissed restart prompt stays dismissed
    // until the player actually saves another change.
    internal sealed class OptionsSession {
        readonly Settings running;
        bool savedChange;
        internal Settings Draft { get; private set; }
        internal bool Dirty { get { return !Draft.Same(Store.Saved); } }
        internal bool NeedsRestartPrompt {
            get { return savedChange && !Store.Saved.Same(running); }
        }

        internal OptionsSession(Settings running) {
            this.running=running;
            Revert();
        }
        internal void Revert() { Draft=Store.Saved.Copy(); }
        internal void Save() {
            bool changed=Dirty;
            if(!changed && !Store.Invalid) return;
            Store.Save(Draft);
            savedChange|=changed;
        }
        internal void Reset(bool? quality,string category=null) {
            if(Store.Invalid) throw new System.IO.InvalidDataException("Cannot isolate settings in an unreadable file.");
            // Every reset is a draft edit. Revert always returns to the last explicit save.
            if(quality!=false && (category==null || category==Categories.Graphics)) Draft.LiquidStyles.Clear();
            foreach(var option in Option.All) {
                if(quality.HasValue && option.IsQuality!=quality.Value || category!=null && option.Category!=category) continue;
                Draft.Set(option,option.Off);
            }
        }
    }
}
