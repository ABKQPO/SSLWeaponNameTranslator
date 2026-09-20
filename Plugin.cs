using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SSLWeaponNameTranslator
{
    [BepInPlugin("codex.shellshocklive.weaponname.zhcn", "ShellShock Live Weapon Name ZH-CN", "1.1.0")]
    public sealed class Plugin : BasePlugin
    {
        private static readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.Ordinal);
        private static IReadOnlyDictionary<string, string> RuntimeWeaponTranslations =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> WeaponVariantKeys = new HashSet<string>(StringComparer.Ordinal);
        private static IReadOnlyDictionary<string, string> WeaponCanonicalKeys =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static IReadOnlyList<string> WeaponTextKeys = new string[0];
        private static readonly Dictionary<string, string> GameLocalizationCache = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> Unmatched = new HashSet<string>(StringComparer.Ordinal);
        private static Func<string, string, string> _gameLocalizationLookup;
        private static string _unmatchedPath;
        private static bool _runtimeWeaponExported;
        private static ManualLogSource _logger;
        private Harmony _harmony;
        private readonly HashSet<MethodBase> _patchedTextSetters = new HashSet<MethodBase>();

        public override void Load()
        {
            _logger = Log;
            LoadMap();
            LoadWeaponVariantKeys();
            BindGameLocalizationLookup();
            _harmony = new Harmony("codex.shellshocklive.weaponname.zhcn");
            int patches = 0;
            patches += PatchTextProperty(typeof(TMP_Text));
            patches += PatchTmpSetText();
            patches += PatchTmpRenderBoundary();
            patches += PatchTextProperty(typeof(UnityEngine.UI.Text));
            patches += PatchTextProperty(typeof(UnityEngine.TextMesh));
            patches += PatchCrateLootFlyer();
            patches += PatchDailyTaskData();
            patches += PatchDailyTaskUi();
            StartExistingTextSweeper();
            Log.LogInfo("Loaded weapon name translator: entries=" + Map.Count
                + ", weaponKeys=" + WeaponVariantKeys.Count
                + ", runtimeWeaponTranslations=" + RuntimeWeaponTranslations.Count
                + ", localizationKeys=" + WeaponCanonicalKeys.Count
                + ", gameLocalization=" + (_gameLocalizationLookup == null ? "unavailable" : "bound")
                + ", patches=" + patches);
        }

        private void StartExistingTextSweeper()
        {
            try
            {
                ClassInjector.RegisterTypeInIl2Cpp<ExistingTextSceneSweeper>();
                ExistingTextSceneSweeper.Logger = Log;
                ExistingTextSceneSweeper.InitializeStatic();
                GameObject host = new GameObject("SSLWeaponNameTranslator_ExistingTextSceneSweeper");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent(Il2CppType.Of<ExistingTextSceneSweeper>());
            }
            catch (Exception ex)
            {
                Log.LogWarning("Failed to start existing text scene sweeper: " + ex.Message);
            }
        }

        private void LoadWeaponVariantKeys()
        {
            const string resourceSuffix = ".weapon-variant-keys.txt";
            Assembly assembly = typeof(Plugin).Assembly;
            string resourceName = null;
            foreach (string name in assembly.GetManifestResourceNames())
            {
                if (name.EndsWith(resourceSuffix, StringComparison.Ordinal))
                {
                    resourceName = name;
                    break;
                }
            }

            if (resourceName == null)
            {
                Log.LogWarning("Embedded weapon variant key catalog not found.");
                return;
            }

            using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    Log.LogWarning("Embedded weapon variant key catalog could not be opened.");
                    return;
                }

                foreach (string key in GameLocalizationPolicy.LoadWeaponKeys(stream))
                    WeaponVariantKeys.Add(key);
            }

            string localizationResourceName = null;
            foreach (string name in assembly.GetManifestResourceNames())
            {
                if (name.EndsWith(".weapon-localization-keys.txt", StringComparison.Ordinal))
                {
                    localizationResourceName = name;
                    break;
                }
            }

            IReadOnlyDictionary<string, string> localizationKeys = null;
            if (localizationResourceName != null)
            {
                using (Stream stream = assembly.GetManifestResourceStream(localizationResourceName))
                    localizationKeys = GameLocalizationPolicy.LoadWeaponLocalizationKeys(stream);
            }

            WeaponCanonicalKeys = GameLocalizationPolicy.BuildWeaponLocalizationKeyMap(
                WeaponVariantKeys, localizationKeys);
            if (WeaponCanonicalKeys.Count != WeaponVariantKeys.Count)
                Log.LogWarning("Weapon localization key catalog is incomplete: mapped="
                    + WeaponCanonicalKeys.Count + ", weaponKeys=" + WeaponVariantKeys.Count);

            WeaponTextKeys = GameLocalizationPolicy.BuildWeaponTextKeys(WeaponVariantKeys);
        }

        private void BindGameLocalizationLookup()
        {
            Type type = AccessTools.TypeByName(GameLocalizationPolicy.TypeName);
            if (type == null)
            {
                Log.LogWarning("Game localization type not found: " + GameLocalizationPolicy.TypeName);
                return;
            }

            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
            {
                ParameterInfo[] parameters = method.GetParameters();
                string[] parameterTypeNames = new string[parameters.Length];
                for (int i = 0; i < parameters.Length; i++)
                    parameterTypeNames[i] = parameters[i].ParameterType.FullName;

                if (!GameLocalizationPolicy.IsLookupMethod(
                    method.DeclaringType == null ? string.Empty : method.DeclaringType.FullName,
                    method.Name,
                    method.ReturnType.FullName,
                    parameterTypeNames,
                    method.IsStatic))
                    continue;

                try
                {
                    _gameLocalizationLookup = (Func<string, string, string>)method.CreateDelegate(
                        typeof(Func<string, string, string>));
                }
                catch (Exception ex)
                {
                    Log.LogWarning("Game localization lookup binding failed: " + ex.Message);
                }
                return;
            }

            Log.LogWarning("Game localization lookup method not found: " + GameLocalizationPolicy.LookupMethodName);
        }

        private static void LoadMap()
        {
            AddDefaults();
            _unmatchedPath = Path.Combine(Paths.ConfigPath, "SSLWeaponNameTranslator", "unmatched-text.log");
            string path = Path.Combine(Paths.ConfigPath, "ssl_weapon_name_zhcn.csv");
            if (File.Exists(path))
            {
                foreach (string[] record in ReadCsvRecords(path))
                {
                    if (record.Length == 0)
                        continue;
                    if (record[0].TrimStart().StartsWith("#", StringComparison.Ordinal))
                        continue;
                    if (record.Length >= 2 && record[0].Equals("text", StringComparison.OrdinalIgnoreCase) && record[1].Equals("zh_translation", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string source = record.Length >= 2 ? record[0].Trim() : string.Empty;
                    string translated = record.Length >= 2 ? record[1].Trim() : string.Empty;
                    if (source.Length > 0 && translated.Length > 0 && !DoNotTranslateText(source, string.Empty))
                        Map[source] = translated;
                }
            }

            string runtimeWeaponPath = Path.Combine(
                Paths.ConfigPath, "SSLWeaponNameTranslator", "weapon-variant-runtime-localization.csv");
            if (File.Exists(runtimeWeaponPath))
            {
                using (FileStream stream = File.OpenRead(runtimeWeaponPath))
                    RuntimeWeaponTranslations = GameLocalizationPolicy.LoadRuntimeWeaponTranslations(stream);
            }

            AddTranslationOverrides();
        }

        private static IEnumerable<string[]> ReadCsvRecords(string path)
        {
            using (StreamReader reader = new StreamReader(path, Encoding.UTF8, true))
            {
                List<string> fields = new List<string>();
                StringBuilder field = new StringBuilder();
                bool quoted = false;

                while (true)
                {
                    int next = reader.Read();
                    if (next < 0)
                    {
                        if (field.Length > 0 || fields.Count > 0)
                        {
                            fields.Add(field.ToString());
                            yield return fields.ToArray();
                        }
                        yield break;
                    }

                    char ch = (char)next;
                    if (quoted)
                    {
                        if (ch == '"')
                        {
                            if (reader.Peek() == '"')
                            {
                                reader.Read();
                                field.Append('"');
                            }
                            else
                            {
                                quoted = false;
                            }
                        }
                        else
                        {
                            field.Append(ch);
                        }
                        continue;
                    }

                    if (ch == '"')
                    {
                        quoted = true;
                    }
                    else if (ch == ',')
                    {
                        fields.Add(field.ToString());
                        field.Length = 0;
                    }
                    else if (ch == '\r' || ch == '\n')
                    {
                        if (ch == '\r' && reader.Peek() == '\n')
                            reader.Read();
                        fields.Add(field.ToString());
                        yield return fields.ToArray();
                        fields.Clear();
                        field.Length = 0;
                    }
                    else
                    {
                        field.Append(ch);
                    }
                }
            }
        }

        private static void Add(string source, string translated)
        {
            if (!Map.ContainsKey(source))
                Map.Add(source, translated);
        }

        private static void Put(string source, string translated)
        {
            Map[source] = translated;
        }

        private static void AddDefaults()
        {
            Add("Bounsplode", "爆裂弹跳");
            Add("Double-Bounsplode", "双重爆裂弹跳");
            Add("Double Bounsplode", "双重爆裂弹跳");
            Add("Triple-Bounsplode", "三重爆裂弹跳");
            Add("Health Aura", "生命光环");
            Add("Health Aura+", "生命光环+");
            Add("Health Aura++", "生命光环++");
            Add("Fortify", "强化");
            Add("Overcharge", "过载");
            Add("Bumper Bombs", "反弹器炸弹");
            Add("Bumper Array", "反弹器阵列");
            Add("Bumper Assault", "反弹器突袭");
            Add("Homing Missile", "追踪导弹");
            Add("Homing Rockets", "追踪火箭");
            Add("Rocket Fire", "火箭齐射");
            Add("Rocket Cluster", "集束火箭");
            Add("Flurry", "骤雨");
            Add("Pentagram", "五芒星");
            Add("Pentaslam", "五芒重击");
            Add("Radar", "雷达");
            Add("Sonar", "声呐");
            Add("Lidar", "激光雷达");
            Add("Tweeter", "高音喇叭");
            Add("Squawker", "中音喇叭");
            Add("Woofer", "低音炮");
            Add("Taser", "电击枪");
            Add("Heavy Taser", "重型电击枪");
            Add("Sausage", "香肠");
            Add("Bratwurst", "德式香肠");
            Add("Kielbasa", "波兰香肠");
            Add("Early Bird", "早起鸟");
            Add("Early Worm", "早起虫");
            Add("Recruiter", "招募员");
            Add("Enroller", "登记员");
            Add("Enlister", "征募员");
            Add("Fury", "狂怒");
            Add("Rage", "暴怒");
            Add("Relocator", "重定位器");
            Add("Displacement Bomb", "位移炸弹");
            Add("Imploder", "内爆弹");
            Add("Ultimate Imploder", "终极内爆弹");
            Add("Paprika", "甜椒粉");
            Add("Cayenne", "辣椒粉");
            Add("Acid Rain", "酸雨");
            Add("Acid Hall", "酸液大厅");
            Add("Acid Hail", "酸液冰雹");
            Add("Construction", "建造");
            Add("ASHPD", "光圈科技手持传送门装置");
            Add("Drone", "无人机");
            Add("Heavy Drone", "重型无人机");
            Add("Botherer", "骚扰者");
            Add("Tormentor", "折磨者");
            Add("Punisher", "惩罚者");
            Add("Oddball", "怪球");
            Add("Oddbomb", "怪弹");
            Add("Permaroller", "永久滚轮");
            Add("Heavy Permaroller", "重型永久滚轮");
            Add("CropDuster", "农药喷洒机");
            Add("Crop Duster", "农药喷洒机");
            Add("NoxiousDuster", "有害喷洒机");
            Add("Noxious Duster", "有害喷洒机");
            Add("ToxicDuster", "剧毒喷洒机");
            Add("Toxic Duster", "剧毒喷洒机");
            Add("PongSlam", "乒乓重击");
            Add("Pong Slam", "乒乓重击");
            Add("PyroSlam", "火焰重击");
            Add("Pyro Slam", "火焰重击");
            Add("Small Potion", "小型药水");
            Add("Medium Potion", "中型药水");
            Add("Large Potion", "大型药水");
            Add("Huge Potion", "巨型药水");
            Add("Wanderer", "漫游者");
            Add("Double Wanderer", "双重漫游者");
            Add("Triple Wanderer", "三重漫游者");
            Add("CensorBar", "审查条");
            Add("Censor Bar", "审查条");
            Add("RestrictedBar", "限制条");
            Add("Restricted Bar", "限制条");
            Add("RedactedBar", "涂黑条");
            Add("Redacted Bar", "涂黑条");
            Add("Kiss", "亲吻");
            Add("French Kiss", "法式热吻");
            Add("Smooch", "热吻");
            Add("Confuser", "混乱器");
            Add("Super-Confuser", "超级混乱器");
            Add("Mega-Confuser", "巨型混乱器");
            Add("Bumper Bombs > Bumper Array > Bumper Assault (Level 82 Unlock)", "反弹器炸弹 > 反弹器阵列 > 反弹器突袭（82级解锁）");
            Add("Homing Missile > Homing Rockets (Level 84 Unlock)", "追踪导弹 > 追踪火箭（84级解锁）");
            Add("Rocket Fire > Rocket Cluster > Flurry (Level 86 Unlock)", "火箭齐射 > 集束火箭 > 骤雨（86级解锁）");
            Add("Pentagram > Pentaslam (Level 87 Unlock)", "五芒星 > 五芒重击（87级解锁）");
            Add("Radar > Sonar > Lidar (Level 88 Unlock)", "雷达 > 声呐 > 激光雷达（88级解锁）");
            Add("Tweeter > Squawker > Woofer (Level 90 Unlock)", "高音喇叭 > 中音喇叭 > 低音炮（90级解锁）");
            Add("Taser > Heavy Taser (Level 93 Unlock)", "电击枪 > 重型电击枪（93级解锁）");
            Add("Sausage > Bratwurst > Kielbasa (Level 94 Unlock)", "香肠 > 德式香肠 > 波兰香肠（94级解锁）");
            Add("Early Bird > Early Worm (Level 96 Unlock)", "早起鸟 > 早起虫（96级解锁）");
            Add("Recruiter > Enroller > Enlister (Level 97 Unlock)", "招募员 > 登记员 > 征募员（97级解锁）");
            Add("Relocator > Displacement Bomb (Level 99 Unlock)", "重定位器 > 位移炸弹（99级解锁）");
            Add("Imploder > Ultimate Imploder (Level 100 Unlock)", "内爆弹 > 终极内爆弹（100级解锁）");
            Add("Portal Gun -> ASHPD (Portal Challenge Unlock)", "传送枪 -> 光圈科技手持传送门装置（传送门挑战解锁）");
            Add("Botherer > Tormentor > Punisher (Gear Shop)", "骚扰者 > 折磨者 > 惩罚者（齿轮商店）");
            Add("Oddball > Oddbomb (Gear Shop)", "怪球 > 怪弹（齿轮商店）");
        }

        private static void AddTranslationOverrides()
        {
            Put("Bumper", "反弹器");
            Put("BUMPER", "反弹器");
            Put("bumper", "反弹器");
            Put("Bumpers", "反弹器");
            Put("BUMPERS", "反弹器");
            Put("bumpers", "反弹器");
            Put("RapidFire", "极速射击");
            Put("W_RapidFire", "极速射击");
            Put("Buff", "增益");
            Put("BUFF", "增益");
            Put("Portal", "传送门");
            Put("PORTAL", "传送门");
            Put("Black Hole", "黑洞");
            Put("BLACK HOLE", "黑洞");
            Put("Target", "目标");
            Put("TARGET", "目标");
            Put("CIRCLE BUMPER", "圆环反弹器");
            Put("Circle Bumper", "圆环反弹器");
            Put("Circular Bumper", "圆环反弹器");
            Put("circular bumper", "圆环反弹器");
            Put("Side Bumpers", "边界反弹器");
            Put("Side bumpers", "边界反弹器");
            Put("side bumpers", "边界反弹器");
            Put("MINI-GAMES", "小游戏");
            Put("Mini-Games", "小游戏");
            Put("PONGSHOCK", "乒乓冲击");
            Put("PongShock", "乒乓冲击");
            Put("PLAY TO 7", "先到 7 分");
            Put("Obstacles", "障碍物");
            Put("ADD AI", "添加电脑玩家");
            Put("REMOVE AI", "移除电脑玩家");
            Put("Vortex", "旋涡模式");
            Put("VORTEX", "旋涡模式");
            Put("Vortex Mode- Shots must first pass through a portal", "旋涡模式 - 炮弹必须先穿过传送门");
            Put("Game Mode", "游戏模式");
            Put("Level Field", "公平模式");
            Put("Level Field Mod: No Items, No Tank Upgrades, No Crates, All players get the same weapons", "公平模式：无道具、无坦克升级、无箱子，所有玩家获得相同武器");
            Put("Level Field: No Items, No Crates, No Tank Upgrades, Everyone gets the same weapons\nCage Match: Side Bumpers are raised 300%", "公平模式：无道具、无箱子、无坦克升级，所有玩家获得相同武器\n铜墙铁壁：边界反弹器升高 300%");
            Put("New Game Mod Added: Level Field!", "新增游戏模式：公平模式！");
            Put("Cage Match", "铜墙铁壁");
            Put("New Game Mod: Cage Match- Side bumpers are 4x taller, leading to some chaotic gameplay", "新增游戏模式：铜墙铁壁 - 边界反弹器高度变为 4 倍，战局更加混乱");
            Put("Yes (Low Strength)", "是（低强度）");
            Put("Yes (Medium Strength)", "是（中强度）");
            Put("Yes (High Strength)", "是（高强度）");
            Put("DOGTAGS", "狗牌");
            Put("Dogtags", "狗牌");
            Put("DOGTAG", "狗牌");
            Put("Dogtag", "狗牌");
            Put("COMMON", "普通");
            Put("UNCOMMON", "罕见");
            Put("RARE", "稀有");
            Put("ULTRA RARE", "超稀有");
            Put("LEGENDARY", "传奇");
            Put("UNLOCKED", "已解锁");
            Put("OWNED", "已拥有");
            Put("LEVEL", "等级");
            Put("LEVEL ", "等级 ");
            Put("Level", "等级");
            Put("Level ", "等级 ");
            Put("Plant a smooch on your opponents to steal HP", "给对手一个热吻以偷取生命值");
            Put("BOUNTY", "赏金");
            Put("Bounty", "赏金");
            Put("CHOOSE A LOCATION", "选择位置");
            Put("ESCAPE TO CANCEL", "按 ESC 取消");
        }

        private int PatchTextProperty(Type type)
        {
            if (type == null || !TextComponentPatchPolicy.IsDirectTextSetterPatchTarget(type.FullName))
                return 0;

            MethodInfo setter = type == null ? null : AccessTools.PropertySetter(type, "text");
            if (setter == null)
            {
                Log.LogWarning("Text setter not found: " + (type == null ? "<null>" : type.FullName));
                return 0;
            }
            if (!_patchedTextSetters.Add(setter))
                return 0;

            string prefixName = typeof(TMP_Text).IsAssignableFrom(type)
                ? nameof(TmpTextSetterPrefix)
                : type == typeof(UnityEngine.TextMesh)
                    ? nameof(TextMeshSetterPrefix)
                    : nameof(UiTextSetterPrefix);
            _harmony.Patch(setter, prefix: new HarmonyMethod(typeof(Plugin), prefixName));
            return 1;
        }

        private int PatchTmpSetText()
        {
            Type type = typeof(TMP_Text);
            if (type == null)
                return 0;
            int count = 0;
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
            {
                if (method.Name != "SetText")
                    continue;
                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length >= 1 && parameters[0].ParameterType == typeof(string) && parameters[0].Name == "sourceText")
                {
                    _harmony.Patch(method, prefix: new HarmonyMethod(typeof(Plugin), nameof(SetTextPrefix)));
                    count++;
                }
            }
            return count;
        }

        private int PatchCrateLootFlyer()
        {
            Type type = AccessTools.TypeByName(CrateLootPatchPolicy.FlyerTypeName);
            if (type == null)
            {
                Log.LogWarning("CrateLootFlyer type not found.");
                return 0;
            }

            int count = 0;
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
            {
                if (!CrateLootPatchPolicy.IsTextUpdateMethod(
                    method.DeclaringType == null ? string.Empty : method.DeclaringType.FullName,
                    method.Name,
                    method.GetParameters().Length,
                    method.IsStatic))
                    continue;

                _harmony.Patch(method, postfix: new HarmonyMethod(typeof(Plugin), nameof(CrateLootTextUpdatePostfix)));
                count++;
            }

            if (count == 0)
                Log.LogWarning("CrateLootFlyer text-update methods not found.");
            else
                Log.LogInfo("CrateLootFlyer text-update patches=" + count);
            return count;
        }

        private int PatchDailyTaskData()
        {
            Type type = AccessTools.TypeByName(GameLocalizationPolicy.TaskDataTypeName);
            if (type == null)
            {
                Log.LogWarning("Daily task data type not found.");
                return 0;
            }

            int count = 0;
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
            {
                if (!GameLocalizationPolicy.IsTaskDescriptionMethod(
                    method.DeclaringType == null ? string.Empty : method.DeclaringType.FullName,
                    method.Name,
                    method.ReturnType.FullName,
                    method.IsStatic))
                    continue;

                _harmony.Patch(method, postfix: new HarmonyMethod(typeof(Plugin), nameof(DailyTaskDescriptionPostfix)));
                count++;
            }

            if (count == 0)
                Log.LogWarning("Daily task description methods not found.");
            return count;
        }

        private int PatchDailyTaskUi()
        {
            Type type = AccessTools.TypeByName("MonoBehaviourPublicSiObBoSiBoUnique");
            MethodInfo update = type == null ? null : AccessTools.Method(type, "Update");
            if (update == null)
            {
                Log.LogWarning("DailyTaskMC Update method not found.");
                return 0;
            }

            _harmony.Patch(update, postfix: new HarmonyMethod(typeof(Plugin), nameof(DailyTaskUiPostfix)));
            return 1;
        }

        private int PatchTmpRenderBoundary()
        {
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(TMP_Text)))
            {
                if (!TextComponentPatchPolicy.IsTmpRenderBoundaryMethod(
                    method.DeclaringType == null ? string.Empty : method.DeclaringType.FullName,
                    method.Name,
                    method.GetParameters().Length,
                    method.IsStatic))
                    continue;

                _harmony.Patch(method, prefix: new HarmonyMethod(typeof(Plugin), nameof(TmpParseInputTextPrefix)));
                return 1;
            }

            Log.LogWarning("TMP_Text.ParseInputText method not found.");
            return 0;
        }

        private static bool TmpTextSetterPrefix(TMP_Text __instance, ref string value)
        {
            value = Translate(value, GetHierarchyPath(__instance));
            return true;
        }

        private static bool UiTextSetterPrefix(UnityEngine.UI.Text __instance, ref string value)
        {
            value = Translate(value, GetHierarchyPath(__instance));
            return true;
        }

        private static bool TextMeshSetterPrefix(UnityEngine.TextMesh __instance, ref string value)
        {
            value = Translate(value, GetHierarchyPath(__instance));
            return true;
        }

        private static bool SetTextPrefix(TMP_Text __instance, ref string sourceText)
        {
            sourceText = Translate(sourceText, GetHierarchyPath(__instance));
            return true;
        }

        private static void TmpParseInputTextPrefix(TMP_Text __instance)
        {
            try
            {
                string current = __instance.m_text;
                string translated = Translate(current, GetHierarchyPath(__instance));
                if (!string.Equals(current, translated, StringComparison.Ordinal))
                    __instance.m_text = translated;
            }
            catch
            {
            }
        }

        private static void CrateLootTextUpdatePostfix(object __instance)
        {
            try
            {
                UnityEngine.Component flyer = __instance as UnityEngine.Component;
                TranslateTextHierarchy(flyer);
            }
            catch
            {
            }
        }

        private static void DailyTaskDescriptionPostfix(ref string __result)
        {
            try
            {
                __result = Translate(__result, string.Empty);
            }
            catch
            {
            }
        }

        private static void DailyTaskUiPostfix(object __instance)
        {
            try
            {
                TranslateTextHierarchy(__instance as UnityEngine.Component);
            }
            catch
            {
            }
        }

        private static void TranslateTextHierarchy(UnityEngine.Component rootComponent)
        {
            if (rootComponent == null || rootComponent.transform == null)
                return;

            List<UnityEngine.Transform> pending = new List<UnityEngine.Transform>();
            pending.Add(rootComponent.transform);
            for (int index = 0; index < pending.Count; index++)
            {
                UnityEngine.Transform current = pending[index];
                TMP_Text tmp = current.GetComponent<TMP_Text>();
                if (tmp != null)
                    TranslateCurrentText(tmp);

                UnityEngine.TextMesh textMesh = current.GetComponent<UnityEngine.TextMesh>();
                if (textMesh != null)
                    TranslateCurrentText(textMesh);

                for (int childIndex = 0; childIndex < current.childCount; childIndex++)
                {
                    UnityEngine.Transform child = current.GetChild(childIndex);
                    if (child != null)
                        pending.Add(child);
                }
            }
        }

        private static void TranslateCurrentText(TMP_Text component)
        {
            string current = component.text;
            string translated = Translate(current, GetHierarchyPath(component));
            if (!string.Equals(current, translated, StringComparison.Ordinal))
                component.text = translated;
        }

        private static void TranslateCurrentText(UnityEngine.TextMesh component)
        {
            string current = component.text;
            string translated = Translate(current, GetHierarchyPath(component));
            if (!string.Equals(current, translated, StringComparison.Ordinal))
                component.text = translated;
        }

        private static string Translate(string text, string hierarchyPath)
        {
            if (text == null)
                return null;

            if (!ChatTextTranslationPolicy.ShouldTranslate(hierarchyPath)
                || !UserGeneratedTextTranslationPolicy.ShouldTranslate(hierarchyPath))
                return text;

            if (!_runtimeWeaponExported && IsWeaponPanelMarker(text))
            {
                _runtimeWeaponExported = true;
                ExportRuntimeWeaponLocalization();
            }

            if (DoNotTranslateText(text, hierarchyPath))
                return text;

            string translated = TranslateWeaponVariant(text);
            if (!string.Equals(text, translated, StringComparison.Ordinal))
                return translated;

            if (Map.TryGetValue(text, out translated))
                return translated;

            translated = GameLocalizationPolicy.TranslateTaskDescription(
                text,
                TranslateWeaponVariant,
                TranslateTaskToken,
                TranslateTaskToken);
            if (!string.Equals(text, translated, StringComparison.Ordinal))
                return translated;

            translated = TranslateWeaponVariant(text);
            if (!string.Equals(text, translated, StringComparison.Ordinal))
                return translated;

            string trimmed = text.Trim();
            if (trimmed.Length != text.Length)
            {
                if (!Map.TryGetValue(trimmed, out translated))
                {
                    translated = TranslateWeaponVariant(trimmed);
                }
                if (!string.Equals(trimmed, translated, StringComparison.Ordinal))
                {
                    int prefixLength = 0;
                    while (prefixLength < text.Length && char.IsWhiteSpace(text[prefixLength]))
                        prefixLength++;

                    int suffixStart = text.Length - 1;
                    while (suffixStart >= 0 && char.IsWhiteSpace(text[suffixStart]))
                        suffixStart--;

                    return text.Substring(0, prefixLength) + translated + text.Substring(suffixStart + 1);
                }
            }

            translated = GameLocalizationPolicy.ReplaceWeaponNamesInsideText(
                text, WeaponTextKeys, TranslateWeaponVariant);
            if (!string.Equals(text, translated, StringComparison.Ordinal))
                return translated;

            if (text.Equals("Init", StringComparison.Ordinal))
                return "初始化";

            const string methodTwoPrefix = "METHOD TWO IN ";
            if (text.StartsWith(methodTwoPrefix, StringComparison.Ordinal))
                return "方法二倒计时 " + text.Substring(methodTwoPrefix.Length);

            translated = TranslateLevelPrefix(text);
            if (translated != null)
                return translated;

            translated = TranslateTurnCounter(text);
            if (translated != null)
                return translated;

            RecordUnmatched(text);
            return text;
        }

        private static string TranslateTaskToken(string source)
        {
            if (string.IsNullOrEmpty(source))
                return source;

            string translated = TranslateWeaponVariant(source);
            if (!string.Equals(source, translated, StringComparison.Ordinal))
                return translated;

            string trimmed = source.Trim();
            translated = TranslateWeaponVariant(trimmed);
            if (!string.Equals(trimmed, translated, StringComparison.Ordinal))
                return translated;

            if (Map.TryGetValue(trimmed, out translated))
                return translated;

            return string.Equals(trimmed, translated, StringComparison.Ordinal)
                ? trimmed
                : translated;
        }

        private static string TranslateWeaponVariant(string source)
        {
            if (string.IsNullOrEmpty(source))
                return source;

            if (RuntimeWeaponTranslations.TryGetValue(source.Trim(), out string runtimeTranslation)
                && !string.IsNullOrEmpty(runtimeTranslation))
                return runtimeTranslation;

            string translated = GameLocalizationPolicy.ResolveWeaponDisplayTranslation(
                source, Map, WeaponCanonicalKeys, GameLocalizationCache, _gameLocalizationLookup);
            if (!string.Equals(source, translated, StringComparison.Ordinal))
                return translated;

            string canonical = GameLocalizationPolicy.ResolveCanonicalWeaponKey(source, WeaponCanonicalKeys);
            if (canonical == null)
                return source;

            if (Map.TryGetValue(canonical, out string canonicalTranslation))
                return canonicalTranslation;

            return source;
        }

        private static string TranslateTurnCounter(string text)
        {
            const string prefix = "Turn ";
            if (!text.StartsWith(prefix, StringComparison.Ordinal))
                return null;

            string suffix = text.Substring(prefix.Length).Trim();
            if (suffix.Length == 0)
                return null;

            int slashIndex = suffix.IndexOf('/');
            if (slashIndex >= 0)
            {
                string left = suffix.Substring(0, slashIndex).Trim();
                string right = suffix.Substring(slashIndex + 1).Trim();
                if (IsAsciiDigits(left) && IsAsciiDigits(right))
                    return "回合 " + left + " / " + right;
                return null;
            }

            if (IsAsciiDigits(suffix))
                return "第 " + suffix + " 回合";

            return null;
        }

        private static string TranslateLevelPrefix(string text)
        {
            const string upperPrefix = "LEVEL ";
            const string titlePrefix = "Level ";
            string suffix = null;
            if (text.StartsWith(upperPrefix, StringComparison.Ordinal))
                suffix = text.Substring(upperPrefix.Length);
            else if (text.StartsWith(titlePrefix, StringComparison.Ordinal))
                suffix = text.Substring(titlePrefix.Length);

            if (suffix == null || suffix.Length == 0)
                return null;

            for (int i = 0; i < suffix.Length; i++)
            {
                if (suffix[i] < '0' || suffix[i] > '9')
                    return null;
            }
            return suffix + "级";
        }

        private static bool IsAsciiDigits(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] < '0' || value[i] > '9')
                    return false;
            }
            return true;
        }

        private static string GetHierarchyPath(UnityEngine.Component component)
        {
            try
            {
                if (component == null)
                    return string.Empty;

                UnityEngine.Transform transform = component.transform;
                if (transform == null)
                    return string.Empty;

                StringBuilder builder = new StringBuilder(160);
                while (transform != null)
                {
                    if (builder.Length > 0)
                        builder.Insert(0, '/');
                    builder.Insert(0, transform.name);
                    transform = transform.parent;
                }
                return builder.ToString();
            }
            catch
            {
                return string.Empty;
            }
        }

        private static bool DoNotTranslateText(string text, string hierarchyPath)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;
            string normalized = text.Trim();
            if (ShouldPreserveDogTagRuntimeKey(normalized))
                return true;
            if (ShouldPreserveDogTagCardText(normalized, hierarchyPath))
                return true;
            if (IsDogTagUiText(normalized) && !ShouldTranslateDogTagVisibleText(normalized))
                return true;
            return false;
        }

        private static bool ShouldPreserveDogTagRuntimeKey(string text)
        {
            switch (text)
            {
                case "DailyDogtagBlurb":
                case "DogtagArea":
                case "DogtagOptions":
                case "DogtagSkipped":
                case "DogtagUnlocked":
                case "SetDogtag":
                case "SkipDailyDogtag":
                    return true;
                default:
                    return text.StartsWith("dogtag_", StringComparison.OrdinalIgnoreCase);
            }
        }

        private static bool ShouldPreserveDogTagCardText(string text, string hierarchyPath)
        {
            if (!IsDogTagCardOrSlotPath(hierarchyPath))
                return false;

            switch (text)
            {
                case "Username":
                case "COMMON":
                case "UNCOMMON":
                case "RARE":
                case "ULTRA RARE":
                case "LEGENDARY":
                case "UNLOCKED":
                case "OWNED":
                case "LEVEL":
                case "Level":
                case "DOGTAG":
                case "Dogtag":
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsDogTagCardOrSlotPath(string hierarchyPath)
        {
            if (string.IsNullOrEmpty(hierarchyPath))
                return false;

            return hierarchyPath.IndexOf("Dogtag.prefab", StringComparison.OrdinalIgnoreCase) >= 0
                || hierarchyPath.IndexOf("HubDogtagSlot", StringComparison.OrdinalIgnoreCase) >= 0
                || hierarchyPath.IndexOf("ShopTile_Dogtag", StringComparison.OrdinalIgnoreCase) >= 0
                || hierarchyPath.IndexOf("DogtagGridItem", StringComparison.OrdinalIgnoreCase) >= 0
                || hierarchyPath.IndexOf("DailyDogtagPopup", StringComparison.OrdinalIgnoreCase) >= 0
                || hierarchyPath.IndexOf("/Dogtag/", StringComparison.OrdinalIgnoreCase) >= 0
                || hierarchyPath.EndsWith("/Dogtag", StringComparison.OrdinalIgnoreCase)
                || hierarchyPath.IndexOf("DogtagCard", StringComparison.OrdinalIgnoreCase) >= 0
                || hierarchyPath.IndexOf("DogTagCard", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool ShouldTranslateDogTagVisibleText(string text)
        {
            switch (text)
            {
                case "DOGTAGS":
                case "Dogtags":
                case "DOGTAG":
                case "Dogtag":
                case "Daily Dogtag":
                case "DAILY DOGTAG":
                case "Daily Dogtag - Complete Daily Challenges":
                case "Daily Dogtag- Complete all 3 daily challenges to uncover- Unlock in the shop or skip for Cosmetic Point rewards":
                case "Dogtags- This update contains 101 unique collectable dogtags unlocked in various ways- rep your favorite!":
                case "Skip Dogtag":
                case "Skip this Dogtag for a 5 Cosmetic Point reward?\n(You won't be able to unlock this dogtag until you earn it again)":
                case "Unlock 5 Daily Dogtags":
                case "Added a heap of new Dogtags":
                case "DOGTAG ERROR:":
                case "DOGTAG UNLOCKED":
                case "COMMON":
                case "UNCOMMON":
                case "RARE":
                case "ULTRA RARE":
                case "LEGENDARY":
                case "UNLOCKED":
                case "OWNED":
                case "LEVEL":
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsDogTagUiText(string text)
        {
            return text.IndexOf("Dogtag", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("Dogtags", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void RecordUnmatched(string text)
        {
            if (Map.ContainsKey(text))
                return;
            if (ContainsCjk(text))
                return;
            if (text.Length < 2 || text.Length > 240)
                return;
            if (Unmatched.Count >= 300 || !Unmatched.Add(text))
                return;
            if (!LooksVisibleEnglish(text))
                return;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_unmatchedPath));
                File.AppendAllText(_unmatchedPath, DateTime.Now.ToString("s") + "\t" + text.Replace("\r", "\\r").Replace("\n", "\\n") + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
            }
        }

        private static int ExportRuntimeWeaponLocalization()
        {
            string path = Path.Combine(Paths.ConfigPath, "SSLWeaponNameTranslator", "weapon-variant-runtime-localization.csv");
            List<string> keys = new List<string>(WeaponVariantKeys);
            keys.Sort(StringComparer.Ordinal);
            int translated = 0;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (StreamWriter writer = new StreamWriter(path, false, new UTF8Encoding(true)))
                {
                    writer.WriteLine("EnglishName,LocalizationKey,FinalDisplayName,TranslationSource,ChineseFontRuntime");
                    foreach (string key in keys)
                    {
                        string finalText = TranslateWeaponVariant(key);
                        string localizationKey = GameLocalizationPolicy.ResolveCanonicalWeaponKey(
                            key, WeaponCanonicalKeys);
                        bool gameLookupHit = localizationKey != null
                            && GameLocalizationCache.ContainsKey(localizationKey);
                        bool mapHit = !gameLookupHit && Map.ContainsKey(key);
                        if (!string.Equals(finalText, key, StringComparison.Ordinal))
                            translated++;

                        writer.WriteLine(CsvField(key) + "," + CsvField(localizationKey ?? string.Empty) + ","
                            + CsvField(finalText) + ","
                            + CsvField(mapHit ? "SSLWeaponNameTranslator map" : gameLookupHit ? "Game localization lookup" : "Unresolved")
                            + "," + CsvField(finalText == key ? "English glyphs" : "SSLChineseFontRuntime fallback"));
                    }
                }

                _logger?.LogInfo("Exported runtime weapon localization: rows=" + keys.Count
                    + ", translated=" + translated + ", path=" + path);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("Runtime weapon localization export failed: " + ex.Message);
            }

            return translated;
        }

        private static string CsvField(string value)
        {
            if (value == null)
                return "\"\"";
            return "\"" + value.Replace("\"", "\"\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
        }

        private static bool IsWeaponPanelMarker(string text)
        {
            return string.Equals(text.Trim(), "WEAPONS", StringComparison.OrdinalIgnoreCase)
                || string.Equals(text.Trim(), "武器", StringComparison.Ordinal);
        }

        private static bool LooksVisibleEnglish(string text)
        {
            int letters = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch >= 'A' && ch <= 'Z' || ch >= 'a' && ch <= 'z')
                    letters++;
            }
            return letters >= 2;
        }

        private static bool ContainsCjk(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if ((ch >= '\u3400' && ch <= '\u9fff') || (ch >= '\uf900' && ch <= '\ufaff'))
                    return true;
            }
            return false;
        }

        public sealed class ExistingTextSceneSweeper : MonoBehaviour
        {
            public static ManualLogSource Logger;

            private static bool _initialized;
            private static float _nextSweepTime;
            private static int _sweepCount;
            private static int _lastSceneHandle = int.MinValue;

            public ExistingTextSceneSweeper(IntPtr ptr) : base(ptr)
            {
            }

            public static void InitializeStatic()
            {
                _initialized = true;
                _lastSceneHandle = int.MinValue;
                ResetSweepBudgetForScene();
            }

            public void Update()
            {
                TrySweep();
            }

            public static void TrySweep()
            {
                ResetSweepBudgetForScene();
                if (!_initialized || _sweepCount >= ExistingTextSweepPolicy.MaxSweepsPerScene)
                    return;
                if (Time.realtimeSinceStartup < _nextSweepTime)
                    return;

                _sweepCount++;
                _nextSweepTime = Time.realtimeSinceStartup + ExistingTextSweepPolicy.SweepIntervalSeconds;
                int translated = ScanExistingText();
                if (!Plugin._runtimeWeaponExported && Time.realtimeSinceStartup >= 5f)
                {
                    Plugin.ExportRuntimeWeaponLocalization();
                    Plugin._runtimeWeaponExported = true;
                }
                if (translated > 0 || _sweepCount == ExistingTextSweepPolicy.MaxSweepsPerScene)
                {
                    Logger?.LogInfo("Existing text scene sweep " + _sweepCount + "/"
                        + ExistingTextSweepPolicy.MaxSweepsPerScene + ": translated=" + translated);
                }
            }

            private static void ResetSweepBudgetForScene()
            {
                try
                {
                    Scene scene = SceneManager.GetActiveScene();
                    if (scene.handle == _lastSceneHandle)
                        return;

                    _lastSceneHandle = scene.handle;
                    _sweepCount = 0;
                    _nextSweepTime = Time.realtimeSinceStartup + ExistingTextSweepPolicy.InitialDelaySeconds;
                }
                catch
                {
                    if (_nextSweepTime <= 0f)
                        _nextSweepTime = Time.realtimeSinceStartup + ExistingTextSweepPolicy.InitialDelaySeconds;
                }
            }

            private static int ScanExistingText()
            {
                return ScanTmpText() + ScanUiText() + ScanTextMesh();
            }

            private static int ScanTmpText()
            {
                int translated = 0;
                try
                {
                    Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<UnityEngine.Object> objects =
                        UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<TMP_Text>(), true);
                    foreach (UnityEngine.Object raw in objects)
                    {
                        try
                        {
                            TMP_Text component = raw == null ? null : raw.TryCast<TMP_Text>();
                            if (component != null && TryTranslateExistingTmp(component))
                                translated++;
                        }
                        catch
                        {
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger?.LogWarning("Existing TMP text scene sweep failed: " + ex.Message);
                }
                return translated;
            }

            private static int ScanUiText()
            {
                int translated = 0;
                try
                {
                    Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<UnityEngine.Object> objects =
                        UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<UnityEngine.UI.Text>(), true);
                    foreach (UnityEngine.Object raw in objects)
                    {
                        try
                        {
                            UnityEngine.UI.Text component = raw == null ? null : raw.TryCast<UnityEngine.UI.Text>();
                            if (component != null && TryTranslateExistingUiText(component))
                                translated++;
                        }
                        catch
                        {
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger?.LogWarning("Existing UI.Text scene sweep failed: " + ex.Message);
                }
                return translated;
            }

            private static int ScanTextMesh()
            {
                int translated = 0;
                try
                {
                    Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<UnityEngine.Object> objects =
                        UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<UnityEngine.TextMesh>(), true);
                    foreach (UnityEngine.Object raw in objects)
                    {
                        try
                        {
                            UnityEngine.TextMesh component = raw == null ? null : raw.TryCast<UnityEngine.TextMesh>();
                            if (component != null && TryTranslateExistingTextMesh(component))
                                translated++;
                        }
                        catch
                        {
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger?.LogWarning("Existing TextMesh scene sweep failed: " + ex.Message);
                }
                return translated;
            }

            private static bool TryTranslateExistingTmp(TMP_Text component)
            {
                string current = component.text;
                string translated = Translate(current, GetHierarchyPath(component));
                if (!ExistingTextSweepPolicy.ShouldAssignTranslation(current, translated))
                    return false;
                component.text = translated;
                return true;
            }

            private static bool TryTranslateExistingUiText(UnityEngine.UI.Text component)
            {
                string current = component.text;
                string translated = Translate(current, GetHierarchyPath(component));
                if (!ExistingTextSweepPolicy.ShouldAssignTranslation(current, translated))
                    return false;
                component.text = translated;
                return true;
            }

            private static bool TryTranslateExistingTextMesh(UnityEngine.TextMesh component)
            {
                string current = component.text;
                string translated = Translate(current, GetHierarchyPath(component));
                if (!ExistingTextSweepPolicy.ShouldAssignTranslation(current, translated))
                    return false;
                component.text = translated;
                return true;
            }
        }

    }
}
