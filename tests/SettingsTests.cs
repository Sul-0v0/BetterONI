using System;
using System.IO;
using System.Globalization;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace OxygenOptional
{
    public static class SettingsTests
    {
        static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("FAIL " + label);
        }

        static void ExpectBad(string text)
        {
            string path = Path.Combine(Path.GetDirectoryName(Store.FilePath), "bad.json");
            File.WriteAllText(path, text);
            try { Store.Read(path); }
            catch (InvalidDataException) { return; }
            catch (JsonException) { return; }
            throw new InvalidOperationException("Accepted invalid settings");
        }

        static void Defaults()
        {
            Settings empty = new Settings();
            Check(empty.Count == 0 && empty.Loss == -1 && empty.Same(Store.Saved), "new profile");
            Check(!File.Exists(Store.FilePath), "no startup write");
            for (int i = 0; i < Option.All.Length; i++)
            {
                Option o = Option.All[i];
                Check(empty.Get(i) == o.Off && empty.Get(o.Key) == o.Off, o.Key + " initial off");
                if(!o.IsQuality)
                    Check(empty.GetOrStock(o)==o.Stock && !empty.Changed(o),o.Key+" starts at stock and unchecked");
                empty.Set(i, o.Example);
                Check(empty.Count == 1 && empty.Get(o.Key) == o.Example, o.Key + " enable");
                empty.Set(o.Key, o.Stock);
                Check(empty.Count == 0, o.Key + " stock disables override");
                empty.Set(i, o.Max + 1);
                Check(empty.Count == 0, o.Key + " out-of-range value");
            }
            Store.Save(empty);
            JObject stock = JObject.Parse(File.ReadAllText(Store.FilePath));
            Check(stock.Count == 1 && (int)stock["Version"] == 1, "no gameplay override keys by default");
            Console.WriteLine("PASS defaults and all {0} override switches", Option.All.Length);
        }

        static void TerrainAndRadiation()
        {
            var tile=Option.ByKey("NaturalTileKg");
            var wall=Option.ByKey("NaturalWallKg");
            var rate=Option.ByKey("RadiationThreshold");
            var s=new Settings();
            Check(tile.Stock==2000 && wall.Stock==250 && tile.Min==1 && wall.Max==5000,"terrain mass defaults");
            Check(rate.IsQuality && rate.ExpansionOnly && rate.Stock==133 && rate.Min==133 &&
                rate.Example==480 && rate.Max==1200,"radiation reaction range");
            s.Set(tile,1250); s.Set(wall,137); s.Set(rate,480);
            Store.Save(s);
            var loaded=Store.Read(Store.FilePath);
            Check(loaded.Same(s) && loaded.Get(tile)==1250 && loaded.Get(wall)==137 && loaded.Get(rate)==480,
                "persist terrain and reaction presets");
            Check(loaded.Get("NaturalTile")==0 && loaded.Get("NaturalWall")==0,"mass presets do not enable construction");
            loaded.Set(tile,tile.Stock); loaded.Set(wall,wall.Stock); loaded.Set(rate,rate.Stock);
            Store.Save(loaded);
            Check(Store.Read(Store.FilePath).Count==0,"defaults remove preset keys");
            Console.WriteLine("PASS independent saved terrain defaults and radiation reaction");
        }

        static void Metadata()
        {
            string[] dataKeys = { "WheelW", "CoolingKDTU", "WireKW", "ReservoirKg", "BatteryKJ",
                "BatteryLossJPerCycle", "MiningPercent", "JoyPercent", "KeepJournals" };
            for (int i = 0; i < dataKeys.Length; i++)
            {
                Option original = Option.All[i];
                Check(original.Key == dataKeys[i] && !original.IsQuality && original.SectionTitle == "规则调整",
                    dataKeys[i] + " retains its index and section");
            }
            Option translation = Option.ByKey("TranslationFix");
            Check(Option.All[9] == translation && translation.IsQuality && translation.SectionTitle == "生活质量"
                && translation.Category == "画面" && translation.Name == "翻译修正", "translation metadata");
            Check(translation.IsToggle && translation.Stock == 0 && translation.Example == 1
                && !translation.ExpansionOnly, "translation opt-in");
            Settings examples = new Settings();
            foreach (Option o in Option.All)
            {
                Check(!String.IsNullOrWhiteSpace(o.Category) && (o.IsQuality || !String.IsNullOrWhiteSpace(o.Icon)),
                    o.Key + " metadata");
                string representative = o.GroupId == "SpringGas" ? "methane" :
                    o.GroupId == "SpringLiquid" ? "salt_water" :
                    o.GroupId == "SpringVolcano" ? "molten_gold" : null;
                if (representative != null)
                {
                    Check(o.Icon == "GeyserGeneric_" + representative, o.Key + " group icon");
                    Check(o.ParameterIcon == "GeyserGeneric_" + o.Key.Substring(Option.SpringPrefix.Length),
                        o.Key + " individual geyser icon");
                }
                else if (o.BirthGroup != null) Check(!String.IsNullOrEmpty(o.ParameterIcon), o.Key + " offspring icon");
                else Check(o.ParameterIcon == null, o.Key + " keeps the standard row layout");
                Check(Option.ByKey(o.Key) == o, o.Key + " unique key");
                examples.Set(o.Key, o.Example);
            }
            Check(Option.ByKey("BatteryKJ").ExpansionOnly && Option.ByKey("BatteryLossJPerCycle").ExpansionOnly,
                "rocket expansion guard");
            Check(Option.ByKey("KeepJournals").IsToggle && !Option.ByKey("JoyPercent").IsToggle, "option kinds");
            Check(Option.ByKey("MiningPercent").Icon == "icon_action_dig"
                && Option.ByKey("JoyPercent").Icon == "crew_state_happy", "sprite names");
            Check(examples.Count == Option.All.Length, "all examples are distinct from stock");
            Check(examples.AdjustedCount == Option.All.Length - 3, "two dream rows represent five saved fields");
            Store.Save(examples);
            JObject data = JObject.Parse(File.ReadAllText(Store.FilePath));
            foreach (Option o in Option.All)
            {
                JToken t = data[o.Key=="ExuberantEffect" ? "ExuberantEffectV2" : o.Key];
                Check(t != null && (o.IsToggle ? ((bool)t == (o.Example != 0)) :
                    (decimal)t * o.JsonScale == o.Example), o.Key + " serialized units");
            }
            // A new category order must not reinterpret any existing value.
            Array.Reverse(Option.All);
            try
            {
                Settings reversed = Store.Read(Store.FilePath);
                Check(reversed.Same(examples), "settings survive reorder");
                for (int i = 0; i < Option.All.Length; ++i)
                {
                    Option o = Option.All[i];
                    Check(reversed.Get(i) == o.Example, o.Key + " positional access after reorder");
                    Settings copy = reversed.Copy();
                    copy.Set(i, o.Stock);
                    Check(copy.Get(o.Key) == o.Off && !copy.Same(reversed)
                        && reversed.Get(o.Key) == o.Example, o.Key + " isolated copy after reorder");
                }
                reversed.Wheel = 2200;
                reversed.Battery = 0;
                reversed.Loss = -1;
                Check(reversed.Get("WheelW") == 2200 && reversed.Get("BatteryKJ") == 0 &&
                    reversed.Get("BatteryLossJPerCycle") == -1, "gameplay aliases after reorder");
                Store.Save(reversed);
            }
            finally { Array.Reverse(Option.All); }
            Check(Store.Read(Store.FilePath).Same(Store.Saved), "reordered JSON read in original order");
            Store.Save(new Settings());
            Console.WriteLine("PASS option metadata, key-based serialization and reversed list order");
        }

        static void Drafts(string root)
        {
            Settings draft = Store.Saved.Copy();
            draft.Set("WheelW", 850);
            draft.Set("TranslationFix", 1);
            Check(Store.Saved.Count == 0 && Store.Read(Store.FilePath).Count == 0, "draft changes isolated");
            Store.Save(draft);
            Check(Store.Read(Store.FilePath + ".bak").Count == 0, "previous file kept");
            draft.Set("WheelW", 400);
            Check(draft.Count == 1 && draft.Get("TranslationFix") == 1, "stock wheel preserves translation");
            Check(Store.Saved.Wheel == 850, "saved snapshot independent of later changes");
            Store.Init(root);
            Check(Store.Saved.Count == 2 && Store.Saved.Wheel == 850 && Store.Saved.Get("TranslationFix") == 1,
                "discarding an unsaved edit preserves both sections");
            Store.Save(new Settings());
            Store.Init(root);
            Check(Store.Saved.Count == 0 && Store.Read(Store.FilePath + ".bak").Count == 2, "reset and recovery copy");
            Console.WriteLine("PASS isolated drafts, independent sections and reset");
        }

        static void Persistence(string root)
        {
            Settings s = new Settings();
            s.Set("TranslationFix", 1);
            Store.Save(s);
            Store.Init(root);
            Check(Store.Saved.Count == 1 && Store.Saved.Get(9) == 1
                && JObject.Parse(File.ReadAllText(Store.FilePath))["TranslationFix"].Type == JTokenType.Boolean,
                "translation-only profile persists as a boolean");
            s.Set("TranslationFix", 0);
            s.Set("BatteryLossJPerCycle", 0);
            Store.Save(s);
            Check(Store.Read(Store.FilePath).Loss == 0 && Store.Saved.Count == 1
                && JObject.Parse(File.ReadAllText(Store.FilePath))["TranslationFix"] == null,
                "zero drain persists while translation override is removed");
            s.Set("BatteryLossJPerCycle", 400);
            s.Set("JoyPercent", 1325);
            Store.Save(s);
            JObject raw = JObject.Parse(File.ReadAllText(Store.FilePath));
            Check(raw["BatteryLossJPerCycle"] == null && (decimal)raw["JoyPercent"] == 13.25m, "JSON units");
            Check(Store.Read(Store.FilePath + ".bak").Loss == 0, "backup rotates");
            Store.Saved = new Settings();
            Store.Init(root);
            Check(Store.Saved.Same(s) && Store.Saved.Loss == -1 && !Store.Invalid, "restart from disk");
            // A failed verification of a new file must leave the current file intact.
            string previous = File.ReadAllText(Store.FilePath);
            s.Wheel = 99999;
            bool rejected = false;
            try { Store.Save(s); } catch (InvalidDataException) { rejected = true; }
            Check(rejected && File.ReadAllText(Store.FilePath) == previous && Store.Saved.Wheel == 0, "failed save isolation");
            Check(Directory.GetFiles(Path.GetDirectoryName(Store.FilePath), "*.tmp").Length == 0, "temp cleanup");
            Console.WriteLine("PASS zero leakage, decimal probability, restart, failed-save isolation");
        }

        static void InvalidData(string root)
        {
            foreach (string text in new[] { "{", "[]", "{}", "{\"Version\":2}",
                "{\"Version\":1,\"WheelW\":\"400\"}", "{\"Version\":1,\"KeepJournals\":1}",
                "{\"Version\":1,\"NoDreamGas\":1}", "{\"Version\":1,\"DreamGasType\":0}",
                "{\"Version\":1,\"DreamGasType\":30}", "{\"Version\":1,\"DreamGasType\":2.5}",
                "{\"Version\":1,\"TranslationFix\":1}",
                "{\"Version\":1,\"MutantSeedHarvest\":1}", "{\"Version\":1,\"MutantSeedAgriculture\":0}",
                "{\"Version\":1,\"ExuberantNaturalColor\":1}",
                "{\"Version\":1,\"ExuberantEffect\":true}", "{\"Version\":1,\"ExuberantEffect\":-1}",
                "{\"Version\":1,\"ExuberantEffect\":9}", "{\"Version\":1,\"ExuberantEffect\":2.5}",
                "{\"Version\":1,\"ExuberantEffectV2\":true}", "{\"Version\":1,\"ExuberantEffectV2\":-1}",
                "{\"Version\":1,\"ExuberantEffectV2\":6}", "{\"Version\":1,\"ExuberantEffectV2\":2.5}",
                "{\"Version\":1,\"ExuberantEffect\":7,\"ExuberantEffectV2\":7}",
                "{\"Version\":1,\"MutantSeedChancePercent\":-1}", "{\"Version\":1,\"MutantSeedChancePercent\":100.01}",
                "{\"Version\":1,\"MutantSeedChancePercent\":1.001}",
                "{\"Version\":1,\"SuitReturnSeconds\":-1}", "{\"Version\":1,\"SuitReturnSeconds\":61}",
                "{\"Version\":1,\"SuitReturnSeconds\":5.5}",
                "{\"Version\":1,\"DragKeepVisible\":1}", "{\"Version\":1,\"DragTintRGB\":16777217}",
                "{\"Version\":1,\"DragTintRGB\":-1}", "{\"Version\":1,\"DragFontPercent\":74}",
                "{\"Version\":1,\"DragTextRGB\":0}", "{\"Version\":1,\"DragTextRGB\":16777217}",
                "{\"Version\":1,\"DragEdgeRange\":0}", "{\"Version\":1,\"DragEdgeSpeed\":201}",
                "{\"Version\":1,\"DragRoomArea\":1}",
                "{\"Version\":1,\"MiningPercent\":1001}", "{\"Version\":1,\"JoyPercent\":12.345}",
                "{\"Version\":1,\"BatteryLossJPerCycle\":-1}", new string(' ', 65537) })
                ExpectBad(text);
            File.WriteAllText(Store.FilePath, "{");
            Store.Saved = new Settings { Wheel = 2200 };
            bool rejected = false;
            try { Store.Init(root); } catch (JsonException) { rejected = true; }
            Check(rejected && Store.Invalid && Store.Saved.Count == 0 && File.ReadAllText(Store.FilePath) == "{",
                "corrupt startup file preserved");
            Store.Save(new Settings());
            Check(!Store.Invalid && File.ReadAllText(Store.FilePath + ".bak") == "{", "explicit recovery");
            Console.WriteLine("PASS malformed, invalid, oversized files and explicit recovery");
        }

        static void DreamInputs()
        {
            var gas = Option.ByKey("DreamGasType");
            var journals = Option.ByKey("DreamJournalsPerCycle");
            var rate = Option.ByKey("DreamGasRateG");
            var free = Option.ByKey("NoDreamGas");
            var keep = Option.ByKey("KeepJournals");
            Check(free.IsToggle && !free.IsQuality && free.Stock == 0 && free.Off == 0, "gas opt-out defaults");
            Check(free.Parent == rate && gas.Parent == rate && keep.Parent == journals, "dream row ownership");
            // Preserve the numeric IDs in old profiles even if a DLC is currently inactive.
            string[] ids = { "Oxygen", "ContaminatedOxygen", "CarbonDioxide", "Hydrogen", "Methane",
                "ChlorineGas", "Steam", "SourGas", "EthanolGas", "MercuryGas", "SulfurGas",
                "PhosphorusGas", "SaltGas", "RockGas", "CarbonGas", "SuperCoolantGas", "AluminumGas",
                "CobaltGas", "CopperGas", "GoldGas", "IridiumGas", "IronGas", "LeadGas", "NickelGas",
                "NiobiumGas", "SteelGas", "TungstenGas", "ZincGas", "Fallout" };
            Check(gas.Min == 1 && gas.Max == ids.Length && gas.Stock == 1, "gas range and oxygen default");
            string path = Path.Combine(Path.GetDirectoryName(Store.FilePath), "dream.json");
            for (int n = 1; n <= ids.Length; n++)
            {
                File.WriteAllText(path, "{\"Version\":1,\"DreamGasType\":" + n + "}");
                var s = Store.Read(path);
                Check(Option.GasId(n) == ids[n - 1] && s.Get(gas) == (n == 1 ? gas.Off : n) &&
                    s.Get(free) == 0, "stable gas id " + n);
                Store.Save(s);
                var saved = JObject.Parse(File.ReadAllText(Store.FilePath));
                Check((n == 1 ? saved[gas.Key] == null : (int)saved[gas.Key] == n) &&
                    Store.Read(Store.FilePath).Same(s), "gas profile round trip " + n);
            }
            var fields = new[] { keep, journals, free, gas, rate };
            int[] values = { 1, 3, 1, 29, 735 };
            for (int mask = 0; mask < 32; mask++)
            {
                var s = new Settings();
                int fieldsChanged = 0;
                for (int i = 0; i < fields.Length; i++)
                    if ((mask & (1 << i)) != 0) { s.Set(fields[i], values[i]); fieldsChanged++; }
                bool journalChanged = (mask & 3) != 0, gasChanged = (mask & 28) != 0;
                int rows = (journalChanged ? 1 : 0) + (gasChanged ? 1 : 0);
                Check(s.Count == fieldsChanged && s.AdjustedCount == rows &&
                    s.Changed(journals) == journalChanged && s.Changed(rate) == gasChanged, "dream counts " + mask);
                Store.Save(s);
                var loaded = Store.Read(Store.FilePath);
                Check(loaded.Same(s), "dream combinations " + mask);
                for (int i = 0; i < fields.Length; i++)
                    Check(loaded.Get(fields[i]) == ((mask & (1 << i)) != 0 ? values[i] : fields[i].Off),
                        fields[i].Key + " independent value " + mask);
                loaded.Set(keep, 0);
                loaded.Set(free, 0);
                Check(loaded.Get(journals) == s.Get(journals) && loaded.Get(gas) == s.Get(gas) &&
                    loaded.Get(rate) == s.Get(rate), "re-enabling consumption preserves preferences " + mask);
                s.Set("TranslationFix", 1);
                Check(s.AdjustedCount == rows + 1, "unrelated adjustment " + mask);
            }
            Store.Save(new Settings());
            Console.WriteLine("PASS 29 stable gas IDs including legacy 1-7, 32 independent dream input combinations and row counts");
        }

        static void Controls()
        {
            int value;
            Check(Option.ByKey("WheelW").Parse("1,25", true, out value) && value == 1250, "kW -> W");
            Check(Option.ByKey("ReservoirKg").Parse(" 7.125 ", false, out value) && value == 7125, "t -> kg");
            Check(Option.ByKey("BatteryKJ").Parse("1.5", true, out value) && value == 1500, "MJ -> kJ");
            Check(Option.ByKey("BatteryLossJPerCycle").Parse("0.5", true, out value) && value == 300, "J/s -> J/cycle");
            Check(Option.ByKey("JoyPercent").Parse("13.25", false, out value) && value == 1325, "percent -> basis points");
            foreach (Option o in Option.All)
            {
                foreach (string text in new[] { null, "", "-", "-1", "NaN", "Infinity", "1,2.3", "1e99", "99999999" })
                    Check(!o.Parse(text, false, out value), o.Key + " invalid input");
                Check(o.At(-1) == o.Min && o.At(2) == o.Max, o.Key + " endpoints");
                int previous = o.Min;
                for (int i = 0; i <= 65536; ++i)
                {
                    int n = o.At(i / 65536f);
                    if (n < previous || n > o.Max || o.At(o.Position(n)) != n)
                        throw new InvalidOperationException(o.Key + " slider at " + i);
                    previous = n;
                }
                float pos = -1;
                for (int n = o.Min; n <= o.Max; ++n)
                {
                    float next = o.Position(n);
                    if (!(next > pos && next >= 0 && next <= 1))
                        throw new InvalidOperationException(o.Key + " position " + n);
                    pos = next;
                    if (!o.Parse(o.Format(n, false), false, out value) || value != n
                        || (o.Alt != null && (!o.Parse(o.Format(n, true), true, out value) || value != n)))
                        throw new InvalidOperationException(o.Key + " unit round-trip " + n);
                }
            }
            Console.WriteLine("PASS all canonical values and unit conversions, monotonic sliders and stable stops");
        }

        static void Joy()
        {
            int stock = (int)Math.Round(10000 * (1 - Math.Pow(1 - 0.05 / 24, 24)));
            Option joy = Option.ByKey("JoyPercent");
            Check(stock == 488 && joy.Stock == stock, "vanilla joy 4.88%");
            float pos = joy.Position(stock);
            Check(joy.At(pos) == stock && joy.At(pos - .002f) == stock && joy.At(pos + .002f) == stock,
                "dragging snaps to 4.88% within one pixel on a 500px track");
            Settings s = new Settings { Joy = 2000 };
            s.Set(joy.Key, joy.At(pos));
            Check(s.Count == 0 && s.Joy == 0, "dragging to stock joy removes override");
            int exact;
            Check(joy.Parse("4.89", false, out exact) && exact == 489, "manual entry unaffected by snapping");
            for (int n = 0; n <= 10000; ++n)
            {
                double cycle = 1 - Math.Pow(1 - Settings.PerCheck(n) / 100.0, 24);
                Check(Math.Abs(cycle * 10000 - n) < 0.001, "joy 24 rolls per cycle");
            }
            Console.WriteLine("PASS joy stock value and 10,001 cycle probabilities");
        }

        static void MutantSeeds()
        {
            var chance = Option.ByKey("MutantSeedChancePercent");
            var harvest = Option.ByKey("MutantSeedHarvest");
            var skill = Option.ByKey("MutantSeedAgriculture");
            var color = Option.ByKey("ExuberantNaturalColor");
            var effect = Option.ByKey("ExuberantEffect");
            foreach (var option in new[] { harvest, chance, skill, color, effect })
                Check(option.IsQuality && option.Category == "耕牧" && option.ExpansionOnly, option.Key + " location and DLC");
            var visual = new Settings();
            Check(color.IsToggle && color.Stock == 0 && visual.Get(color) == 0, "Exuberant keeps its tint by default");
            // Persisted IDs are stable, even where the picker inserts a new effect.
            var names = new[] { "原版","琥珀改色","蜜桃星芒","桃花瓣","轻烟","青桃星芒" };
            Check(!effect.IsToggle && effect.Min == 0 && effect.Max == names.Length-1 && effect.Stock == 0 &&
                visual.Get(effect) == 0, "default Exuberant effect");
            for (int tint = 0; tint <= 1; tint++)
            {
                visual.Set(color, tint);
                for (int n = 0; n < names.Length; n++)
                {
                    visual.Set(effect, n);
                    Store.Save(visual);
                    var read = Store.Read(Store.FilePath);
                    var raw = JObject.Parse(File.ReadAllText(Store.FilePath));
                    int parsed;
                    Check(read.Same(visual) && read.Get(color)==tint && read.Get(effect)==n &&
                        read.AdjustedCount==tint+(n==0?0:1) && effect.Format(n,false)==names[n] &&
                        effect.Parse(names[n],false,out parsed) && parsed==n && raw[effect.Key]==null &&
                        (n==0 ? raw["ExuberantEffectV2"]==null : (int)raw["ExuberantEffectV2"]==n),
                        "Exuberant independent color and effect " + tint + "/" + n);
                }
            }
            // Legacy 5 was Peach Petals. Only V2 5 may select Jade Sparkles.
            var migrated = new[] {0,0,0,2,0,3,0,1,4};
            for(int old=0;old<migrated.Length;old++)
            {
                var legacy = new JObject {{"Version",1},{effect.Key,old},{color.Key,true},{"WheelW",850}};
                string before = legacy.ToString();
                File.WriteAllText(Store.FilePath,before);
                var mapped = Store.Read(Store.FilePath);
                Check(mapped.Get(effect)==migrated[old] && mapped.Get(color)==1 && mapped.Wheel==850 &&
                    File.ReadAllText(Store.FilePath)==before,"read-only legacy effect migration "+old);
                Store.Save(mapped);
                var raw = JObject.Parse(File.ReadAllText(Store.FilePath));
                Check(raw[effect.Key]==null && Store.Read(Store.FilePath).Same(mapped) &&
                    (migrated[old]==0 ? raw["ExuberantEffectV2"]==null : (int)raw["ExuberantEffectV2"]==migrated[old]),
                    "migrated effect saved once "+old);
            }
            foreach(int n in new[]{0,1,2,3,4,5})
            {
                File.WriteAllText(Store.FilePath,new JObject {{"Version",1},{effect.Key,n==5?5:8},{"ExuberantEffectV2",n}}.ToString());
                Check(Store.Read(Store.FilePath).Get(effect)==n,"current key preferred over legacy "+n);
            }
            visual.Set(effect, effect.Stock);
            Console.WriteLine("PASS 12 Exuberant color/effect combinations, all 9 legacy values and key precedence");
            visual.Set(color, 1);
            Store.Save(visual);
            var saved = Store.Read(Store.FilePath);
            Check(saved.Get(color) == 1 && saved.Get(harvest) == 0 && saved.Count == 1, "color alone without seed harvesting");
            saved.Set(harvest, 1);
            saved.Set(color, 0);
            Store.Save(saved);
            var seedOnly = Store.Read(Store.FilePath);
            Check(seedOnly.Get(color) == 0 && seedOnly.Get(harvest) == 1 && seedOnly.Count == 1, "harvesting alone without color");
            Check(harvest.IsToggle && skill.IsToggle && !chance.IsToggle && chance.Stock == 1000 &&
                chance.Off == -1 && chance.Min == 0 && chance.Max == 10000, "seed defaults and range");
            foreach (int percent in new[] { 0, 1, 1000, 1234, 10000 })
            {
                var s = new Settings();
                s.Set(harvest, 1);
                s.Set(skill, 1);
                s.Set(chance, percent);
                Store.Save(s);
                var file = JObject.Parse(File.ReadAllText(Store.FilePath));
                Check(percent == 1000 ? file[chance.Key] == null : (decimal)file[chance.Key] == percent / 100m,
                    "seed JSON percentage " + percent);
                Check(Store.Read(Store.FilePath).Same(s), "seed round-trip " + percent);
                s.Set(harvest, 0);
                Store.Save(s);
                var off = Store.Read(Store.FilePath);
                Check(off.Get(harvest) == 0 && off.Get(skill) == 1 && off.Get(chance) == s.Get(chance),
                    "master off preserves seed preferences");
            }
            Check(Option.SeedHint(1000, false, true) == chance.Help &&
                Option.SeedHint(1000, true, true).Contains("43%") &&
                Option.SeedHint(9000, true, true).Contains("100%") &&
                Option.SeedHint(1234, true, false).Contains("12.34%"), "seed feedback");
            Console.WriteLine("PASS mutant seed settings, off, 0%, 0.01%, default, decimals, 100% and agriculture hints");
        }

        static void LegacyTubeOverlay()
        {
            const string legacy = @"{""Version"":1,""TubeNetwork"":true,""RailDirection"":true,""TubeLaunchKJ"":5,""TubeChargeKJ"":80}";
            File.WriteAllText(Store.FilePath, legacy);
            Settings settings = Store.Read(Store.FilePath);
            Check(settings.Count == 3 && settings.Get("RailDirection") == 1 && settings.Get("RailCargoVisibility")==0 &&
                settings.Get("TubeLaunchKJ") == 5 && settings.Get("TubeChargeKJ") == 80,
                "old tube overlay ignored without losing rail or energy settings");
            Check(File.ReadAllText(Store.FilePath) == legacy, "loading leaves old config intact");
            Store.Save(settings);
            JObject saved = JObject.Parse(File.ReadAllText(Store.FilePath));
            Check(saved["TubeNetwork"] == null && saved.Count == 4 && Store.Read(Store.FilePath).Same(settings),
                "only obsolete tube key dropped on explicit save");
            Console.WriteLine("PASS retired tube overlay, rail direction and independent entrance energy settings");
        }

        static void RailCargoVisibility()
        {
            var cargo=Option.ByKey("RailCargoVisibility");
            Check(cargo.IsQuality && cargo.IsToggle && !cargo.ExpansionOnly && cargo.Category=="概览" &&
                cargo.Stock==0 && cargo.Off==0 && cargo.Example==1,"cargo visibility defaults");
            var draft=new Settings();
            for(int mask=0;mask<4;mask++) {
                draft.Set("RailDirection",mask&1);
                draft.Set(cargo,mask>>1);
                Store.Save(draft);
                var read=Store.Read(Store.FilePath);
                Check(read.Get("RailDirection")== (mask&1) && read.Get(cargo)==(mask>>1) &&
                    read.AdjustedCount==(mask&1)+(mask>>1),"independent rail switches "+mask);
            }
            draft.Set(cargo,0);
            Store.Save(draft);
            var saved=JObject.Parse(File.ReadAllText(Store.FilePath));
            Check(saved[cargo.Key]==null && (bool)saved["RailDirection"],"cargo visibility reset preserves arrows");
            Console.WriteLine("PASS independent conveyor cargo visibility and direction settings, defaults and reset");
        }

        static void WallCover()
        {
            var keys=new[]{"WallHidesUtilities","PlateHidesUtilities","GlassHidesUtilities"};
            var original=new Settings();
            original.Set("RailCargoVisibility",1);
            original.Set("RailDirection",1);
            original.LiquidStyles["CrudeOil"]=1;
            Store.Save(original);
            var draft=Store.Read(Store.FilePath);
            foreach(string key in keys) {
                var o=Option.ByKey(key);
                Check(o.IsQuality && o.IsToggle && !o.ExpansionOnly && o.Category==Categories.Graphics &&
                    o.Stock==0 && o.Off==0 && o.Example==1 && draft.Get(o)==0,key+" location and default");
            }
            for(int mask=7;mask>=0;mask--) {
                int selected=0;
                for(int i=0;i<keys.Length;i++) {
                    int enabled=(mask>>i)&1;
                    draft.Set(keys[i],enabled);
                    selected+=enabled;
                }
                Store.Save(draft);
                var read=Store.Read(Store.FilePath);
                var raw=JObject.Parse(File.ReadAllText(Store.FilePath));
                Check(read.Same(draft) && read.AdjustedCount==original.AdjustedCount+selected,"wall count "+mask);
                for(int i=0;i<keys.Length;i++) {
                    int enabled=(mask>>i)&1;
                    Check(read.Get(keys[i])==enabled && (enabled==0?raw[keys[i]]==null:(bool)raw[keys[i]]),
                        "wall switch persistence "+keys[i]+" mask "+mask);
                }
            }
            Check(Store.Read(Store.FilePath).Same(original),"wall switches preserve previous cargo, arrows and liquid styles");
            Console.WriteLine("PASS all 8 wall cover combinations, independent persistence and reset");
        }

        static void DigBothLayers()
        {
            var dig=Option.ByKey("DigBothLayers");
            Check(dig.IsQuality && dig.IsToggle && !dig.ExpansionOnly && dig.Category==Categories.General &&
                dig.Stock==0 && dig.Off==0 && dig.Example==1,"two-layer digging location and default");
            var prior=new Settings();
            foreach(string key in new[]{"RememberToolFilters","FallingSand","NaturalTile","NaturalWall"}) prior.Set(key,1);
            Store.Save(prior);
            var draft=Store.Read(Store.FilePath);
            Check(draft.Get(dig)==0 && draft.Same(prior),"digging stays off for existing filter and terrain settings");
            draft.Set(dig,1);
            Store.Save(draft);
            var read=Store.Read(Store.FilePath);
            Check(read.Get(dig)==1 && read.Same(draft) && read.AdjustedCount==prior.AdjustedCount+1,
                "two-layer digging persists independently");
            read.Set(dig,0);
            Store.Save(read);
            Check(Store.Read(Store.FilePath).Same(prior) && JObject.Parse(File.ReadAllText(Store.FilePath))[dig.Key]==null,
                "digging reset keeps other preferences");
            Console.WriteLine("PASS independent two-layer digging, existing filters, terrain settings and reset");
        }

        static void RetiredQualitySettings()
        {
            string[] removed = { "DupeDescriptions", "PinOrder", "RestockBins", "NextRecipe",
                "AmmoThreshold", "ArtPreference", "PrintNumber", "CompactCodex", "TrapHydrogen", "CheckpointStock", "FilterCycle", "PixelPalette" };
            var legacy = JObject.Parse(@"{""Version"":1,""PodGoals"":true,""FacadeDefaults"":true,""WheelW"":800}");
            foreach (string key in removed) legacy[key] = true;
            File.WriteAllText(Store.FilePath, legacy.ToString());
            var settings = Store.Read(Store.FilePath);
            Check(settings.Count == 3 && settings.Get("PodGoals") == 1 &&
                settings.Get("FacadeDefaults") == 1 && settings.Wheel == 800, "retained settings");
            Check(File.ReadAllText(Store.FilePath) == legacy.ToString(), "no implicit profile rewrite");
            Store.Save(settings);
            var saved = JObject.Parse(File.ReadAllText(Store.FilePath));
            foreach (string key in removed) Check(saved[key] == null, key + " removed on save");
            Check(saved.Count == 4 && Store.Read(Store.FilePath).Same(settings), "retained settings roundtrip");
            Console.WriteLine("PASS "+removed.Length+" retired keys ignored until explicit save, pod scroll preserved");
        }

        static void SuitReturn()
        {
            var delay = Option.ByKey("SuitReturnSeconds");
            var walk = Option.ByKey("NearIdle");
            Check(delay.IsQuality && delay.Category == "复制人" && !delay.IsToggle &&
                Array.IndexOf(Option.All, delay) == Array.IndexOf(Option.All, walk) + 1, "suit delay below nearby idle");
            Check(delay.Min == 0 && delay.Max == 60 && delay.Step == 1 && delay.Stock == 6 &&
                delay.Off == -1 && new Settings().GetOrStock(delay) == 6, "suit delay range and default");
            var s = new Settings();
            s.Set(walk, 1);
            for (int seconds = 0; seconds <= 60; ++seconds)
            {
                s.Set(delay, delay.At(delay.Position(seconds)));
                Check(s.GetOrStock(delay) == seconds && s.Changed(delay) == (seconds != 6), "suit slider " + seconds);
            }
            foreach (int seconds in new[] { 0, 17, 60, 6 })
            {
                s.Set(delay, seconds);
                Store.Save(s);
                var json = JObject.Parse(File.ReadAllText(Store.FilePath));
                Check(seconds == 6 ? json[delay.Key] == null : (int)json[delay.Key] == seconds, "suit JSON " + seconds);
                var loaded = Store.Read(Store.FilePath);
                loaded.Set(walk, 0);
                Check(loaded.GetOrStock(delay) == seconds, "turning off walking preserves delay");
            }
            Store.Save(new Settings());
            Console.WriteLine("PASS suit delay 0-60, default 6, zero stays distinct, independent toggle");
        }

        static void DragSettings()
        {
            var fresh = new Settings();
            var tint = Option.ByKey("DragTintRGB");
            var ink = Option.ByKey("DragTextRGB");
            var area = Option.ByKey("DragRoomArea");
            Check(area.IsToggle && area.IsQuality && area.Category == Categories.General &&
                fresh.Get(area) == 0 && !fresh.Changed(area), "room area starts disabled");
            var font = Option.ByKey("DragFontPercent");
            var range = Option.ByKey("DragEdgeRange");
            var speed = Option.ByKey("DragEdgeSpeed");
            Check(fresh.Get("DragKeepVisible") == 1 && fresh.Get("DragTextContrast") == 0 &&
                fresh.Get(tint) == 0 && fresh.Get("DragEdgePan") == 0, "drag display defaults");
            Check(fresh.GetOrStock(font) == 100 && font.Min == 75 && font.Max == 200 &&
                fresh.GetOrStock(range) == 3 && range.Min == 1 && range.Max == 10 &&
                fresh.GetOrStock(speed) == 100 && speed.Min == 25 && speed.Max == 200, "drag slider defaults");
            int value;
            Check(fresh.GetOrStock(ink)==0x1000000 && ink.Format(ink.Stock,false)=="#FFFFFF" &&
                ink.Parse("#000000",false,out value) && value==1 && !ink.Parse("原版",false,out value),
                "text locks to white and accepts black, no per-tool sentinel");
            Check(tint.Format(0,false) == "原版" && tint.Format(1,false) == "#000000" &&
                tint.Format(0x1000000,false) == "#FFFFFF", "stock, black and white are distinct");
            Check(tint.Parse("  0aB2c3  ", false, out value) && value == 0x0AB2C3+1 &&
                tint.Parse("#000000", false, out value) && value == 1, "RGB input accepts optional hash and mixed case");
            foreach (string text in new[] { "12345", "#123", "#xxaa33", "##FFFFFF", "0xFF0000", "#888888FF", "FFFFFF0" })
                Check(!tint.Parse(text, false, out value), "invalid RGB " + text);
            var draft = fresh.Copy();
            draft.Set("DragKeepVisible", 0);
            draft.Set(ink,0x125A41+1);
            draft.Set(area, 1);
            draft.Set(range, 9);
            draft.Set(speed, 175);
            foreach (int rgb in new[] { 1, 0x58D4FF+1, 0x1000000, 0 })
            {
                draft.Set(tint, rgb);
                Check(fresh.Count == 0 && draft.Changed(tint) == (rgb != 0), "isolated tint draft");
                Store.Save(draft);
                var saved = Store.Read(Store.FilePath);
                var json = JObject.Parse(File.ReadAllText(Store.FilePath));
                Check(saved.Same(draft) && saved.Get(area) == 1 && saved.Get(tint) == rgb && saved.Get("DragEdgePan") == 0 &&
                    saved.GetOrStock(ink)==0x125A41+1 && saved.Get("DragTextContrast")==0 &&
                    saved.Get("DragKeepVisible") == 0 && saved.Get(range) == 9 && saved.Get(speed) == 175,
                    "retain selection and dormant pan settings");
                Check(rgb == 0 ? json[tint.Key] == null : (int)json[tint.Key] == rgb, "RGB JSON and reset");
            }
            draft.Set(area, 0);
            draft.Set(ink,ink.Stock);
            draft.Set("DragTextContrast",1);
            Store.Save(draft);
            Check(Store.Read(Store.FilePath).GetOrStock(ink)==0x1000000 &&
                Store.Read(Store.FilePath).Get("DragTextContrast")==1 && JObject.Parse(File.ReadAllText(Store.FilePath))[ink.Key]==null,
                "old white-text preference still locks to white without a custom RGB value");
            Check(JObject.Parse(File.ReadAllText(Store.FilePath))[area.Key] == null &&
                Store.Read(Store.FilePath).Get("DragKeepVisible") == 0, "room area resets independently");
            Store.Save(fresh);
            Console.WriteLine("PASS drag display, optional room area, RGB input, exact colour persistence and dormant edge pan presets");
        }

        static void PressureSettings()
        {
            var sensor=Option.ByKey("GasSensorMaxKg");
            var liquid=Option.ByKey("LiquidSensorMaxKg");
            Check(!sensor.IsQuality && !sensor.IsToggle && sensor.Category==Categories.Signals &&
                sensor.BuildingId=="LogicPressureSensorGas" && sensor.Stock==20 && sensor.Min==20 &&
                sensor.Max==1000 && sensor.Field==MachineField.SensorRange, "gas sensor numeric range");
            Check(!liquid.IsQuality && !liquid.IsToggle && liquid.Category==Categories.Signals &&
                liquid.BuildingId=="LogicPressureSensorLiquid" && liquid.Stock==2000 && liquid.Min==2000 &&
                liquid.Max==100000 && liquid.Field==MachineField.SensorRange, "liquid sensor numeric range");
            string path=Path.Combine(Path.GetDirectoryName(Store.FilePath),"pressure.json");
            File.WriteAllText(path,@"{""Version"":1,""HighPressure"":false}");
            Check(Store.Read(path).Count==0,"old gas sensor disabled");
            File.WriteAllText(path,@"{""Version"":1,""HighPressure"":true,""GasVentKg"":20,""HighVentKg"":100,""LiquidVentKg"":2000}");
            var migrated=Store.Read(path);
            Check(!migrated.Changed(liquid) && migrated.GetOrStock(liquid)==2000, "old switch only affects gas");
            Check(migrated.Count==4 && migrated.Get(sensor)==1000 && migrated.Get("GasVentKg")==20 &&
                migrated.Get("HighVentKg")==100 && migrated.Get("LiquidVentKg")==2000,"migrate old pressure settings");
            Store.Save(migrated);
            var json=JObject.Parse(File.ReadAllText(Store.FilePath));
            Check(json["HighPressure"]==null && (int)json[sensor.Key]==1000 && Store.Read(Store.FilePath).Same(migrated),
                "migrated setting saves only the number");
            foreach(int n in new[]{20,21,80,100,101,999,1000})
            {
                File.WriteAllText(path,@"{""Version"":1,""HighPressure"":true,""GasSensorMaxKg"":"+n+"}");
                Check(Store.Read(path).GetOrStock(sensor)==n,"explicit new range wins "+n);
            }
            ExpectBad(@"{""Version"":1,""GasSensorMaxKg"":19}");
            ExpectBad(@"{""Version"":1,""GasSensorMaxKg"":1001}");
            ExpectBad(@"{""Version"":1,""GasSensorMaxKg"":""永不超压""}");
            ExpectBad(@"{""Version"":1,""HighPressure"":1}");
            ExpectBad(@"{""Version"":1,""LiquidSensorMaxKg"":1999}");
            ExpectBad(@"{""Version"":1,""LiquidSensorMaxKg"":100001}");
            ExpectBad(@"{""Version"":1,""LiquidSensorMaxKg"":""永不超压""}");
            foreach(int n in new[]{2000,2001,10000,10001,99999,100000}) {
                var both=new Settings();
                both.Set(liquid,n);
                Check(both.GetOrStock(sensor)==20 && !both.Changed(sensor),"independent liquid setting");
                both.Set(sensor,80);
                Store.Save(both);
                var read=Store.Read(Store.FilePath);
                Check(read.GetOrStock(liquid)==n && read.Get(sensor)==80 && read.Changed(liquid)==(n!=2000),
                    "both sensors saved "+n);
                read.Set(sensor,sensor.Stock);
                Check(read.GetOrStock(liquid)==n && !read.Changed(sensor),"restore gas only");
                read.Set(liquid,liquid.Stock);
                Store.Save(read);
                Check(JObject.Parse(File.ReadAllText(Store.FilePath)).Count==1,"restored sensors leave no override");
            }
            var vents=new[]{"GasVentKg","HighVentKg","LiquidVentKg"};
            var defaults=new[]{2,20,1000};
            var draft=new Settings();
            for(int i=0;i<vents.Length;i++)
            {
                var o=Option.ByKey(vents[i]);
                int limit=10*defaults[i], value;
                Check(o.Stock==defaults[i] && o.NumericMax==limit && o.Field==MachineField.VentPressure &&
                    o.At(.90f)==limit && o.At(.94f)==limit && o.At(1f)==o.Max && o.Unlimited(o.Max),
                    "tenfold limit then unlimited "+o.Key);
                Check(o.Parse(limit.ToString(),false,out value) && value==limit &&
                    !o.Parse((limit+1).ToString(),false,out value) && o.Display(limit)==limit+" kg" &&
                    o.Display(o.Max)=="永不超压","no numeric shortcut or unit on unlimited "+o.Key);
                Check(o.StepValue(limit-1,1)==limit && o.StepValue(limit,1)==o.Max &&
                    o.StepValue(o.Max,1)==o.Max && o.StepValue(o.Max,-1)==limit &&
                    o.StepValue(limit,-1)==limit-o.Step,"reversible endpoint "+o.Key);
                ExpectBad(@"{""Version"":1,"""+o.Key+"\":"+(limit+1)+"}");
                draft.Set(o,limit);
                Store.Save(draft);
                Check(Store.Read(Store.FilePath).Same(draft) && (int)JObject.Parse(File.ReadAllText(Store.FilePath))[o.Key]==limit,
                    "finite endpoint is numeric "+o.Key);
                draft.Set(o,o.Max);
                Store.Save(draft);
                Check(Store.Read(Store.FilePath).Same(draft) && (string)JObject.Parse(File.ReadAllText(Store.FilePath))[o.Key]=="永不超压",
                    "independent unlimited setting "+o.Key);
            }
            Check(draft.AdjustedCount==3,"all three vent types independent");
            Store.Save(new Settings());
            Console.WriteLine("PASS gas-only migration, independent signal ranges and stock resets, tenfold limits and reversible unlimited stops");
        }

        static void ColonySettings()
        {
            var draft=new Settings();
            foreach (var key in new[]{"BuildFavorites","RememberToolFilters","WireLocator","FilterOutlets",
                "HighGasOverlay","CritterSpecies","LoaderRedStop","RefineryForecast","RailGunReturn","CargoReasons"})
            {
                var o=Option.ByKey(key);
                Check(!draft.Changed(o) && draft.Get(o)==0, "off by default "+key);
            }
            Check(Option.ByKey("LoaderRedStop").Category=="生产", "red signal in production");
            int count=0;
            foreach(var o in Option.All) if(o.Category==Categories.Springs)
            {
                Check(o.Scale==10 && o.Min*10==o.Stock && o.Max==10*o.Stock &&
                    !draft.Changed(o) && draft.GetOrStock(o)==o.Stock, "stock spring "+o.Key);
                Check(o.BuildingTitle.EndsWith(o.GroupId=="SpringGas"?" · 停喷气压":" · 停喷压力") &&
                    o.Help.Contains("调高") && o.Help.Contains("调低") &&
                    o.Help.Contains(o.GroupId=="SpringGas"?"喷气":o.GroupId=="SpringLiquid"?"喷液":
                        o.Key.StartsWith("GeyserKg_molten_")?"熔融金属":"岩浆"), "spring labels "+o.Key);
                count++;
            }
            Check(count==27,"spring types");
            var steam=Option.ByKey("GeyserKg_steam");
            var hot=Option.ByKey("GeyserKg_hot_steam");
            draft.Set(steam,73);
            draft.Set(hot,hot.Max);
            Store.Save(draft);
            var json=JObject.Parse(File.ReadAllText(Store.FilePath));
            Check((decimal)json[steam.Key]==7.3m && (decimal)json[hot.Key]==50m &&
                Store.Read(Store.FilePath).Same(draft),"decimal kg persistence");
            draft.Set(steam,steam.Off);
            Store.Save(draft);
            var restored=Store.Read(Store.FilePath);
            Check(restored.GetOrStock(steam)==50 && restored.Get(hot)==hot.Max &&
                restored.Count==1,"independent spring reset");
            Store.Save(new Settings());
            Console.WriteLine("PASS 10 opt-in controls, 27 stock springs, fractional kg and independent reset");
        }

        static void MiningHints()
        {
            const string prefix = "挖掘原版自然方块，";
            Check(Option.ByKey("MiningPercent").Help == prefix + "默认掉落", "initial mining label");
            Check(Option.MiningHint(50) == prefix + "默认掉落", "stock mining label");
            Check(Option.MiningHint(100) == prefix + "无损开采", "lossless mining label");
            const string amount = prefix + "将掉落原质量的 ";
            Check(Option.MiningHint(51) == amount + "51%" && Option.MiningHint(99) == amount + "99%", "percentage");
            Check(Option.MiningHint(101) == amount + "1.01 倍" && Option.MiningHint(125) == amount + "1.25 倍", "hundredths");
            Check(Option.MiningHint(120) == amount + "1.2 倍" && Option.MiningHint(200) == amount + "2 倍", "trim zeros");
            Check(Option.MiningHint(999) == amount + "9.99 倍" && Option.MiningHint(1000) == amount + "10 倍", "upper limit");
            Console.WriteLine("PASS mining hints including fractional multipliers under fr-FR");
        }

        static void RanchProbabilities(string root)
        {
            var others=new System.Collections.Generic.HashSet<string>(RanchCatalog.OtherIds);
            Check(others.Count==RanchCatalog.OtherIds.Length &&
                others.SetEquals(new[]{"Glom","Bee","Butterfly","Mosquito","SeaFairy"}),"released critters without diet settings");
            foreach(string id in others)
                Check(!RanchCatalog.Contains(id) && RanchCatalog.OtherName(id,true)!=id &&
                    RanchCatalog.OtherName(id,false)!=id,"distinct localized footer entry "+id);
            foreach(var row in Option.All)
                Check(row.BuildingId!="ShockWorm" && row.BirthTag!="ShockWormEgg","no unreleased critter settings");
            Console.WriteLine("PASS five released critters in the ranch footer, no prototype rows");
            var parents=new System.Collections.Generic.HashSet<string>();
            var baseline=new Settings { Wheel=850 };
            foreach(var first in Option.All)
            {
                var group=first.BirthGroup;
                if(group==null || group[0]!=first) continue;
                Check(group.Length>=2 && parents.Add(first.BuildingId),"unique offspring group "+first.Key);
                int stock=0;
                float raw=0;
                foreach(var o in group)
                {
                    Check(o.BirthGroup==group && o.BuildingId==first.BuildingId && o.BirthTag!=null &&
                        o.Min==0 && o.Max==1000 && o.Scale==10 && o.JsonScale==10,"chance metadata "+o.Key);
                    stock+=o.Stock;
                    raw+=o.BirthWeight;
                    baseline.Set(o,o.Example);
                }
                Check(stock==1000 && raw>0,"normalized stock "+first.Key);
                foreach(var o in group)
                    Check(Math.Abs(o.Stock-1000f*o.BirthWeight/raw)<1,"stock rounding "+o.Key);
            }
            Check(parents.Count==45 && parents.Contains("Moo") && parents.Contains("DieselMoo"),"egg and beckoning groups");
            RanchCatalog.Validate(baseline);

            int targets=0;
            foreach(var target in Option.All)
            {
                var group=target.BirthGroup;
                if(group==null) continue;
                targets++;
                var drag=baseline.Copy();
                var weights=RanchCatalog.Others(drag,target,null);
                for(int n=0;n<=1000;n++)
                {
                    RanchCatalog.SetChance(drag,target,n,weights);
                    int sum=0;
                    for(int i=0;i<group.Length;i++)
                    {
                        int value=drag.GetOrStock(group[i]);
                        sum+=value;
                        if(group[i]==target ? value!=n :
                            Math.Abs(value*(1000-target.Example)-group[i].Example*(1000-n))>=1000-target.Example)
                            throw new InvalidOperationException("Offspring share "+target.Key+" at "+n+" / "+group[i].Key);
                    }
                    if(sum!=1000) throw new InvalidOperationException("Offspring total "+target.Key+" at "+n);
                }
                // A fresh gesture at 100% has no live alternatives. Fall back
                // to stock or, for the Ice Belly's zero-weight variant, equal shares.
                var recovered=RanchCatalog.Others(drag,target,null);
                for(int i=0;i<group.Length;i++)
                    Check(recovered[i]==(group[i]==target?0:target.Stock==1000?1:group[i].Stock),"zero fallback "+target.Key);
                RanchCatalog.SetChance(drag,target,0,recovered);
                Check(drag.GetOrStock(target)==0,"allow zero "+target.Key);
                RanchCatalog.Validate(drag);
                // Reusing the original drag snapshot must recover the starting
                // proportions exactly, even after the other entries hit zero.
                RanchCatalog.SetChance(drag,target,target.Example,weights);
                Check(drag.Same(baseline),"drag round trip and unrelated settings "+target.Key);
            }

            var custom=baseline.Copy();
            var hatch=Option.ByKey("RanchBirth_Hatch_HatchEgg");
            var moo=Option.ByKey("RanchBirth_DieselMoo_GassyMoo");
            RanchCatalog.SetChance(custom,hatch,0,RanchCatalog.Others(custom,hatch,null));
            RanchCatalog.SetChance(custom,moo,317,RanchCatalog.Others(custom,moo,null));
            Store.Save(custom);
            Store.Init(root);
            var read=Store.Read(Store.FilePath);
            var json=JObject.Parse(File.ReadAllText(Store.FilePath));
            Check(read.Same(custom) && Store.Saved.Same(custom) && (decimal)json[hatch.Key]==0m &&
                (decimal)json[moo.Key]==31.7m,"egg and call percentages survive restart");
            json[moo.Key]=31.8m;
            ExpectBad(json.ToString());
            var invalid=read.Copy();
            invalid.Set(moo,316);
            bool rejected=false;
            try { Store.Save(invalid); } catch(InvalidDataException) { rejected=true; }
            Check(rejected && Store.Saved.Same(custom) && Store.Read(Store.FilePath).Same(custom),"reject unbalanced saves atomically");

            Predicate<Option> noMerpip=o=>o.BirthTag!="SquirrelAquaticEgg";
            foreach(string parent in new[]{"Squirrel","SquirrelHug"})
            {
                var group=Option.ByKey("RanchBirth_"+parent+"_SquirrelEgg").BirthGroup;
                var s=read.Copy();
                // Saved 50/30/20 becomes 62.5/37.5 in the base game view.
                Check(RanchCatalog.VisibleChance(s,group[0],noMerpip)==625 &&
                    RanchCatalog.VisibleChance(s,group[1],noMerpip)==375 && s.Same(read),"hidden DLC preserved "+parent);
                RanchCatalog.SetChance(s,group[2],1000,RanchCatalog.Others(s,group[2],null));
                Check(RanchCatalog.VisibleChance(s,group[0],noMerpip)==group[0].Stock &&
                    RanchCatalog.VisibleChance(s,group[1],noMerpip)==group[1].Stock &&
                    s.GetOrStock(group[2])==1000,"hidden only falls back without editing "+parent);
                for(int i=0;i<2;i++)
                {
                    var weights=RanchCatalog.Others(s,group[i],noMerpip);
                    for(int n=0;n<=1000;n++)
                    {
                        RanchCatalog.SetChance(s,group[i],n,weights);
                        Check(s.GetOrStock(group[i])==n && s.GetOrStock(group[1-i])==1000-n &&
                            s.GetOrStock(group[2])==0,"no hidden DLC share "+parent);
                    }
                }
            }
            foreach(var o in hatch.BirthGroup) read.Set(o,o.Stock);
            Store.Save(read);
            var restored=Store.Read(Store.FilePath);
            foreach(var o in hatch.BirthGroup) Check(!restored.Changed(o),"restored "+o.Key);
            foreach(var o in Option.All) if(o.BirthGroup!=hatch.BirthGroup)
                Check(restored.Get(o)==custom.Get(o),"independent group reset "+o.Key);
            foreach(var o in Option.All) if(o.BirthGroup!=null) restored.Set(o,o.Stock);
            Store.Save(restored);
            Check(Store.Read(Store.FilePath).Same(new Settings { Wheel=850 }),"remove only offspring overrides");
            Store.Save(new Settings());
            Console.WriteLine("PASS {0} offspring groups, {1} targets × 1001 values, zero recovery, DLC, persistence and reset",parents.Count,targets);
        }

        public static void Run(string root, string jsonAssembly)
        {
            Check(typeof(JObject).Assembly.Location == jsonAssembly, "game Json.NET loaded");
            CultureInfo original = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                string other = Path.Combine(root, "config", "UnrelatedMod", "settings.json");
                const string unrelated = @"{""Version"":1,""WheelW"":2250,""TranslationFix"":true}";
                Directory.CreateDirectory(Path.GetDirectoryName(other));
                File.WriteAllText(other, unrelated);
                Store.Init(root);
                Check(Store.FilePath == Path.Combine(root, "config", "Hj341.OxygenOptional", "settings.json"),
                    "own settings path only");
                Defaults();
                Metadata();
                Drafts(root);
                Persistence(root);
                InvalidData(root);
                DreamInputs();
                Check(File.ReadAllText(other) == unrelated, "unrelated settings untouched");
                Controls();
                MutantSeeds();
                MiningHints();
                Joy();
                LegacyTubeOverlay();
                RailCargoVisibility();
                WallCover();
                DigBothLayers();
                RetiredQualitySettings();
                SuitReturn();
                DragSettings();
                PressureSettings();
                ColonySettings();
                TerrainAndRadiation();
                RanchProbabilities(root);
            }
            finally { Thread.CurrentThread.CurrentCulture = original; }
        }
    }
}
