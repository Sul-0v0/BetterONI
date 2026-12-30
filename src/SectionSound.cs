using System;
using FMOD.Studio;
using UnityEngine;

namespace OxygenOptional {
    internal static class SectionSound {
        // The two section buttons share the stock click with a slightly softer, lower attack.
        internal static void Play() {
            EventInstance click=default(EventInstance);
            bool submitted=false;
            try {
                if(!KInputManager.isFocused || App.IsExiting || !FMODUnity.RuntimeManager.IsInitialized ||
                   FMODUnity.RuntimeManager.IsMuted) return;
                // Resolve HUD_Click_Open through the game's own button mapping and UI volume path.
                string name=ButtonSoundPlayer.default_values[(int)ButtonSoundPlayer.SoundEvents.OnClick];
                string path=WidgetSoundPlayer.getSoundPath(name);
                click=KFMOD.BeginOneShot(path,Vector3.zero,.90f);
                if(click.isValid() && click.setPitch(.93f)==FMOD.RESULT.OK) {
                    // EndOneShot starts and releases this instance. Never retry a possibly started sound.
                    submitted=true;
                    if(KFMOD.EndOneShot(click)) return;
                    submitted=false;
                }
            } catch(Exception) {
                if(submitted) return;
            } finally {
                if(!submitted && click.hasHandle()) {
                    try { if(click.isValid()) click.release(); }
                    catch(Exception) { /* A failed audio device must not block switching sections. */ }
                }
            }
            NativeUI.PlayClick();
        }
    }
}
