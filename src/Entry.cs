using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    public sealed class Entry : KMod.UserMod2 {
        internal const string DisplayName="更顺手的缺氧";
        internal static bool Conflict;
        internal static Settings Running;
        static KMod.Mod own;
        internal static void Attempt(string name, System.Action action) {
            try { action(); }
            catch(Exception e) { UnityEngine.Debug.LogWarning("[OxygenOptional] Skipped "+name+": "+e); }
        }
        // Harmony may run our transpilers again long after Install has returned,
        // when a different mod adds or removes its own patches. A changed site
        // must not invalidate that mod's entire patch chain.
        static readonly HashSet<string> skipped=new HashSet<string>();
        internal static List<CodeInstruction> Keep(List<CodeInstruction> input,string site) {
            if(Running!=null && skipped.Add(site))
                UnityEngine.Debug.LogWarning("[OxygenOptional] "+site+" changed or ambiguous. Keeping existing behavior.");
            return input;
        }
        public override void OnLoad(Harmony harmony) {
            own=mod;
            Attempt("settings",delegate { Store.Init(KMod.Manager.GetDirectory()); });
            Running=Store.Saved.Copy();
            Attempt("options button",delegate {
                var method=AccessTools.DeclaredMethod(typeof(ModsScreen),"BuildDisplay",Type.EmptyTypes);
                if(method==null) throw new MissingMethodException("ModsScreen.BuildDisplay");
                harmony.Patch(method,postfix:new HarmonyMethod(typeof(Entry),"AfterDisplay"){priority=Priority.Last});
            });
        }
        public override void OnAllModsLoaded(Harmony harmony,IReadOnlyList<KMod.Mod> mods) {
            var s=Running.Copy();
            if(s.Get("ItemWeights")==1) {
                Attempt("Better Info Cards",delegate { InfoCardWeights.Install(harmony); });
                Attempt("item weights",delegate { ItemWeights.Install(harmony); });
                s.Set("ItemWeights",0);
            }
            if(s.Get("LiquidAppearance")==1) {
                if(s.LiquidStyles.ContainsValue(1))
                    Attempt("liquid appearance",delegate { LiquidRendering.Install(harmony,s.LiquidStyles); });
                s.Set("LiquidAppearance",0);
            }
            if(s.Get("TranslationFix")==1) {
                Attempt("Chinese text",delegate { ChineseText.Install(harmony); });
                // Text corrections never enable gameplay patches.
                s.Set("TranslationFix",0);
            }
            if(s.Get("ExuberantNaturalColor")==1) {
                if(DlcManager.FeaturePlantMutationsEnabled())
                    Attempt("exuberant crop colour",delegate { ExuberantColor.Install(harmony); });
                s.Set("ExuberantNaturalColor",0);
            }
            int exuberantEffect=s.Get("ExuberantEffect");
            if(exuberantEffect!=0) {
                if(DlcManager.FeaturePlantMutationsEnabled())
                    Attempt("exuberant effect",delegate { ExuberantEffect.Install(harmony,exuberantEffect); });
                s.Set("ExuberantEffect",0);
            }
            // Both the old and new mod can be present on disk. Only defer to a loaded assembly.
            foreach(var a in AppDomain.CurrentDomain.GetAssemblies()) {
                if(!string.Equals(a.GetName().Name,"betterOXY",StringComparison.OrdinalIgnoreCase)) continue;
                Conflict=true;
                UnityEngine.Debug.LogWarning("[OxygenOptional] BetterOXY active. All gameplay changes skipped.");
                return;
            }
            UnityEngine.Debug.Log("[OxygenOptional] Startup overrides: "+s.Count);
            // An empty file still enables facade copying. Seed blueprints in a
            // save also need their cancellation path after the option is turned off.
            foreach(var o in Option.All) if(o.IsQuality && !Available(o)) s.Set(o,o.Off);
            BuildQuality.Install(harmony,s);
            Attempt("natural construction",delegate { NaturalTerrain.Install(harmony,s.Get("NaturalTile")==1,s.Get("NaturalWall")==1); });
            if(DlcManager.FeatureRadiationEnabled() && s.Get("RadiationThreshold")>133)
                Attempt("radiation reaction",delegate { RadiationReaction.Install(harmony,s.Get("RadiationThreshold")); });
            Attempt("build preferences",delegate { BuildPreferences.Install(harmony,s); });
            Attempt("overlay tools",delegate { ColonyOverlays.Install(harmony,s); });
            Attempt("logistics",delegate { ColonyLogistics.Install(harmony,s); });
            Attempt("geyser pressure",delegate { SpringLimits.Install(harmony,s); });
            if(s.Get("RefineryForecast")==1) Attempt("refinery coolant",delegate { RefineryForecast.Install(harmony); });
            Attempt("drag assistance",delegate { DragAssist.Install(harmony,s); });
            if(s.Get("BuildPinyin")==1) Attempt("fuzzy building names",delegate { BuildInitials.Install(harmony); });
            PeopleQuality.Install(harmony,s);
            if(s.Get("FacadeDefaults")==1)Attempt("building facade defaults",delegate{ FacadeDefaults.Install(harmony); });
            SupplyQuality.Install(harmony,s);
            ViewQuality.Install(harmony,s);
            if(s.Get("DigBothLayers")==1) Attempt("dig both layers",delegate{ DigBothLayers.Install(harmony); });
            if(s.Get("WallHidesUtilities")==1 || s.Get("PlateHidesUtilities")==1 || s.Get("GlassHidesUtilities")==1)
                WallCover.Install(harmony,s);
            SpaceQuality.Install(harmony,s);
            if(!DlcManager.IsExpansion1Active()) { s.Battery=0; s.Loss=-1; }
            ColonyChanges.Install(harmony,s);
            Attempt("buildings",delegate { Buildings.Install(harmony,s); });
            Attempt("storage",delegate { StorageTuning.Install(harmony,s); });
            Attempt("machines",delegate { MachineTuning.Install(harmony,s); });
            Attempt("production",delegate { Production.Install(harmony,s); });
            Attempt("crops",delegate { Crops.Install(harmony,s); });
            Attempt("power rules",delegate { RulePower.Install(harmony,s); });
            Attempt("factory rules",delegate { RuleFactory.Install(harmony,s); });
            Attempt("farming rules",delegate { RuleFarming.Install(harmony,s); });
            Attempt("critter diets",delegate { RanchDiet.Install(harmony,s); });
            Attempt("offspring chances",delegate { RanchBirth.Install(harmony,s); });
            RuleLogistics.Install(harmony,s);
            if(s.Get("CarryKg")>0) Attempt("carry",delegate { InstallCarry(harmony); });
            if(s.Mining!=0) Attempt("mining",delegate { Mining.Install(harmony,s.Mining/100f); });
            if(s.Joy!=0) Attempt("joy",delegate { TuneJoy(s.Joy); });
            if(s.Get("MutantSeedHarvest")==1 && DlcManager.FeaturePlantMutationsEnabled())
                Attempt("mutant seeds",delegate { MutantSeeds.Install(harmony,s); });
        }
        internal static bool Available(Option o) {
            if(!o.IsQuality && o.Category=="畜牧")
                return Assets.TryGetPrefab(new Tag(o.BuildingId))!=null &&
                    (o.BirthTag!="SquirrelAquaticEgg" || Assets.TryGetPrefab(new Tag(o.BirthTag))!=null);
            if(!o.IsQuality && o.Category==Categories.Space) return DlcManager.IsExpansion1Active();
            if(o.Category==Categories.Springs) return SpringLimits.Available(o.Key);
            switch(o.Key) {
                case "ExuberantNaturalColor": case "ExuberantEffect": return DlcManager.FeaturePlantMutationsEnabled();
                case "RadiationThreshold": return DlcManager.FeatureRadiationEnabled();
                case "RailGunReturn": case "CargoReasons":
                case "RenameWorld": case "ParticleInjury": case "EngineIcons":
                case "UnloadArtifacts": case "ReturnBed": return DlcManager.IsExpansion1Active();
                case "BlockedLaunch": return !DlcManager.IsExpansion1Active();
                default:return true;
            }
        }
        static void InstallCarry(Harmony harmony) {
            var method=AccessTools.DeclaredMethod(typeof(BaseMinionConfig),"BaseMinionTraits",new[]{typeof(Tag)});
            if(method==null || !method.IsStatic || method.ReturnType!=typeof(Klei.AI.AttributeModifier[]))
                throw new MissingMethodException("BaseMinionConfig.BaseMinionTraits");
            harmony.Patch(method,postfix:new HarmonyMethod(typeof(Entry),"AfterMinionTraits"){priority=Priority.Last});
        }
        static void AfterMinionTraits(Tag __0,Klei.AI.AttributeModifier[] __result) {
            // The global tuning value is also used by rovers and drones. Only
            // adjust the unique base modifier created for a known dupe model.
            Attempt("carry",delegate {
                if(__0!=GameTags.Minions.Models.Standard && __0!=GameTags.Minions.Models.Bionic) return;
                string id=Db.Get().Attributes.CarryAmount.Id;
                Klei.AI.AttributeModifier found=null;
                foreach(var modifier in __result) {
                    if(modifier==null || modifier.AttributeId!=id) continue;
                    if(found!=null) throw new InvalidOperationException("Multiple carry modifiers");
                    found=modifier;
                }
                if(found==null || found.IsMultiplier || found.Value!=Option.ByKey("CarryKg").Stock)
                    throw new InvalidOperationException("Missing or modified carry amount");
                found.SetValue(Running.Get("CarryKg"));
            });
        }
        static void TuneJoy(int basisPoints) {
            // One roll per schedule block. Keep minimum morale, other triggers and duration intact.
            if(Math.Abs(TUNING.TRAITS.JOY_REACTIONS.MAX_REACTION_CHANCE-5f/24f)>0.000001f ||
               TUNING.TRAITS.JOY_REACTIONS.MAX_MORALE_EXCESS!=20f ||
               TUNING.TRAITS.JOY_REACTIONS.MIN_MORALE_EXCESS!=8f) {
                UnityEngine.Debug.LogWarning("[OxygenOptional] Joy tuning already changed, skipping.");
                return;
            }
            TUNING.TRAITS.JOY_REACTIONS.MAX_REACTION_CHANCE=Settings.PerCheck(basisPoints);
        }
        static void AfterDisplay(ModsScreen __instance) {
            Attempt("options row",delegate {
                var field=AccessTools.Field(typeof(ModsScreen),"displayedMods");
                var rows=field==null?null:field.GetValue(__instance) as IList;
                if(rows==null) throw new MissingFieldException("ModsScreen.displayedMods");
                var mods=Global.Instance.modManager.mods;
                if(Running!=null && Running.Get("TranslationFix")==1)
                    Attempt("mod titles",delegate { ModLanguage.TranslateTitles(rows,mods); });
                int target=own==null?-1:mods.IndexOf(own);
                if(target<0) target=mods.FindIndex(m=>m.staticID=="Hj341.OxygenOptional");
                if(target<0) return;
                foreach(object row in rows) {
                    Type type=row.GetType();
                    if((int)type.GetField("mod_index").GetValue(row)!=target) continue;
                    var rect=type.GetField("rect_transform").GetValue(row) as RectTransform;
                    if(rect==null || rect.GetComponentInChildren<OptionsMarker>(true)!=null) return;
                    var refs=rect.GetComponent<HierarchyReferences>();
                    var manage=refs.GetReference<KButton>("ManageButton");
                    var toggle=refs.GetReference<MultiToggle>("EnabledToggle");
                    var title=refs.GetReference<LocText>("Title");
                    TMP_FontAsset font=title.font;
                    if(font==null) throw new InvalidOperationException("No mod menu font");
                    var ui=new Controls(font);
                    var anchor=toggle!=null && toggle.transform.parent==manage.transform.parent?toggle.transform:manage.transform;
                    bool zh=Localization.GetCurrentLanguageCode()=="zh_klei";
                    var btn=ui.Button(anchor.parent,"OO-Options",zh?"选项":"Options",0,0,zh?50:73,40,Controls.Rose,
                        delegate { Attempt("settings window",delegate { OptionsWindow.Open(__instance,font); }); },14);
                    // The stock mod list uses rectangular controls, with the toggle beside the manage button.
                    btn.GetComponent<Image>().sprite=null;
                    ((Image)btn.targetGraphic).sprite=null;
                    var label=btn.GetComponentInChildren<TextMeshProUGUI>(true);
                    label.fontStyle=FontStyles.Normal;
                    label.color=Controls.RGB(242,228,237);
                    btn.gameObject.AddComponent<OptionsMarker>();
                    btn.transform.SetSiblingIndex(anchor.GetSiblingIndex());
                    var layout=btn.gameObject.AddComponent<LayoutElement>();
                    layout.minWidth=layout.preferredWidth=zh?50:73;
                    layout.minHeight=layout.preferredHeight=40;
                    return;
                }
            });
        }
    }
    public sealed class OptionsMarker : MonoBehaviour { }
}






