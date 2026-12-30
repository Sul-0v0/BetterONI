using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DialogStrings = STRINGS.UI.FRONTEND.MOD_DIALOGS;

namespace OxygenOptional {
    internal static class NativeUI {
        static ButtonSoundPlayer sound;
        static ToggleSoundPlayer toggle;
        static bool warned;

        // Controls.Button creates a Unity Button, not a KButton. Leave its click
        // callback alone and play the stock sound only at pointer-down time.
        internal static void Click(Button button,bool section=false) {
            if(button==null || button.GetComponent<NativePressSound>()!=null) return;
            var press=button.gameObject.AddComponent<NativePressSound>();
            press.Target=button;
            press.Section=section;
        }

        internal static void PlayToggle(bool enabled) {
            try {
                if(toggle==null) toggle=new ToggleSoundPlayer();
                toggle.Play((int)(enabled?ToggleSoundPlayer.SoundEvents.OnClick_On:ToggleSoundPlayer.SoundEvents.OnClick_Off));
            } catch(Exception) { PlayClick(); }
        }

        internal static void PlayClick() {
            try {
                if(sound==null) sound=new ButtonSoundPlayer();
                sound.Play((int)ButtonSoundPlayer.SoundEvents.OnClick);
            } catch(Exception e) {
                if(warned) return;
                warned=true;
                UnityEngine.Debug.LogWarning("[OxygenOptional] Button sound unavailable: "+e);
            }
        }

        // Manager.RestartDialog only works with mod installation events, and
        // clears them afterwards. Open the same dialog without touching events.
        internal static bool Restart(ModsScreen menu) {
            try {
                if(App.instance==null || KScreenManager.Instance==null || ScreenPrefabs.Instance==null ||
                    ScreenPrefabs.Instance.ConfirmDialogScreen==null) return false;
                KMod.Manager.Dialog(menu!=null?menu.gameObject:null,
                    DialogStrings.MODS_SCREEN_CHANGES.TITLE,
                    String.Format(DialogStrings.MODS_SCREEN_CHANGES.MESSAGE.text,Entry.DisplayName+"\n"),
                    DialogStrings.RESTART.OK,App.instance.Restart,
                    DialogStrings.RESTART.CANCEL,Continue,null,null,null);
                return true;
            } catch(Exception e) {
                UnityEngine.Debug.LogWarning("[OxygenOptional] Restart dialog unavailable: "+e);
                return false;
            }
        }

        // A non-null callback gives the stock dialog its Continue button and
        // safe Escape behavior. The dialog deactivates itself before calling it.
        static void Continue() { }
    }

    internal sealed class NativePressSound : MonoBehaviour, IPointerDownHandler {
        internal Button Target;
        internal bool Section;
        public void OnPointerDown(PointerEventData e) {
            if(e.button==PointerEventData.InputButton.Left && Target!=null &&
                Target.isActiveAndEnabled && Target.IsInteractable()) {
                if(Section) SectionSound.Play();
                else NativeUI.PlayClick();
            }
        }
    }
}
