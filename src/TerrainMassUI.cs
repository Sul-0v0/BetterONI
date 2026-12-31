using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    // The panel and its listeners belong to the native material selector.
    // No hotkeys, polling, persistent settings or new material categories.
    internal sealed class TerrainMassUI : MonoBehaviour {
        const string Id="OO-TerrainMass";
        static readonly Tag tile=new Tag(NaturalTerrain.TileID),wallTag=new Tag(NaturalTerrain.WallID);
        static readonly FieldInfo mass=AccessTools.Field(typeof(MaterialSelector),"activeMass");
        static readonly FieldInfo ingredient=AccessTools.Field(typeof(MaterialSelector),"activeIngredient");
        static readonly FieldInfo recipe=AccessTools.Field(typeof(MaterialSelector),"activeRecipe");
        static readonly Recipe[] displayRecipes=new Recipe[2];
        MaterialSelectionPanel panel;
        MaterialSelector selector;
        TMP_InputField input;
        OptionSlider slider;
        Image fill;
        Button reset;
        bool wall,editing;

        static HarmonyMethod Hook(string name) {
            return new HarmonyMethod(typeof(TerrainMassUI),name){priority=Priority.Last};
        }
        internal static void Install(Harmony h) {
            if(mass==null || ingredient==null || recipe==null)throw new System.MissingFieldException("MaterialSelector");
            h.Patch(AccessTools.DeclaredMethod(typeof(ProductInfoScreen),"MaterialsMet"),prefix:Hook("Available"));
            h.Patch(AccessTools.DeclaredMethod(typeof(MaterialSelector),"ConfigureScreen"),prefix:Hook("BindIngredient"));
            h.Patch(AccessTools.DeclaredMethod(typeof(ResourceRemainingDisplayScreen),"SetResources"),prefix:Hook("BindHover"));
            h.Patch(AccessTools.DeclaredMethod(typeof(ProductInfoScreen),"SetMaterials"),postfix:Hook("Open"));
            h.Patch(AccessTools.DeclaredMethod(typeof(ProductInfoScreen),"ClearProduct"),prefix:Hook("Close"));
            Entry.Attempt("terrain icons",delegate {NaturalTerrainArt.InstallIcons(h);});
        }
        static bool Own(Recipe r) {
            return r!=null && (r.Result==tile || r.Result==wallTag) && r.Ingredients!=null && r.Ingredients.Count==1;
        }
        static void Available(ref Recipe __0) {
            // Preserve the vanilla stock check and other mods' availability
            // rules, supplying only our adjusted display quantity.
            if(Own(__0) && NaturalTerrainMass.IsManual(__0.Result==wallTag))__0=DisplayRecipe(__0);
        }
        // MaterialSelector reads both activeMass (availability, click handling,
        // quantities) and activeIngredient (the header). The native cursor also
        // reads its ingredient for both the single-cell and drag calculations.
        // Share two display-only copies. Never change an existing order.
        static Recipe DisplayRecipe(Recipe source) {
            bool back=source.Result==wallTag;
            int index=back?1:0;
            var copy=displayRecipes[index];
            if(copy==null) {
                var slot=new Recipe.Ingredient(source.Ingredients[0].tag,0f);
                copy=displayRecipes[index]=new Recipe {Result=source.Result,Ingredients=new List<Recipe.Ingredient>{slot}};
            }
            copy.Ingredients[0].amount=NaturalTerrainMass.Get(back);
            return copy;
        }
        static void BindIngredient(ref Recipe.Ingredient __0,Recipe __1) {
            if(Own(__1) && __0!=null)__0=DisplayRecipe(__1).Ingredients[0];
        }
        static void BindHover(ref Recipe __1) {
            if(Own(__1))__1=DisplayRecipe(__1);
        }
        static void Close(ProductInfoScreen __instance) {
            var target=__instance.materialSelectionPanel;
            if(target==null)return;
            var bar=target.transform.Find(Id);
            if(bar!=null && bar.gameObject.activeSelf)bar.gameObject.SetActive(false);
        }
        static void Open(ProductInfoScreen __instance,BuildingDef __0) {
            var target=__instance.materialSelectionPanel;
            if(target==null)return;
            if(__0==null || !Own(__0.CraftRecipe)) {Close(__instance);return;}
            var bar=target.transform.Find(Id);
            TerrainMassUI view;
            if(bar==null) {
                bar=FacadeDefaults.Bar(target.transform,Id);
                view=bar.gameObject.AddComponent<TerrainMassUI>();
                view.Build(target,__instance.productDescriptionText.font);
            } else view=bar.GetComponent<TerrainMassUI>();
            view.wall=__0.PrefabID==NaturalTerrain.WallID;
            view.selector=null;
            foreach(var picker in target.GetComponentsInChildren<MaterialSelector>(true))
                if(picker.gameObject.activeSelf && object.ReferenceEquals(recipe.GetValue(picker),__0.CraftRecipe)) {
                    view.selector=picker;
                    break;
                }
            bar.SetAsLastSibling();
            bar.gameObject.SetActive(true);
            view.Display();
        }
        // Stretch only the track and its four outer boxes. The handle and
        // filled area keep their anchors under Slider's control.
        static void StretchWidth(RectTransform rt,float left,float right) {
            rt.anchorMin=new Vector2(0,1);rt.anchorMax=Vector2.one;
            rt.anchoredPosition=new Vector2(left,rt.anchoredPosition.y);
            rt.sizeDelta=new Vector2(-left-right,rt.sizeDelta.y);
        }
        static void Right(Transform t,float right) {
            var rt=(RectTransform)t;
            rt.anchorMin=rt.anchorMax=Vector2.one;
            rt.anchoredPosition=new Vector2(-rt.sizeDelta.x-right,rt.anchoredPosition.y);
        }
        void Build(MaterialSelectionPanel target,TMP_FontAsset font) {
            panel=target;
            var lang=Localization.GetCurrentLanguageCode();
            bool zh=lang!=null && lang.StartsWith("zh",System.StringComparison.OrdinalIgnoreCase);
            var ui=new Controls(font);
            const int pad=6,top=4,width=78,height=28,size=15,unit=26;
            const int row=top+height,total=row+32;
            var layout=GetComponent<LayoutElement>();
            layout.minHeight=layout.preferredHeight=total;
            var bar=(RectTransform)transform;
            bar.sizeDelta=new Vector2(0,total);
            Controls.Stretch(Controls.Box(bar,"Background",0,0,0,0,Controls.Slate).rectTransform);
            var title=ui.Text(bar,zh?"每格用量":"Mass per cell",0,top,0,height,size,Controls.Title,true);
            title.enableAutoSizing=true;title.fontSizeMin=12;title.fontSizeMax=size;
            StretchWidth(title.rectTransform,pad,2*width+3*pad);
            reset=ui.Button(bar,"Reset",zh?"恢复默认":"Reset",0,top,width,height,Controls.Neutral,ResetAmount,size);
            Right(reset.transform,pad);
            reset.gameObject.AddComponent<ToolTip>().SetSimpleTooltip(zh?
                "恢复模组设置中的用量。已放置的蓝图不变。":"Restore the mass from mod settings. Existing plans keep their mass.");

            // Keep the unit inside the field, outside the editable viewport.
            input=ui.Number(bar,0,top,width);
            ((RectTransform)input.transform).sizeDelta=new Vector2(width,height);
            Right(input.transform,width+2*pad);
            input.pointSize=size;
            input.textViewport.sizeDelta=input.textComponent.rectTransform.sizeDelta=new Vector2(width-unit-4,height-4);
            ui.Text(input.transform,"kg",width-unit,0,unit,height,size,Controls.Light);
            input.characterLimit=6;
            input.onValidateInput=delegate(string s,int pos,char c){return c>='0' && c<='9'?c:'\0';};
            input.onSelect.AddListener(delegate {Edit(true);});
            input.onDeselect.AddListener(delegate {Edit(false);});
            input.onEndEdit.AddListener(Commit);

            slider=Controls.Track(bar,0,row,160,out fill);
            StretchWidth((RectTransform)slider.transform,pad,pad);
            foreach(RectTransform rt in slider.transform) {
                float margin=rt.anchoredPosition.x;
                StretchWidth(rt,margin,margin);
            }
            slider.minValue=NaturalTerrainMass.Minimum;slider.maxValue=NaturalTerrainMass.Maximum;
            slider.wholeNumbers=true;
            slider.onValueChanged.AddListener(delegate(float v){Change(Mathf.RoundToInt(v));});
        }
        void Edit(bool value) {
            if(editing==value)return;
            editing=value;
            if(panel!=null && KScreenManager.Instance!=null)panel.SetIsEditing(value);
        }
        void OnDisable(){Edit(false);}
        void Commit(string text) {
            Edit(false);
            if(!isActiveAndEnabled)return;
            int value;
            if(input.wasCanceled || !int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out value))
                Display();
            else Change(Mathf.Clamp(value,NaturalTerrainMass.Minimum,NaturalTerrainMass.Maximum));
        }
        void Change(int kg) {
            if(kg!=NaturalTerrainMass.Get(wall)) {
                NaturalTerrainMass.Set(wall,kg);
                RefreshPicker();
            }
            Display();
        }
        void ResetAmount() {
            NaturalTerrainMass.Reset(wall);
            RefreshPicker();
            Display();
        }
        void Display() {
            bool manual=NaturalTerrainMass.IsManual(wall);
            int kg=NaturalTerrainMass.Get(wall);
            fill.color=manual?Controls.Adjusted:Controls.Original;
            reset.interactable=manual;
            slider.SetValueWithoutNotify(kg);
            input.SetTextWithoutNotify(kg.ToString(CultureInfo.InvariantCulture));
        }
        void RefreshPicker() {
            if(selector==null || !selector.gameObject.activeSelf)return;
            var active=recipe.GetValue(selector) as Recipe;
            if(!Own(active) || (active.Result==wallTag)!=wall)return;
            int kg=NaturalTerrainMass.Get(wall);
            var slot=ingredient.GetValue(selector) as Recipe.Ingredient;
            if(slot==null || object.ReferenceEquals(active.Ingredients[0],slot))return;
            slot.amount=kg;
            mass.SetValue(selector,(float)kg);
            selector.RefreshToggleContents();
            if(!panel.AllSelectorsSelected())panel.AutoSelectAvailableMaterial();
        }
    }
}
