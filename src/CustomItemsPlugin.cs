using System;
using System.Collections;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Source.Config;
using UnityEngine;

namespace UsagiShima.CustomItems
{
    /// <summary>
    /// Usagi Shima 内容扩展加载器：
    ///  - 自定义家具 / 植物 / 摆件（运行期注册进 ConstructConfig，克隆原版预制体换贴图）
    ///  - 自定义兔子（克隆原版 BunData + 运行期改色）
    ///  - PNG 图集批量导入、物品自定义音效
    /// </summary>
    [BepInPlugin(Guid, "Usagi Shima - Custom Content", Version)]
    public sealed class CustomItemsPlugin : BaseUnityPlugin
    {
        public const string Guid = "usagishima.customcontent";
        public const string Version = "0.9.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> DebugKeys;
        internal static ConfigEntry<bool> SelfTest;
        internal static ConfigEntry<bool> SpawnProbe;
        internal static ConfigEntry<bool> DumpBunSprites;

        private static string _modDir;

        internal static string ModDirectory => _modDir;

        private void Awake()
        {
            Log = Logger;
            _modDir = Path.Combine(Paths.PluginPath, "UsagiShima.CustomItems");

            DebugKeys = Config.Bind("General", "DebugKeys", true,
                "按 F8 把每种自定义物品各发一个到背包；按 F9 直接让自定义兔子来岛上。");
            SelfTest = Config.Bind("General", "SelfTest", true,
                "注册完成后做一次自检，并把结果写进 BepInEx 日志。");
            SpawnProbe = Config.Bind("General", "DebugSpawnProbe", false,
                "读档后把每种自定义物品试着生成一次并立刻销毁，用来验证生成/贴图链路。仅调试用。");
            DumpBunSprites = Config.Bind("General", "DebugDumpBunSprites", false,
                "把所有原版兔子的头像/身体帧导出到插件目录 dump/，用于挑选改色基准。仅调试用。");

            var harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(CustomItemsPlugin).Assembly);

            gameObject.AddComponent<AddItemUi>();

            Log.LogInfo($"[CustomContent] v{Version} 已加载，内容目录: {_modDir}");
        }

        /// <summary>
        /// 尽早抢在存档读取之前完成注册：每 0.5 秒试一次 Resources.Load，
        /// 物品和兔子各自就绪就各自注册。补丁里还有 get_Instance 兜底。
        /// </summary>
        private IEnumerator Start()
        {
            float deadline = Time.realtimeSinceStartup + 120f;
            bool itemsDone = false;
            bool bunsDone = false;

            while (Time.realtimeSinceStartup < deadline && !(itemsDone && bunsDone))
            {
                if (!itemsDone)
                {
                    ConstructConfig constructConfig = TryLoad<ConstructConfig>("ConstructConfig");
                    if (constructConfig != null)
                    {
                        ContentRegistrar.EnsureRegistered(constructConfig);
                        itemsDone = ContentRegistrar.IsRegistered;
                    }
                }

                if (!bunsDone)
                {
                    BunConfig bunConfig = TryLoad<BunConfig>("BunConfig");
                    if (bunConfig != null)
                    {
                        BunRegistrar.EnsureRegistered(bunConfig);
                        bunsDone = BunRegistrar.IsRegistered;

                        if (bunsDone && DumpBunSprites.Value)
                        {
                            BunRegistrar.DumpBaseBuns(bunConfig);
                        }
                    }
                }

                yield return new WaitForSecondsRealtime(0.5f);
            }

            if (!itemsDone || !bunsDone)
            {
                Log.LogWarning($"[CustomContent] 注册未全部完成（items={itemsDone}, buns={bunsDone}），交给 get_Instance 补丁兜底。");
            }
        }

        private static T TryLoad<T>(string resourceName) where T : UnityEngine.Object
        {
            try
            {
                return Resources.Load<T>(resourceName);
            }
            catch (Exception e)
            {
                Log.LogWarning($"[CustomContent] Resources.Load({resourceName}) 失败: {e.Message}");
                return null;
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F5))
            {
                AddItemUi.OpenFolder(Path.Combine(_modDir, "inbox"));
                return;
            }

            if (Input.GetKeyDown(KeyCode.F7))
            {
                AddItemUi ui = GetComponent<AddItemUi>();
                if (ui != null)
                {
                    ui.Toggle();
                }
                return;
            }

            if (Input.GetKeyDown(KeyCode.F6))
            {
                AddItemUi ui = GetComponent<AddItemUi>();
                if (ui != null)
                {
                    ui.AddSelectedToInventory();
                }
                return;
            }

            if (!DebugKeys.Value)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.F12))
            {
                ContentRegistrar.RecallPlacedItems();
            }

            if (Input.GetKeyDown(KeyCode.LeftBracket))
            {
                ContentRegistrar.ResizeSelected(-0.1f);
            }

            if (Input.GetKeyDown(KeyCode.RightBracket))
            {
                ContentRegistrar.ResizeSelected(0.1f);
            }

            if (Input.GetKeyDown(KeyCode.Backslash))
            {
                ContentRegistrar.ResizeSelected(0f, reset: true);
            }

            if (Input.GetKeyDown(KeyCode.F8))
            {
                ContentRegistrar.GrantAllToInventory();
            }

            if (Input.GetKeyDown(KeyCode.F9))
            {
                BunRegistrar.ForceVisitAll();
            }

            if (Input.GetKeyDown(KeyCode.F10))
            {
                BunRegistrar.StartBunRun();
            }

            if (Input.GetKeyDown(KeyCode.F11))
            {
                ContentRegistrar.PlaceSamplesNearCamera();
            }
        }
    }

    /// <summary>manifest.json 只读一次，物品/兔子/图集共用。</summary>
    internal static class ManifestLoader
    {
        private static ItemManifest _manifest;
        private static bool _loaded;

        public static ItemManifest Current
        {
            get
            {
                if (_loaded)
                {
                    return _manifest;
                }
                _loaded = true;
                _manifest = Load();
                return _manifest;
            }
        }

        public static string Directory => CustomItemsPlugin.ModDirectory;

        /// <summary>把当前内存里的 manifest 写回磁盘（"添加物品"界面用），先备份一份 .bak。</summary>
        public static bool Save(out string error)
        {
            error = null;
            try
            {
                string path = Path.Combine(CustomItemsPlugin.ModDirectory, "manifest.json");
                if (File.Exists(path))
                {
                    File.Copy(path, path + ".bak", true);
                }

                string json = Newtonsoft.Json.JsonConvert.SerializeObject(_manifest, Newtonsoft.Json.Formatting.Indented);
                File.WriteAllText(path, json, new System.Text.UTF8Encoding(false));
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        private static ItemManifest Load()
        {
            string path = Path.Combine(CustomItemsPlugin.ModDirectory, "manifest.json");
            if (!File.Exists(path))
            {
                LogUtil.Warn("[CustomContent] 找不到 manifest.json: " + path);
                return new ItemManifest();
            }

            string json = File.ReadAllText(path);
            ItemManifest manifest = Parse(path, json);
            if (manifest == null)
            {
                manifest = new ItemManifest();
            }

            LogUtil.Info($"[CustomContent] manifest 已读取：物品 {manifest.items?.Count ?? 0} 个，" +
                         $"兔子 {manifest.buns?.Count ?? 0} 只，图集 {manifest.atlases?.Count ?? 0} 张。");
            return manifest;
        }

        private static ItemManifest Parse(string path, string json)
        {
            try
            {
                ItemManifest parsed = Newtonsoft.Json.JsonConvert.DeserializeObject<ItemManifest>(json);
                if (parsed != null)
                {
                    return parsed;
                }
            }
            catch (Exception e)
            {
                LogUtil.Warn("[CustomContent] Newtonsoft.Json 解析失败，改用 JsonUtility: " + e.Message);
            }

            try
            {
                return JsonUtility.FromJson<ItemManifest>(json);
            }
            catch (Exception e)
            {
                LogUtil.Error($"[CustomContent] manifest.json 解析失败（{path}）: {e.Message}");
                return null;
            }
        }
    }

    internal static class LogUtil
    {
        public static void Info(string msg) => CustomItemsPlugin.Log.LogInfo(msg);
        public static void Warn(string msg) => CustomItemsPlugin.Log.LogWarning(msg);
        public static void Error(string msg) => CustomItemsPlugin.Log.LogError(msg);
    }
}













