using System;
using UnityEngine;
using Sound = KSlider.SoundType;

namespace OxygenOptional {
    // Follow KSlider's pointer sounds without taking its scroll-wheel handler.
    // The caller supplies a normalized value after each real pointer event.
    internal sealed class SliderSound {
        float lastTime, lastValue=-1f;
        bool bumped;
        static bool warned;

        internal void Start(float value) { Play(Sound.Start,value); }
        internal void Move(float value) { Play(Sound.Move,value); }
        internal void End(float value) { Play(Sound.End,value); }

        void Play(Sound kind,float value) {
            try {
                if(!KInputManager.isFocused) return;
                var paths=KSlider.DefaultSounds;
                if(paths==null || paths.Length<(int)Sound.Num) return;
                if(kind==Sound.Start) {
                    string start=paths[(int)Sound.Start];
                    if(!String.IsNullOrEmpty(start)) KFMOD.PlayUISound(start);
                    if(value==lastValue) return;
                    bumped=false;
                    kind=Sound.Move;
                }
                float now=Time.unscaledTime, elapsed=now-lastTime;
                if(kind==Sound.Move) {
                    if(elapsed<.025f) return;
                    // One bump when dragging farther against the same endpoint.
                    if(value==lastValue && (value==0f || value==1f)) {
                        if(bumped) return;
                        kind=value==0f?Sound.BoundaryLow:Sound.BoundaryHigh;
                        bumped=true;
                    } else bumped=false;
                }
                string path=paths[(int)kind];
                if(String.IsNullOrEmpty(path)) return;
                var instance=KFMOD.BeginOneShot(path,Vector3.zero,1f);
                if(!instance.isValid()) return;
                try {
                    instance.setParameterByName("sliderValue",value,false);
                    if(kind!=Sound.End) {
                        instance.setParameterByName("timeSinceLast",elapsed,false);
                        lastTime=now;
                        lastValue=value;
                    }
                } finally {
                    KFMOD.EndOneShot(instance);
                }
            } catch(Exception e) {
                if(warned) return;
                warned=true;
                UnityEngine.Debug.LogWarning("[OxygenOptional] Slider sound unavailable: "+e);
            }
        }
    }
}
