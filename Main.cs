using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppInterop.Runtime.InteropTypes;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(JunCook.Main), "Jun Cook", "0.3.0", "UtopiaTools")]
[assembly: MelonGame("IncontinentCell", "My Dystopian Robot Girlfriend")]

namespace JunCook
{
    [HarmonyPatch(typeof(InteractState))]
    public static class InteractPatch
    {
        [HarmonyPatch("EnterState")]
        [HarmonyPostfix]
        public static void AfterEnterState(InteractState __instance)
        {
            try
            {
                if (__instance == null || __instance._interactStaticGui == null) return;
                ButtonList list = __instance._interactStaticGui.ButtonList;
                if (list == null) return;
                var modList = ((Il2CppObjectBase)list).Cast<IModificationPeriodButtonList>();
                ButtonListWrapper w = modList.AddButton(0, (CommonButtonColorType)0);
                w.SetText(Main.AskCookText());
                w.OnClick = new System.Action(Main.OpenMenu);
                list.UpdateCurrentButtonState();
                MelonLogger.Msg("[JUNCOOK] button added");
            }
            catch (Exception e) { MelonLogger.Warning("[JUNCOOK] inject button failed: " + (e.InnerException ?? e).Message); }
        }
    }

    [HarmonyPatch(typeof(Il2Cpp.GameStateMachine))]
    public static class StateMachinePatch
    {
        [HarmonyPatch("ChangeState")]
        [HarmonyPostfix]
        public static void Post(Il2Cpp.GameState __0)
        {
            try
            {
                if (__0 != null) Main.OnStateChanged(__0);
            }
            catch (Exception e) { MelonLogger.Warning("[JUNCOOK] state hook err: " + (e.InnerException ?? e).Message); }
        }
    }

    public class Main : MelonMod
    {
        private const string TAG = "[JUNCOOK]";
        private const int DailyLimit = 6;
        private static readonly float[] TierQuality = { 0.4f, 0.6f, 0.8f, 1f };

        private static void Log(string m) { try { MelonLogger.Msg(TAG + " " + m); } catch { } }
        private static void Warn(string m) { try { MelonLogger.Warning(TAG + " " + m); } catch { } }

        private class Dish
        {
            public string Key;
            public string Name;
            public string NameEn;
            public object Song;
            public object Recipe;
            public object DishId;
        }

        private static readonly List<Dish> _dishes = new List<Dish>();
        private static readonly List<Dish> _avail = new List<Dish>();
        private static object _gv;
        private static object _gs;
        private static bool _ready;
        private static bool _menuOpen;
        private static bool _cg;
        private static float _cgT1;
        private static float _cgStart;
        private static float _cgDur = 2.2f;
        private const float CgFadeIn = 0.45f;
        private const float CgFadeOut = 0.45f;
        private static GUIStyle _label, _title, _dim;
        private static object _eventSystem;
        private static bool _gameUiDisabled;
        private static string _pendingPopup;
        private static string _autoPopup;
        private static string _cfgPath;
        private static string _linesPath;
        private static string _cgDir;
        private static string _cgCfgPath;
        private static readonly Dictionary<int, string> _cgFiles = new Dictionary<int, string>();
        private static readonly Dictionary<int, Texture2D> _cgTexCache = new Dictionary<int, Texture2D>();
        private static Texture2D _showCgTex;
        private static readonly Dictionary<string, string> _templates = new Dictionary<string, string>();
        private static readonly string[] TierNames = { "最差", "一般", "优", "完美" };
        private const string DefaultManual = "{dish}\n\n品质：{tier}（{quality}）\n时间 +{minutes} 分钟\n已加入背包\nJun 的厨艺提升了一点";
        private const string DefaultAutoOk = "你回到家，Jun 告诉你：\n\n「你不在的时候，我把「{dish}」做好了」\n\n品质：{tier}（{quality}）\n已放进你的背包\nJun 的厨艺提升了一点";
        private const string DefaultAutoOkSex = "Jun 凑过来告诉你：\n\n「刚刚我把「{dish}」做好了」\n\n品质：{tier}（{quality}）\n已放进你的背包\nJun 的厨艺提升了一点";
        private const string DefaultAutoFail = "你回到家，Jun 告诉你：\n\n「你不在的时候我本来想做点吃的……\n{dish}」\n\n可惜失败了……\nJun 的厨艺提升了一点";
        private const string DefaultAutoFailSex = "Jun 凑过来告诉你：\n\n「刚刚我想做点吃的……\n{dish}」\n\n可惜失败了……\nJun 的厨艺提升了一点";
        private static bool _autoOn = true;
        private static int _chanceFish = 30;
        private static int _chanceAlone = 20;
        private static int _chanceAfterSex = 25;
        private static int _failChance = 20;
        private static int _skillPerCook = 1;
        private static int _successChance = -1;
        private static int _skillManual = -1;
        private static int _skillAuto = -1;
        private static string _weightsPath;
        private static string _uiPath;
        private static bool _uiEn = true;
        private static int _fontSize = 14;
        private static readonly int[] FontSizes = { 12, 14, 16, 18, 20 };
        private static readonly string[] TierNamesEn = { "Worst", "Normal", "Good", "Perfect" };
        private const string DefaultManualEn = "{dish}\n\nQuality: {tier} ({quality})\nTime +{minutes} min\nAdded to inventory\nJun's cooking skill improved a bit";
        private const string DefaultAutoOkEn = "When you get home, Jun tells you:\n\n\"While you were out, I made {dish}.\"\n\nQuality: {tier} ({quality})\nAdded to your inventory\nJun's cooking skill improved a bit";
        private const string DefaultAutoOkSexEn = "Jun comes over and says:\n\n\"I just made {dish}.\"\n\nQuality: {tier} ({quality})\nAdded to your inventory\nJun's cooking skill improved a bit";
        private const string DefaultAutoFailEn = "When you get home, Jun tells you:\n\n\"I tried to cook something while you were out... {dish}\"\n\nBut it failed...\nJun's cooking skill improved a bit";
        private const string DefaultAutoFailSexEn = "Jun comes over and says:\n\n\"I tried to cook something... {dish}\"\n\nBut it failed...\nJun's cooking skill improved a bit";
        private static readonly Dictionary<string, double> _weights = new Dictionary<string, double>();
        private static DateTime _lastCfgLoad = DateTime.MinValue;
        private static bool _tripFishing;
        private static bool _tripOutside;
        private static bool _atHome;
        private static bool _sawFrick;
        private static bool _afterSexPending;
        private static int _afterSexAtTime;
        private static int _afterSexDelayMin = 30;
        private static readonly System.Random _rng = new System.Random();

        public override void OnInitializeMelon()
        {
            Log("loaded v0.3");
            EnsureConfig();
            LoadAutoConfig();
            EnsureLinesConfig();
            LoadLinesConfig();
            EnsureCgConfig();
            LoadCgConfig();
            LoadWeightsConfig();
            EnsureUiConfig();
            LoadUiConfig();
            MelonCoroutines.Start(InitLoop());
        }

        public override void OnGUI()
        {
            try
            {
                if (_menuOpen) DrawMenu();
                if (_cg) DrawBlackout();
            }
            catch (Exception e) { Warn("gui err: " + (e.InnerException ?? e).Message); }
        }

        public static void OpenMenu()
        {
            try
            {
                if (!_ready) { Log("not ready"); return; }
                _menuOpen = true;
                SetGameUiBlocked(true);
                RefreshAvail();
            }
            catch (Exception e) { Warn("open menu err: " + e.Message); }
        }

        private static object AsItem(object o)
        {
            if (o == null) return null;
            if (o is Il2Cpp.Item) return o;
            var b = o as Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase;
            if (b != null)
            {
                try { var it = b.TryCast<Il2Cpp.Item>(); if (it != null) return it; } catch { }
            }
            return o;
        }

        private static string SafeToString(object o)
        {
            try { return (Call(o, "ToString") as string) ?? ""; } catch { return ""; }
        }

        private static string IngredientSummary(Dish d)
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                var im = GetMember(_gv, "itemManager");
                foreach (var ing in Iterate(GetMember(d.Recipe, "AllIngredients")))
                {
                    bool opt = AsBool(GetMember(ing, "IsOptional"));
                    int need = AsInt(GetMember(ing, "Count"));
                    int avail = 0;
                    foreach (var it in Iterate(Call(ing, "FindInInventory", im))) avail += AsInt(Call(it, "GetCount"));
                    if (sb.Length > 0) sb.Append("; ");
                    sb.Append(need).Append(opt ? "opt" : "").Append("/").Append(avail);
                }
                return sb.Length == 0 ? "(none)" : sb.ToString();
            }
            catch (Exception e) { return "err:" + (e.InnerException ?? e).Message; }
        }

        private static void RefreshAvail()
        {
            _avail.Clear();
            foreach (var d in _dishes)
            {
                bool unlocked = false;
                try { unlocked = AsBool(GetMember(d.Song, "IsUnlocked")); } catch { }
                if (!unlocked) continue;
                if (CanCook(d)) _avail.Add(d);
            }
            Log("available dishes: " + _avail.Count + " / " + _dishes.Count);
        }

        private static void CloseMenu()
        {
            _menuOpen = false;
            SetGameUiBlocked(false);
        }

        private static void DrawBlackout()
        {
            if (Time.unscaledTime >= _cgT1)
            {
                _cg = false;
                if (_pendingPopup != null)
                {
                    var msg = _pendingPopup;
                    _pendingPopup = null;
                    ShowPopup(msg);
                }
                return;
            }
            var oc = GUI.color;
            var full = new Rect(0, 0, Screen.width, Screen.height);
            GUI.color = Color.black;
            GUI.Box(full, "");
            if (_showCgTex != null)
            {
                float t = Time.unscaledTime - _cgStart;
                float a = 1f;
                if (t < CgFadeIn) a = Mathf.Clamp01(t / CgFadeIn);
                else if (t > _cgDur - CgFadeOut) a = Mathf.Clamp01((_cgDur - t) / CgFadeOut);
                try
                {
                    GUI.color = new Color(1f, 1f, 1f, a);
                    GUI.DrawTexture(full, _showCgTex, ScaleMode.ScaleAndCrop, true);
                }
                catch { }
            }
            GUI.color = oc;
        }

        private static void ShowPopup(string text)
        {
            try
            {
                var ui = Il2Cpp.UiOverlay.Instance;
                if (ui == null) { Warn("no UiOverlay"); return; }
                Call(ui, "OkPopup", T("Jun 的厨艺", "Jun's Cooking"), text, null);
            }
            catch (Exception e) { Warn("popup err: " + (e.InnerException ?? e).Message); }
        }

        private static void EnsureStyles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { fontSize = _fontSize, richText = false };
            _label.normal.textColor = Color.white;
            _title = new GUIStyle(GUI.skin.label) { fontSize = _fontSize + 3 };
            _title.normal.textColor = Color.white;
            _dim = new GUIStyle(GUI.skin.label) { fontSize = Math.Max(8, _fontSize - 1) };
            _dim.normal.textColor = new Color(0.75f, 0.75f, 0.75f);
        }

        private static int _hitFrame = -1;

        private static bool Hit(Rect r)
        {
            if (_hitFrame == Time.frameCount) return false;
            try
            {
                var e = Event.current;
                if (e != null && e.type == EventType.MouseDown && r.Contains(e.mousePosition))
                {
                    _hitFrame = Time.frameCount;
                    return true;
                }
            }
            catch { }
            try
            {
                if (Input.GetMouseButtonDown(0))
                {
                    var mp = Input.mousePosition;
                    if (r.Contains(new Vector2(mp.x, Screen.height - mp.y)))
                    {
                        _hitFrame = Time.frameCount;
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool DrawButton(Rect r, string text, bool enabled = true)
        {
            var oc = GUI.color;
            if (!enabled) GUI.color = new Color(0.5f, 0.5f, 0.55f, 1f);
            GUI.Box(r, "");
            GUI.Label(new Rect(r.x + 8, r.y + 5, r.width - 16, r.height - 10), text, _label);
            GUI.color = oc;
            return enabled && Hit(r);
        }

        private static void DrawMenu()
        {
            EnsureStyles();
            float fs = _fontSize;
            float rowH = Math.Max(34f, fs + 24f);
            float btnH = Math.Max(32f, fs + 18f);
            float titleH = fs + 18f;
            float dimH = fs + 10f;

            float pw = 560f, ph = Math.Min(620f, Screen.height - 120f);
            float px = (Screen.width - pw) / 2f, py = 70f;

            var oc = GUI.color;
            GUI.color = new Color(0.03f, 0.03f, 0.06f, 0.95f);
            GUI.Box(new Rect(px, py, pw, ph), "");
            GUI.color = oc;

            var cd = GetMember(_gv, "customData");
            int day = (int)_gv.GetType().GetProperty("Day").GetValue(_gv);
            int savedDay = AsInt(Call(cd, "GetIntSpecialVariableOrDefault", "jun_cook_day", -1));
            int today = savedDay == day ? AsInt(Call(cd, "GetIntSpecialVariableOrDefault", "jun_cook_today", 0)) : 0;
            int left = DailyLimit - today;

            GUI.Label(new Rect(px + 14, py + 10, pw - 28, titleH), T("让 Jun 做饭", "Ask Jun to Cook"), _title);
            GUI.Label(new Rect(px + 14, py + 10 + titleH, pw - 28, dimH),
                T("今天还能做 " + left + " 道", "Can cook " + left + " more today"), _dim);

            float y = py + 10 + titleH + dimH + 6f;
            float bottomY = py + ph - btnH - 14f;
            int shown = 0;
            foreach (var d in _avail)
            {
                if (y + rowH > bottomY) break;
                int attempts = AsInt(Call(cd, "GetIntSpecialVariableOrDefault", "jun_cook_n_" + d.Key, 0));
                var r = new Rect(px + 14, y, pw - 28, rowH);
                string dName = (_uiEn && !string.IsNullOrEmpty(d.NameEn)) ? d.NameEn : d.Name;
                if (DrawButton(r, dName + T("   (做过 " + attempts + " 次)", "   (cooked " + attempts + " times)"), left > 0))
                {
                    if (left <= 0) Log("daily limit reached");
                    else { StartCook(d); return; }
                }
                y += rowH + 4f;
                shown++;
            }

            if (shown == 0)
                GUI.Label(new Rect(px + 14, y, pw - 28, dimH),
                    T("没有可以做的菜（需要已解锁且有足够的原料）", "No dishes available (need unlocked & enough ingredients)"), _dim);

            float by = py + ph - btnH - 10f;
            float bw1 = Math.Max(110f, fs * 4.2f);
            float bw2 = Math.Max(140f, fs * 6.2f);
            float bw3 = Math.Max(130f, fs * 6.0f);
            if (DrawButton(new Rect(px + 14, by, bw1, btnH), T("关闭", "Close")))
                CloseMenu();
            if (DrawButton(new Rect(px + 14 + bw1 + 8, by, bw2, btnH), T("字体: ", "Font: ") + _fontSize))
            {
                int idx = 0;
                for (int i = 0; i < FontSizes.Length; i++) if (FontSizes[i] == _fontSize) idx = i;
                _fontSize = FontSizes[(idx + 1) % FontSizes.Length];
                _label = null; _title = null; _dim = null;
                SaveUiConfig();
            }
            if (DrawButton(new Rect(px + 14 + bw1 + 8 + bw2 + 8, by, bw3, btnH), _uiEn ? "语言: 中文" : "Lang: English"))
            {
                _uiEn = !_uiEn;
                SaveUiConfig();
            }
        }

        private static void StartCook(Dish d)
        {
            try
            {
                var cd = GetMember(_gv, "customData");
                int day = (int)_gv.GetType().GetProperty("Day").GetValue(_gv);
                int savedDay = AsInt(Call(cd, "GetIntSpecialVariableOrDefault", "jun_cook_day", -1));
                int today = savedDay == day ? AsInt(Call(cd, "GetIntSpecialVariableOrDefault", "jun_cook_today", 0)) : 0;
                if (today >= DailyLimit) { Log("daily limit reached"); return; }

                var used = GetConsumeList(d);
                if (used == null) { Log("ingredients not enough"); return; }

                int attempts = AsInt(Call(cd, "GetIntSpecialVariableOrDefault", "jun_cook_n_" + d.Key, 0));
                int skill = AsInt(Call(cd, "GetIntSpecialVariableOrDefault", "jun_cook_skill", 0));
                int tier = ComputeTier(attempts, skill);
                float quality = TierQuality[Math.Max(0, Math.Min(3, tier))];

                Call(cd, "SetIntSpecialVariable", "jun_cook_n_" + d.Key, attempts + 1);
                int gainM = _skillManual >= 0 ? _skillManual : _skillPerCook;
                Call(cd, "SetIntSpecialVariable", "jun_cook_skill", skill + gainM);
                Call(cd, "SetIntSpecialVariable", "jun_cook_today", today + 1);
                Call(cd, "SetIntSpecialVariable", "jun_cook_day", day);

                try
                {
                    Log("dish quality = " + quality.ToString("0.00") + " (tier " + tier + ")");
                    var item = Activator.CreateInstance(FindType("Item"), new object[] { d.DishId, quality });
                    try
                    {
                        var ilList = new Il2CppSystem.Collections.Generic.List<Il2Cpp.Item>();
                        foreach (var u in used)
                        {
                            var ui = u as Il2Cpp.Item;
                            if (ui != null) ilList.Add(ui);
                        }
                        var asEnum = ((Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)ilList)
                            .Cast<Il2CppSystem.Collections.Generic.IEnumerable<Il2Cpp.Item>>();
                        Call(item, "FillDishData", quality, (object)asEnum);
                        Log("dish data filled: " + ilList.Count + " sub-item(s)");
                    }
                    catch (Exception e) { Warn("filldish err: " + (e.InnerException ?? e).Message); }

                    var im = GetMember(_gv, "itemManager");
                    var loc = Enum.Parse(FindType("ItemLocationEnum"), "Carried");
                    Call(im, "AddItem", item, loc);
                    Log("added item: " + (Call(item, "ToString") as string ?? d.Name));
                }
                catch (Exception e) { Warn("add item err: " + (e.InnerException ?? e).Message); }

                if (!ConsumeList(used)) Log("consume failed");

                int mins = _rng.Next(0, 61);
                if (mins > 0 && _gs != null)
                {
                    try { Call(_gs, "AddTime", mins); Log("time +" + mins + "m"); }
                    catch (Exception e) { Warn("add time err: " + (e.InnerException ?? e).Message); }
                }

                _pendingPopup = FillTpl(ChooseTpl("manual_success", DefaultManual, DefaultManualEn), d, tier, quality, mins);

                Log("cooked " + d.Name + " attempts=" + attempts + " tier=" + tier + " time+" + mins + "m");

                CloseMenu();
                _cg = true;
                _cgStart = Time.unscaledTime; _cgDur = 2.2f; _cgT1 = _cgStart + _cgDur;
                _showCgTex = GetCgTexture(tier);
            }
            catch (Exception e) { Warn("cook err: " + (e.InnerException ?? e).Message); }
        }

        private static int ComputeTier(int attempts, int skill)
        {
            double s = Math.Min(1.0, 0.15 + 0.085 * attempts + 0.01 * skill);
            double[] w = { (1 - s) * 0.8 + 0.1, 0.3, 0.15 + 0.4 * s, 0.05 + 0.7 * s };
            double total = w.Sum();
            double u = _rng.NextDouble() * total;
            double acc = 0;
            for (int i = 0; i < 4; i++)
            {
                acc += w[i];
                if (u <= acc) return i;
            }
            return 3;
        }

        private static object BuildExec(Dish d)
        {
            var reType = FindType("RecipeExecution");
            var re = Activator.CreateInstance(reType, new object[] { d.Recipe });
            var im = GetMember(_gv, "itemManager");
            Call(re, "FillRecipeExecution", im);
            return re;
        }

        private static bool CanCook(Dish d)
        {
            if (d.Recipe == null) return false;
            try
            {
                var re = BuildExec(d);
                return AsBool(Call(re, "CanBeCooked"));
            }
            catch (Exception e) { Warn("cancook err: " + (e.InnerException ?? e).Message); return false; }
        }

        private static List<object> GetConsumeList(Dish d)
        {
            try
            {
                var re = BuildExec(d);
                if (!AsBool(Call(re, "CanBeCooked"))) return null;

                var cons = Call(re, "GetConsumeItemsEnumerator");
                var used = new List<object>();
                foreach (var it in Iterate(cons))
                {
                    var item = AsItem(it);
                    if (item != null) used.Add(item);
                }
                return used;
            }
            catch (Exception e) { Warn("consume list err: " + (e.InnerException ?? e).Message); return null; }
        }

        private static bool ConsumeList(List<object> used)
        {
            try
            {
                var byPtr = new Dictionary<long, object>();
                var counts = new Dictionary<long, int>();
                foreach (var item in used)
                {
                    long ptr = 0;
                    try { ptr = Convert.ToInt64(GetMember(item, "Pointer")); } catch { }
                    if (ptr == 0) ptr = item.GetHashCode();
                    if (!counts.ContainsKey(ptr)) { counts[ptr] = 0; byPtr[ptr] = item; }
                    counts[ptr]++;
                }
                Log("consume plan: " + used.Count + " item(s), " + counts.Count + " type(s)");

                var im = GetMember(_gv, "itemManager");
                bool all = true;
                foreach (var kv in counts)
                {
                    bool ok = AsBool(Call(im, "ConsumeItem", byPtr[kv.Key], kv.Value));
                    if (!ok) { all = false; Warn("ConsumeItem failed for " + SafeToString(byPtr[kv.Key])); }
                }
                return all;
            }
            catch (Exception e) { Warn("consume err: " + (e.InnerException ?? e).Message); return false; }
        }

        private static string T(string zh, string en) { return _uiEn ? en : zh; }

        private static void EnsureUiConfig()
        {
            try
            {
                _uiPath = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook_ui.txt");
                if (File.Exists(_uiPath)) return;
                File.WriteAllText(_uiPath, "# lang = zh | en\nlang=en\nfont_size=14\n", new System.Text.UTF8Encoding(true));
            }
            catch (Exception e) { Warn("ui create err: " + e.Message); }
        }

        private static void LoadUiConfig()
        {
            try
            {
                if (_uiPath == null) _uiPath = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook_ui.txt");
                if (!File.Exists(_uiPath)) { EnsureUiConfig(); return; }
                foreach (var raw in File.ReadAllLines(_uiPath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var k = line.Substring(0, eq).Trim().ToLowerInvariant();
                    var v = line.Substring(eq + 1).Trim().ToLowerInvariant();
                    if (k == "lang") _uiEn = v == "en";
                    else if (k == "font_size") { int iv; if (int.TryParse(v, out iv)) _fontSize = Math.Max(8, Math.Min(32, iv)); }
                }
            }
            catch (Exception e) { Warn("ui load err: " + e.Message); }
        }

        private static void SaveUiConfig()
        {
            try
            {
                if (_uiPath == null) _uiPath = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook_ui.txt");
                File.WriteAllText(_uiPath, "# lang = zh | en\nlang=" + (_uiEn ? "en" : "zh") + "\nfont_size=" + _fontSize + "\n",
                    new System.Text.UTF8Encoding(true));
            }
            catch (Exception e) { Warn("ui save err: " + e.Message); }
        }

        public static string AskCookText() { return T("让她做饭", "Ask her to cook"); }

        private static string ChooseTpl(string key, string defZh, string defEn)
        {
            try
            {
                string v;
                if (_templates.TryGetValue(key, out v) && !string.IsNullOrEmpty(v))
                {
                    if (_uiEn && v == defZh) return defEn;
                    if (!_uiEn && v == defEn) return defZh;
                    return v;
                }
            }
            catch { }
            return _uiEn ? defEn : defZh;
        }

        private static void EnsureWeightsConfig()
        {
            try
            {
                _weightsPath = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook_weights.txt");
                var existing = new HashSet<string>(StringComparer.Ordinal);
                if (File.Exists(_weightsPath))
                {
                    foreach (var raw in File.ReadAllLines(_weightsPath))
                    {
                        var line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#")) continue;
                        int eq = line.IndexOf('=');
                        if (eq > 0) existing.Add(line.Substring(0, eq).Trim());
                    }
                }
                var missing = new List<string>();
                foreach (var d in _dishes) if (!existing.Contains(d.Key)) missing.Add(d.Key);
                if (File.Exists(_weightsPath) && missing.Count == 0) return;
                if (!File.Exists(_weightsPath))
                {
                    var sb = new System.Text.StringBuilder();
                    sb.AppendLine("# auto-cook dish selection weights. higher = more likely. default 1");
                    foreach (var d in _dishes) sb.AppendLine(d.Key + "=1");
                    File.WriteAllText(_weightsPath, sb.ToString(), new System.Text.UTF8Encoding(true));
                    Log("weights config created: " + _weightsPath);
                }
                else
                {
                    var sb = new System.Text.StringBuilder();
                    foreach (var k in missing) sb.AppendLine(k + "=1");
                    File.AppendAllText(_weightsPath, sb.ToString(), new System.Text.UTF8Encoding(false));
                    Log("weights config appended " + missing.Count + " keys");
                }
            }
            catch (Exception e) { Warn("weights create err: " + e.Message); }
        }

        private static void LoadWeightsConfig()
        {
            try
            {
                if (_weightsPath == null) _weightsPath = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook_weights.txt");
                if (!File.Exists(_weightsPath)) { EnsureWeightsConfig(); return; }
                _weights.Clear();
                foreach (var raw in File.ReadAllLines(_weightsPath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var k = line.Substring(0, eq).Trim();
                    double v;
                    if (!double.TryParse(line.Substring(eq + 1).Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out v)) continue;
                    _weights[k] = Math.Max(0, v);
                }
            }
            catch (Exception e) { Warn("weights load err: " + e.Message); }
        }

        private static Dish PickWeightedDish()
        {
            try
            {
                double total = 0;
                foreach (var d in _avail)
                {
                    double w;
                    if (!_weights.TryGetValue(d.Key, out w)) w = 1;
                    total += Math.Max(0, w);
                }
                if (total <= 0) return _avail[_rng.Next(_avail.Count)];
                double u = _rng.NextDouble() * total;
                double acc = 0;
                foreach (var d in _avail)
                {
                    double w;
                    if (!_weights.TryGetValue(d.Key, out w)) w = 1;
                    acc += Math.Max(0, w);
                    if (u <= acc) return d;
                }
                return _avail[_avail.Count - 1];
            }
            catch { return _avail[0]; }
        }

        private static void EnsureLinesConfig()
        {
            try
            {
                _linesPath = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook_lines.txt");
                if (File.Exists(_linesPath)) return;
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("# JunCook popup lines. Use \\n for newline.");
                sb.AppendLine("# placeholders: {dish} {tier} {quality} {minutes}");
                sb.AppendLine("manual_success=" + DefaultManualEn.Replace("\n", "\\n"));
                sb.AppendLine("auto_success_fish=" + DefaultAutoOkEn.Replace("\n", "\\n"));
                sb.AppendLine("auto_success_alone=" + DefaultAutoOkEn.Replace("\n", "\\n"));
                sb.AppendLine("auto_success_aftersex=" + DefaultAutoOkSexEn.Replace("\n", "\\n"));
                sb.AppendLine("auto_fail_fish=" + DefaultAutoFailEn.Replace("\n", "\\n"));
                sb.AppendLine("auto_fail_alone=" + DefaultAutoFailEn.Replace("\n", "\\n"));
                sb.AppendLine("auto_fail_aftersex=" + DefaultAutoFailSexEn.Replace("\n", "\\n"));
                File.WriteAllText(_linesPath, sb.ToString(), new System.Text.UTF8Encoding(true));
                Log("lines config created: " + _linesPath);
            }
            catch (Exception e) { Warn("lines create err: " + e.Message); }
        }

        private static void LoadLinesConfig()
        {
            try
            {
                if (_linesPath == null) _linesPath = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook_lines.txt");
                if (!File.Exists(_linesPath)) { EnsureLinesConfig(); return; }
                _templates.Clear();
                foreach (var raw in File.ReadAllLines(_linesPath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var k = line.Substring(0, eq).Trim().ToLowerInvariant();
                    var v = line.Substring(eq + 1).Trim().Replace("\\n", "\n");
                    _templates[k] = v;
                }
            }
            catch (Exception e) { Warn("lines load err: " + e.Message); }
        }

        private static string FillTpl(string tpl, Dish d, int tier, float quality, int minutes)
        {
            try
            {
                int ti = Math.Max(0, Math.Min(3, tier));
                return (tpl ?? "")
                    .Replace("{dish}", d.Name)
                    .Replace("{tier}", (_uiEn ? TierNamesEn : TierNames)[ti])
                    .Replace("{quality}", quality.ToString("0.00"))
                    .Replace("{minutes}", minutes.ToString());
            }
            catch { return tpl ?? ""; }
        }

        private static void EnsureCgConfig()
        {
            try
            {
                _cgDir = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook", "cg");
                _cgCfgPath = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook_cg.txt");
                Directory.CreateDirectory(_cgDir);
                if (File.Exists(_cgCfgPath)) return;
                File.WriteAllText(_cgCfgPath,
                    "# CG image per dish tier. 0=worst 1=normal 2=good 3=perfect\n" +
                    "# put image files into <GameDir>\\juncook\\cg\\ and write the file name here\n" +
                    "0=cg0.png\n" +
                    "1=cg1.png\n" +
                    "2=cg2.png\n" +
                    "3=cg3.png\n",
                    new System.Text.UTF8Encoding(true));
                Log("cg config created: " + _cgCfgPath);
            }
            catch (Exception e) { Warn("cg config create err: " + e.Message); }
        }

        private static void LoadCgConfig()
        {
            try
            {
                if (_cgCfgPath == null) _cgCfgPath = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook_cg.txt");
                if (!File.Exists(_cgCfgPath)) { EnsureCgConfig(); return; }
                _cgFiles.Clear();
                foreach (var raw in File.ReadAllLines(_cgCfgPath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var k = line.Substring(0, eq).Trim();
                    var v = line.Substring(eq + 1).Trim();
                    int idx;
                    if (!int.TryParse(k, out idx)) continue;
                    if (idx < 0 || idx > 3) continue;
                    _cgFiles[idx] = v;
                }
                _cgTexCache.Clear();
            }
            catch (Exception e) { Warn("cg config load err: " + e.Message); }
        }

        private static Texture2D GetCgTexture(int tier)
        {
            try
            {
                if (tier < 0 || tier > 3) return null;
                Texture2D cached;
                if (_cgTexCache.TryGetValue(tier, out cached)) return cached;

                string file;
                if (!_cgFiles.TryGetValue(tier, out file) || string.IsNullOrEmpty(file)) return null;
                if (!Path.IsPathRooted(file)) file = Path.Combine(_cgDir ?? Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook", "cg"), file);
                if (!File.Exists(file)) { Log("cg file missing: " + file); return null; }

                var bytes = File.ReadAllBytes(file);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                var arr = new Il2CppStructArray<byte>(bytes);
                bool ok = UnityEngine.ImageConversion.LoadImage(tex, arr);
                if (!ok) { Log("cg load failed: " + file); return null; }
                _cgTexCache[tier] = tex;
                Log("cg loaded tier=" + tier + " " + Path.GetFileName(file) + " " + tex.width + "x" + tex.height);
                return tex;
            }
            catch (Exception e) { Warn("cg load err: " + (e.InnerException ?? e).Message); return null; }
        }

        private static void EnsureConfig()
        {
            try
            {
                _cfgPath = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook.txt");
                if (File.Exists(_cfgPath)) return;
                File.WriteAllText(_cfgPath,
                    "# JunCook auto config\n" +
                    "# auto: on/off\n" +
                    "auto=on\n" +
                    "# chance in percent (0-100)\n" +
                    "chance_fish=30\n" +
                    "chance_leave_alone=20\n" +
                    "chance_after_sex=25\n" +
                    "# fail chance in percent\n" +
                    "fail_chance=20\n" +
                    "# auto cook success chance (0-100); if set, overrides fail_chance\n" +
                    "success_chance=80\n" +
                    "# skill gained per cook\n" +
                    "skill_per_cook=1\n" +
                    "# optional separate values (-1 = use skill_per_cook)\n" +
                    "skill_per_manual=-1\n" +
                    "skill_per_auto=-1\n" +
                    "# in-game minutes to wait after sex before proposing to cook\n" +
                    "after_sex_delay=30\n");
                Log("config created: " + _cfgPath);
            }
            catch (Exception e) { Warn("config create err: " + e.Message); }
        }

        private static void LoadAutoConfig()
        {
            try
            {
                if (_cfgPath == null) _cfgPath = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "juncook.txt");
                if (!File.Exists(_cfgPath)) { EnsureConfig(); return; }
                foreach (var raw in File.ReadAllLines(_cfgPath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var k = line.Substring(0, eq).Trim().ToLowerInvariant();
                    var v = line.Substring(eq + 1).Trim().ToLowerInvariant();
                    int iv;
                    int.TryParse(v, out iv);
                    if (k == "auto") _autoOn = v == "on" || v == "1" || v == "true";
                    else if (k == "chance_fish") _chanceFish = Math.Max(0, Math.Min(100, iv));
                    else if (k == "chance_leave_alone") _chanceAlone = Math.Max(0, Math.Min(100, iv));
                    else if (k == "chance_after_sex") _chanceAfterSex = Math.Max(0, Math.Min(100, iv));
                    else if (k == "fail_chance") _failChance = Math.Max(0, Math.Min(100, iv));
                    else if (k == "skill_per_cook") _skillPerCook = Math.Max(0, iv);
                    else if (k == "after_sex_delay") _afterSexDelayMin = Math.Max(0, iv);
                    else if (k == "success_chance") _successChance = Math.Max(0, Math.Min(100, iv));
                    else if (k == "skill_per_manual") _skillManual = iv;
                    else if (k == "skill_per_auto") _skillAuto = iv;
                }
            }
            catch (Exception e) { Warn("config load err: " + e.Message); }
        }

        public static void OnStateChanged(object st)
        {
            try
            {
                if (st == null) return;

                var ob = st as Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase;
                int cut = st.GetType().Name.LastIndexOf('+');
                string name = cut >= 0 ? st.GetType().Name.Substring(cut + 1) : st.GetType().Name;
                object realObj = st;

                if (ob != null)
                {
                    var baseT = FindType("GameState");
                    if (baseT != null)
                    {
                        var cands = AllTypes().Where(x => x != baseT && baseT.IsAssignableFrom(x)
                            && !x.IsAbstract && !x.Name.Contains("<")).ToList();
                        var tryCast = typeof(Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)
                            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                            .Where(m => m.Name == "TryCast" && m.IsGenericMethod)
                            .OrderBy(m => m.GetParameters().Length)
                            .FirstOrDefault();
                        if (tryCast != null)
                        {
                            foreach (var cand in cands)
                            {
                                try
                                {
                                    var gm = tryCast.MakeGenericMethod(cand);
                                    var a = gm.GetParameters().Length == 0 ? null : new object[gm.GetParameters().Length];
                                    var res = gm.Invoke(ob, a);
                                    if (res != null) { name = cand.Name; realObj = res; break; }
                                }
                                catch { }
                            }
                        }
                    }
                }

                string block = "";
                if (name.Contains("StoryState"))
                {
                    var blk = GetMember(realObj, "_targetBlock");
                    if (blk != null) block = (GetMember(blk, "Name") as string) ?? "";
                }

                Log("ChangeState -> " + name + (block.Length > 0 ? " block=" + block : ""));

                bool isHome = name == "RoomState" || name == "InteractState";
                bool isFishing = name.Contains("Fishing");
                bool isFrick = name.Contains("NewFrick");

                if (isFishing) _tripFishing = true;
                if (name.Contains("StoryState") && !string.IsNullOrEmpty(block)
                    && block.StartsWith("Outside", StringComparison.OrdinalIgnoreCase)
                    && !block.Contains("WithBot"))
                    _tripOutside = true;

                if (isHome)
                {
                    if (_tripFishing)
                    {
                        _tripFishing = false;
                        _tripOutside = false;
                        TryAuto("fish", _chanceFish);
                    }
                    else if (_tripOutside)
                    {
                        _tripOutside = false;
                        TryAuto("alone", _chanceAlone);
                    }
                }

                if (isFrick) _sawFrick = true;
                else if (_sawFrick)
                {
                    _sawFrick = false;
                    _afterSexPending = true;
                    try { _afterSexAtTime = AsInt(GetMember(_gv, "time")); } catch { }
                    Log("sex done; after-sex auto cook scheduled (+" + _afterSexDelayMin + " game min)");
                }

                _atHome = isHome;
            }
            catch (Exception e) { Warn("OnStateChanged err: " + (e.InnerException ?? e).Message); }
        }

        private static IEnumerator EventLoop()
        {
            while (true)
            {
                try
                {
                    if ((DateTime.UtcNow - _lastCfgLoad).TotalSeconds > 2.0)
                    {
                        _lastCfgLoad = DateTime.UtcNow;
                        LoadAutoConfig();
                        LoadLinesConfig();
                        LoadCgConfig();
                        LoadWeightsConfig();
                    }

                    if (_afterSexPending)
                    {
                        int nowT = 0;
                        try { nowT = AsInt(GetMember(_gv, "time")); } catch { }
                        if (nowT - _afterSexAtTime >= _afterSexDelayMin && _atHome)
                        {
                            _afterSexPending = false;
                            Log("after-sex delay elapsed -> propose (brainFree=" + BrainFreeToTalk() + ")");
                            TryAuto("aftersex", _chanceAfterSex);
                        }
                    }

                    if (_autoPopup != null && _atHome)
                    {
                        var msg = _autoPopup;
                        _autoPopup = null;
                            ShowPopup(msg);
                    }
                }
                catch (Exception e) { Warn("event loop err: " + (e.InnerException ?? e).Message); }
                yield return new WaitForSeconds(0.5f);
            }
        }

        private static bool BrainFreeToTalk()
        {
            try
            {
                var t = FindType("ModelBrain");
                if (t == null) return true;
                var tryGet = t.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "TryGet" && m.GetParameters().Length == 2);
                if (tryGet == null) return true;
                var args = new object[] { "bot", null };
                var ok = (bool)tryGet.Invoke(null, args);
                var brain = args[1];
                if (!ok || brain == null) return true;
                var pr = brain.GetType().GetProperty("NotTalkedForAWhile", BindingFlags.Public | BindingFlags.Instance);
                if (pr == null) return true;
                return Convert.ToBoolean(pr.GetValue(brain));
            }
            catch { return true; }
        }

        private static void TryAuto(string kind, int chance)
        {
            try
            {
                if (!_autoOn) return;
                if (chance <= 0) return;
                int roll = _rng.Next(100);
                Log("auto trigger source=" + kind + " roll=" + roll + "/" + chance);
                if (roll >= chance) return;
                AutoCook(kind);
            }
            catch (Exception e) { Warn("tryauto err: " + (e.InnerException ?? e).Message); }
        }

        private static void AutoCook(string kind)
        {
            try
            {
                RefreshAvail();
                if (_avail.Count == 0) { Log("auto: no cookable dish"); return; }

                var cd = GetMember(_gv, "customData");
                int day = (int)_gv.GetType().GetProperty("Day").GetValue(_gv);
                int savedDay = AsInt(Call(cd, "GetIntSpecialVariableOrDefault", "jun_cook_day", -1));
                int today = savedDay == day ? AsInt(Call(cd, "GetIntSpecialVariableOrDefault", "jun_cook_today", 0)) : 0;
                if (today >= DailyLimit) { Log("auto: daily limit reached"); return; }

                var d = PickWeightedDish();
                var used = GetConsumeList(d);
                if (used == null) { Log("auto: no ingredients"); return; }

                int attempts = AsInt(Call(cd, "GetIntSpecialVariableOrDefault", "jun_cook_n_" + d.Key, 0));
                int skill = AsInt(Call(cd, "GetIntSpecialVariableOrDefault", "jun_cook_skill", 0));

                int failPct = _successChance >= 0 ? 100 - _successChance : _failChance;
                bool failed = _rng.Next(100) < failPct;
                if (failed)
                {
                    ConsumeList(used);
                    Call(cd, "SetIntSpecialVariable", "jun_cook_n_" + d.Key, attempts + 1);
                    Call(cd, "SetIntSpecialVariable", "jun_cook_skill", skill + (_skillAuto >= 0 ? _skillAuto : _skillPerCook));
                    Call(cd, "SetIntSpecialVariable", "jun_cook_today", today + 1);
                    Call(cd, "SetIntSpecialVariable", "jun_cook_day", day);
                    Log("auto cooked FAIL " + d.Name + " source=" + kind);
                    string failKey = kind == "aftersex" ? "auto_fail_aftersex" : (kind == "alone" ? "auto_fail_alone" : "auto_fail_fish");
                    string failDefZh = kind == "aftersex" ? DefaultAutoFailSex : DefaultAutoFail;
                    string failDefEn = kind == "aftersex" ? DefaultAutoFailSexEn : DefaultAutoFailEn;
                    _autoPopup = FillTpl(ChooseTpl(failKey, failDefZh, failDefEn), d, 0, 0f, 0);
                    return;
                }

                int tier = ComputeTier(attempts, skill);
                float quality = TierQuality[Math.Max(0, Math.Min(3, tier))];

                Call(cd, "SetIntSpecialVariable", "jun_cook_n_" + d.Key, attempts + 1);
                Call(cd, "SetIntSpecialVariable", "jun_cook_skill", skill + (_skillAuto >= 0 ? _skillAuto : _skillPerCook));
                Call(cd, "SetIntSpecialVariable", "jun_cook_today", today + 1);
                Call(cd, "SetIntSpecialVariable", "jun_cook_day", day);

                var item = Activator.CreateInstance(FindType("Item"), new object[] { d.DishId, quality });
                try
                {
                    var ilList = new Il2CppSystem.Collections.Generic.List<Il2Cpp.Item>();
                    foreach (var u in used)
                    {
                        var ui = u as Il2Cpp.Item;
                        if (ui != null) ilList.Add(ui);
                    }
                    var asEnum = ((Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)ilList)
                        .Cast<Il2CppSystem.Collections.Generic.IEnumerable<Il2Cpp.Item>>();
                    Call(item, "FillDishData", quality, (object)asEnum);
                }
                catch (Exception e) { Warn("auto filldish err: " + (e.InnerException ?? e).Message); }

                var im = GetMember(_gv, "itemManager");
                var loc = Enum.Parse(FindType("ItemLocationEnum"), "Carried");
                Call(im, "AddItem", item, loc);
                try
                {
                    var has = im.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                        .FirstOrDefault(m => m.Name == "HasItem" && m.GetParameters().Length == 1);
                    Log("add verify: has=" + (has == null ? "?" : Convert.ToString(has.Invoke(im, new object[] { d.DishId }))));
                }
                catch (Exception e) { Warn("verify err: " + (e.InnerException ?? e).Message); }
                ConsumeList(used);

                Log("auto cooked " + d.Name + " source=" + kind + " tier=" + tier + " quality=" + quality.ToString("0.00"));
                string okKey = kind == "aftersex" ? "auto_success_aftersex" : (kind == "alone" ? "auto_success_alone" : "auto_success_fish");
                string okDefZh = kind == "aftersex" ? DefaultAutoOkSex : DefaultAutoOk;
                string okDefEn = kind == "aftersex" ? DefaultAutoOkSexEn : DefaultAutoOkEn;
                _autoPopup = FillTpl(ChooseTpl(okKey, okDefZh, okDefEn), d, tier, quality, 0);
            }
            catch (Exception e) { Warn("autocook err: " + (e.InnerException ?? e).Message); }
        }

        private static IEnumerator InitLoop()
        {
            var muType = FindType("ModUtilities");
            var gvType = FindType("GameVariables");
            while (_gv == null)
            {
                if (muType != null)
                {
                    var mu = GetStatic(muType, "Instance", "LuaInstance", "_instance");
                    if (mu != null) { try { _gv = Call(mu, "GetGameVariables"); } catch { } }
                }
                if (_gv == null && gvType != null)
                {
                    try
                    {
                        var p = gvType.GetProperty("Current", BindingFlags.Public | BindingFlags.Static);
                        if (p != null) _gv = p.GetValue(null);
                    }
                    catch { }
                }
                yield return null;
            }

            yield return null;

            try
            {
                var arr = UnityEngine.Resources.FindObjectsOfTypeAll(
                    Il2CppInterop.Runtime.Il2CppType.Of<Il2Cpp.GameScript>());
                if (arr != null && arr.Length > 0)
                {
                    try { _gs = arr[0].Cast<Il2Cpp.GameScript>(); }
                    catch { _gs = arr[0]; }
                }
            }
            catch { }

            BuildDishes();
            EnsureWeightsConfig();
            LoadWeightsConfig();
            _ready = true;
            Log("ready: dishes=" + _dishes.Count + " script=" + (_gs != null));
            MelonCoroutines.Start(EventLoop());
        }

        private static string TryGetProjectLocale(object sls)
        {
            try
            {
                var t = sls.GetType();
                var m = t.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(x => x.Name == "GetValueProjectLocale");
                if (m == null) return null;
                var ps = m.GetParameters();
                var args = new object[ps.Length];
                for (int i = 0; i < ps.Length; i++) args[i] = null;
                var r = m.Invoke(sls, args);
                return r as string;
            }
            catch { return null; }
        }

        private static void BuildDishes()
        {
            _dishes.Clear();
            try
            {
                var enumType = FindType("CookingSongEnumGI");
                var gidType = FindType("GameId");
                var createVanilla = gidType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "CreateVanilla");
                var mgrType = FindType("CookingSongPrefabManager");
                var tryGet = mgrType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "TryGetSongById");
                if (enumType == null || createVanilla == null || tryGet == null) { Warn("dish api missing"); return; }

                foreach (var nm in Enum.GetNames(enumType))
                {
                    try
                    {
                        var ev = Enum.Parse(enumType, nm);
                        var gid = createVanilla.Invoke(null, new object[] { ev });
                        var args = new object[] { gid, null };
                        if (!(bool)tryGet.Invoke(null, args) || args[1] == null) continue;
                        var song = args[1];
                        var recipe = GetMember(song, "Recipe");
                        var dishId = recipe == null ? null : GetMember(recipe, "ExpectedResult");

                        string name = nm;
                        string nameEn = null;
                        try
                        {
                            if (dishId != null)
                            {
                                var item = Activator.CreateInstance(FindType("Item"), new object[] { dishId, 1f });
                                var s = Call(item, "ToString") as string;
                                if (!string.IsNullOrEmpty(s)) name = s;
                                try
                                {
                                    var raw = Call(item, "GetRawNameSls");
                                    if (raw != null)
                                    {
                                        var vEn = TryGetProjectLocale(raw);
                                        if (!string.IsNullOrEmpty(vEn)) nameEn = vEn;
                                    }
                                }
                                catch { }
                            }
                        }
                        catch { }

                        if (nameEn == null) nameEn = name;
                        _dishes.Add(new Dish { Key = nm, Name = name, NameEn = nameEn, Song = song, Recipe = recipe, DishId = dishId });
                        if (nm == "IfOnly" || nm == "Spirasomnus") Log("name " + nm + " zh=" + name + " en=" + nameEn);
                    }
                    catch (Exception e) { Warn("dish " + nm + " err: " + (e.InnerException ?? e).Message); }
                }
                Log("dishes built: " + _dishes.Count);
            }
            catch (Exception e) { Warn("build dishes err: " + (e.InnerException ?? e).Message); }
        }

        private static void SetGameUiBlocked(bool blocked)
        {
            try
            {
                if (_eventSystem == null)
                {
                    var esType = FindType("EventSystem");
                    if (esType == null) return;
                    _eventSystem = GetStatic(esType, "current");
                }
                if (_eventSystem == null) return;
                var p = _eventSystem.GetType().GetProperty("enabled", BindingFlags.Public | BindingFlags.Instance);
                if (p == null) return;
                p.SetValue(_eventSystem, !blocked);
                _gameUiDisabled = blocked;
            }
            catch { }
        }

        private static IEnumerable<object> Iterate(object o)
        {
            if (o == null) yield break;
            if (o is System.Collections.IEnumerable se)
            {
                foreach (var x in se) yield return x;
                yield break;
            }
            var ob = o as Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase;
            if (ob != null)
            {
                Il2CppSystem.Collections.IEnumerable ien = null;
                try { ien = ob.TryCast<Il2CppSystem.Collections.IEnumerable>(); } catch { }
                if (ien != null)
                {
                    Il2CppSystem.Collections.IEnumerator e2 = null;
                    try { e2 = ien.GetEnumerator(); } catch { }
                    if (e2 != null)
                    {
                        while (true)
                        {
                            bool mv2 = false;
                            try { mv2 = e2.MoveNext(); } catch { }
                            if (!mv2) yield break;
                            object cur2 = null;
                            try { cur2 = e2.Current; } catch { }
                            yield return cur2;
                        }
                    }
                }
            }
            object en = null;
            try { en = Call(o, "GetEnumerator"); } catch { }
            if (en == null) yield break;
            while (true)
            {
                bool mv = false;
                try { mv = AsBool(Call(en, "MoveNext")); } catch { }
                if (!mv) yield break;
                object cur = null;
                try { cur = GetMember(en, "Current"); } catch { }
                yield return cur;
            }
        }

        private static int AsInt(object o) => o == null ? 0 : Convert.ToInt32(o);
        private static bool AsBool(object o) => o != null && Convert.ToBoolean(o);

        private static IEnumerable<Type> AllTypes()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] ts;
                try { ts = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { ts = e.Types.Where(t => t != null).ToArray(); }
                catch { continue; }
                foreach (var t in ts) yield return t;
            }
        }

        private static Type FindType(string n) =>
            AllTypes().FirstOrDefault(t => t.FullName == n) ?? AllTypes().FirstOrDefault(t => t.Name == n);

        private static object GetStatic(Type t, params string[] names)
        {
            const BindingFlags SF = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            foreach (var n in names)
            {
                try
                {
                    var p = t.GetProperties(SF).FirstOrDefault(z => z.Name == n && z.GetIndexParameters().Length == 0);
                    if (p != null) { try { return p.GetValue(null); } catch { } }
                    var f = t.GetFields(SF).FirstOrDefault(z => z.Name == n);
                    if (f != null) { try { return f.GetValue(null); } catch { } }
                }
                catch { }
            }
            return null;
        }

        private static object GetMember(object o, string name)
        {
            if (o == null) return null;
            var t = o.GetType();
            var p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null) { try { return p.GetValue(o); } catch { return null; } }
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f != null) { try { return f.GetValue(o); } catch { return null; } }
            return null;
        }

        private static object Call(object o, string name, params object[] args)
        {
            if (o == null) throw new ArgumentNullException(nameof(o));
            var t = o.GetType();
            var m = t.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(x => x.Name == name && x.GetParameters().Length == args.Length);
            if (m == null) throw new MissingMethodException(t.Name, name);
            return m.Invoke(o, args);
        }
    }
}
