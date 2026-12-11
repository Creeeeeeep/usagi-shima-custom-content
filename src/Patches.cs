using System;
using System.Collections.Generic;
using HarmonyLib;
using Source;
using Source.Config;
using Source.Systems;
using Source.Components;
using Source.Utilities;
using UnityEngine;

namespace UsagiShima.CustomItems
{
    // ---------------------------------------------------------------- 物品

    /// <summary>游戏第一次拿 ConstructConfig 时把自定义物品塞进去。</summary>
    [HarmonyPatch(typeof(ConstructConfig), "get_Instance")]
    internal static class PatchConstructConfigInstance
    {
        private static void Postfix(ConstructConfig __result)
        {
            ContentRegistrar.EnsureRegistered(__result);
        }
    }

    /// <summary>inactive 模板实例化出来也是 inactive，生成后立刻激活。</summary>
    [HarmonyPatch(typeof(ConstructUtilities), "_SpawnConstructGameObject")]
    internal static class PatchSpawnConstructGameObject
    {
        private static void Postfix(GameObject __result)
        {
            if (__result != null && !__result.activeSelf)
            {
                __result.SetActive(true);
            }
        }
    }

    /// <summary>商店补货后把自定义物品补回货架。</summary>
    [HarmonyPatch(typeof(GuiShopSystem), "RefreshShopStock")]
    internal static class PatchRefreshShopStock
    {
        private static void Postfix()
        {
            ContentRegistrar.EnsureShopStock();
        }
    }

    /// <summary>读档后补货，让老存档也能直接买到新物品。</summary>
    [HarmonyPatch(typeof(SaveLoadSystem), "LoadGame")]
    internal static class PatchLoadGame
    {
        private static void Postfix()
        {
            GameState state = Globals.GameState;
            CustomItemsPlugin.Log.LogInfo("[CustomContent] LoadGame 完成，ShopItems=" +
                                          (state == null || state.ShopItems == null ? -1 : state.ShopItems.Count));
            ContentRegistrar.SanitizeSaveState();
            ContentRegistrar.EnsureShopStock();
            BunRegistrar.LogBunSaveStates();

            if (CustomItemsPlugin.SpawnProbe != null && CustomItemsPlugin.SpawnProbe.Value)
            {
                ContentRegistrar.RunSpawnProbe();
            }
        }
    }

    /// <summary>物品从背包取出/放置到岛上时播放自定义音效。</summary>
    [HarmonyPatch(typeof(ConstructUtilities), "SpawnConstruct",
        new Type[] { typeof(ConstructId), typeof(Vector3), typeof(bool) })]
    internal static class PatchSpawnConstructSfx
    {
        private static void Postfix(ConstructId constructId, Vector3 position)
        {
            if (ContentRegistrar.TryGetSfx(constructId, out AudioClip clip, out float volume))
            {
                AudioModule.PlayAt(clip, position, volume);
            }
        }
    }

    // ---------------------------------------------------------------- 兔子

    /// <summary>兜底：游戏第一次拿 BunConfig 时注册自定义兔子。</summary>
    [HarmonyPatch(typeof(BunConfig), "get_Instance")]
    internal static class PatchBunConfigInstance
    {
        private static void Postfix(BunConfig __result)
        {
            BunRegistrar.EnsureRegistered(__result);
        }
    }

    /// <summary>
    /// 存档修复会用 Enum.IsDefined 判定 BunType 是否合法，自定义兔子不在枚举里
    /// 会被当成脏数据丢掉（好感度/访问次数每读档清零），这里放行。
    /// </summary>
    [HarmonyPatch(typeof(DebugSaveUtilities), "IsRealBunType")]
    internal static class PatchIsRealBunType
    {
        private static bool Prefix(BunType bunType, ref bool __result)
        {
            if (!BunRegistrar.IsCustomBun(bunType))
            {
                return true;
            }

            __result = true;
            return false;
        }
    }

    /// <summary>把 "Sprites/Buns/{自定义id}/..." 重定向到 base 兔子的资源并改色。</summary>
    [HarmonyPatch(typeof(SpriteUtilities), nameof(SpriteUtilities.LoadSprites))]
    internal static class PatchLoadSprites
    {
        private static bool Prefix(string path, ref List<Sprite> __result)
        {
            if (!BunRegistrar.TryRedirect(path, out CustomBun bun, out string basePath))
            {
                return true;
            }

            __result = BunRegistrar.RecolorSprites(bun, SpriteUtilities.LoadSprites(basePath));
            return false;
        }
    }

    /// <summary>跑步小游戏用的可见帧列表，同样要重定向 + 改色。</summary>
    [HarmonyPatch(typeof(SpriteUtilities), nameof(SpriteUtilities.LoadVisibleSprites))]
    internal static class PatchLoadVisibleSprites
    {
        private static bool Prefix(string path, List<Sprite> loadedSprites, ref List<Sprite> __result)
        {
            if (!BunRegistrar.TryRedirect(path, out CustomBun bun, out string basePath))
            {
                return true;
            }

            List<Sprite> sprites = SpriteUtilities.LoadVisibleSprites(basePath, loadedSprites);
            __result = BunRegistrar.RecolorSprites(bun, sprites);
            return false;
        }
    }

    /// <summary>打开"添加物品"面板时屏蔽游戏输入，免得点界面时把东西拖到岛上。</summary>
    [HarmonyPatch(typeof(Source.Controllers.InputController), "Update")]
    internal static class PatchInputControllerUpdate
    {
        private static bool Prefix()
        {
            return !AddItemUi.Visible;
        }
    }

    /// <summary>
    /// 小兔快跑：平的东西（栅栏、地砖）不该当障碍物，原版用 ExcludedObstacles 写死了 ID，
    /// 自定义物品靠 manifest 的 bunRunObstacle=false 在这里跳过。
    /// </summary>
    [HarmonyPatch(typeof(MiniGameBunRunSystem), "AddObstacleEntries")]
    internal static class PatchBunRunObstacleEntries
    {
        private static bool Prefix(Transform __0)
        {
            return !ContentRegistrar.IsBunRunExcluded(__0);
        }
    }

    /// <summary>开局时把"障碍物里有多少自定义物品"打进日志，方便排查。</summary>
    [HarmonyPatch(typeof(MiniGameBunRunSystem), "CollectObstacles")]
    internal static class PatchBunRunCollectObstacles
    {
        private static void Postfix(MiniGameBunRunSystem __instance)
        {
            try
            {
                System.Reflection.FieldInfo field = AccessTools.Field(typeof(MiniGameBunRunSystem), "_obstacleList");
                if (!(field?.GetValue(__instance) is System.Collections.IList list))
                {
                    return;
                }

                int custom = 0;
                List<string> names = new List<string>();

                // 先按 manifest 的 bunRunObstacle=false 把"平的东西"从障碍物里剔掉
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    object item = list[i];
                    System.Reflection.FieldInfo constructField = item.GetType().GetField("Construct");
                    if (constructField?.GetValue(item) is Source.Components.ConstructComponent excluded &&
                        (ContentRegistrar.IsBunRunExcluded(excluded) || !excluded.gameObject.activeInHierarchy))
                    {
                        list.RemoveAt(i);
                    }
                }

                foreach (object obstacle in list)
                {
                    System.Reflection.FieldInfo constructField = obstacle.GetType().GetField("Construct");
                    if (constructField?.GetValue(obstacle) is Source.Components.ConstructComponent component &&
                        (int)component.ConstructId >= 1000)
                    {
                        custom++;
                        names.Add(component.ConstructId.ToString());
                    }
                }

                CustomItemsPlugin.Log.LogInfo($"[CustomContent] 小兔快跑障碍物共 {list.Count} 个，其中自定义物品 {custom} 个" +
                                              (custom > 0 ? "（" + string.Join(", ", names.ToArray()) + "）" : ""));
            }
            catch (Exception e)
            {
                CustomItemsPlugin.Log.LogWarning("[CustomContent] 统计小兔快跑障碍物失败: " + e.Message);
            }
        }
    }

    /// <summary>
    /// 商店货架兜底：万一某个物品的 ConstructData 查不到（例如手动删了 manifest 里的条目），
    /// 直接把这条从列表里剔掉，避免整个商店因为空引用而买不了。
    /// </summary>
    [HarmonyPatch(typeof(Source.Utilities.GuiItemSlotUtilities), nameof(Source.Utilities.GuiItemSlotUtilities.FillGuiItemSlots))]
    internal static class PatchFillGuiItemSlots
    {
        private static void Prefix(List<Source.Components.Item> sourceItems)
        {
            sourceItems?.RemoveAll(item => item == null || item.ConstructData == null);
        }
    }

    /// <summary>购买/出售时打日志，万一买不了能直接从日志看出是哪一步卡住。</summary>
    [HarmonyPatch(typeof(GuiShopSystem), "HandleBuySellTrigger")]
    internal static class PatchHandleBuySellTrigger
    {
        private static void Prefix(ShopMode mode, Item item, int quantity)
        {
            try
            {
                ConstructData data = item != null ? item.ConstructData : null;
                CustomItemsPlugin.Log.LogInfo(
                    $"[CustomContent][商店] {mode} id={(item != null ? item.ConstructId.ToString() : "null")} " +
                    $"qty={quantity} price={(data != null ? data.Price : -1)} " +
                    $"carrots={(Globals.GameState != null ? Globals.GameState.RegularCarrots : -1)}");
            }
            catch (Exception e)
            {
                CustomItemsPlugin.Log.LogWarning("[CustomContent][商店] 记录购买信息失败: " + e.Message);
            }
        }

        private static Exception Finalizer(Exception __exception)
        {
            if (__exception != null)
            {
                CustomItemsPlugin.Log.LogError("[CustomContent][商店] 购买/出售异常: " + __exception);
            }
            return __exception;
        }
    }

    /// <summary>本地化表加载后注入自定义兔子的名字。</summary>    [HarmonyPatch(typeof(Localization), nameof(Localization.Load))]
    internal static class PatchLocalizationLoad
    {
        private static void Postfix()
        {
            BunRegistrar.InjectLocalization();
        }
    }

    /// <summary>
    /// 名字兜底：图鉴/通知都走 Localization.Text("BUN_XXX")，
    /// 表里没有这个 key 时会原样返回 key（界面就显示成 BUN_SKY），这里直接给出正确名字。
    /// </summary>
    [HarmonyPatch(typeof(Localization), "Text", new Type[] { typeof(string), typeof(bool) })]
    internal static class PatchLocalizationText
    {
        private static void Postfix(string __0, ref string __result)
        {
            if (BunRegistrar.TryGetNameText(__0, out string text))
            {
                __result = text;
            }
        }
    }

    /// <summary>图鉴详情页按 BunName 播放专属动画，自定义兔子需要现补一个。</summary>
    [HarmonyPatch(typeof(Source.Components.AnimationComponent), "PlayAnimation", new Type[] { typeof(string) })]
    internal static class PatchPlayAnimation
    {
        private static void Prefix(Source.Components.AnimationComponent __instance, string __0)
        {
            BunRegistrar.TryEnsureBookAnimation(__instance, __0);
        }
    }
}

