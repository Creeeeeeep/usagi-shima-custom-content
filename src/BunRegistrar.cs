using System;
using System.Collections.Generic;
using HarmonyLib;
using Source;
using Source.Config;
using Source.Controllers;
using Source.Systems;
using Source.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UsagiShima.CustomItems
{
    internal sealed class RecolorSettings
    {
        public float HueShift;
        public float Saturation = 1f;
        public float SaturationFloor;
        public float Brightness = 1f;
        public bool FurOnly = true;
        public float HueTolerance = 0.09f;
        public bool KeepOutline = true;

        public bool IsIdentity => Mathf.Approximately(HueShift, 0f) &&
                                  Mathf.Approximately(Saturation, 1f) &&
                                  Mathf.Approximately(SaturationFloor, 0f) &&
                                  Mathf.Approximately(Brightness, 1f);
    }

    internal sealed class CustomBun
    {
        public int Id;
        public string Name;
        public BunType Type;
        public BunType BaseType;
        public BunData Data;
        public RecolorSettings Settings;
        public float[] FurHues = new float[0];

        public readonly Dictionary<Texture2D, Texture2D> TextureCache = new Dictionary<Texture2D, Texture2D>();
        public readonly Dictionary<Sprite, Sprite> SpriteCache = new Dictionary<Sprite, Sprite>();
        public readonly Dictionary<Sprite, Sprite> IconCache = new Dictionary<Sprite, Sprite>();
    }

    /// <summary>
    /// 自定义兔子：克隆原版 BunData，把头像/身体/动画帧在运行期改色，
    /// 并拦截 "Sprites/Buns/{id}/..." 的资源加载，让世界里的兔子也用改色后的图。
    /// </summary>
    internal static class BunRegistrar
    {
        internal static readonly List<CustomBun> Buns = new List<CustomBun>();

        /// <summary>BUN_XXX / BUN_ID → 自定义名字（用于把原版兔子改名）。</summary>
        private static readonly Dictionary<string, string> Renames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static bool _registered;
        private static bool _registering;

        public static bool IsRegistered => _registered;

        public static bool IsCustomBun(BunType type)
        {
            foreach (CustomBun bun in Buns)
            {
                if (bun.Type == type)
                {
                    return true;
                }
            }
            return false;
        }

        public static void EnsureRegistered(BunConfig config)
        {
            if (config == null || _registered || _registering)
            {
                return;
            }

            _registering = true;
            try
            {
                Register(config);
                _registered = true;
            }
            catch (Exception e)
            {
                LogUtil.Error("[CustomContent] 注册自定义兔子失败: " + e);
            }
            finally
            {
                _registering = false;
            }
        }

        private static void Register(BunConfig config)
        {
            ItemManifest manifest = ManifestLoader.Current;
            ParseRenames(manifest);

            if (manifest.buns == null || manifest.buns.Count == 0)
            {
                LogUtil.Info("[CustomContent] manifest 里没有自定义兔子。");
                return;
            }

            foreach (BunSpec spec in manifest.buns)
            {
                try
                {
                    BuildOne(config, spec);
                }
                catch (Exception e)
                {
                    LogUtil.Error($"[CustomContent] 兔子 '{spec?.id}' 创建失败: {e}");
                }
            }

            InvalidateLookupCache(config);
            LogUtil.Info($"[CustomContent] 已注册 {Buns.Count} 只自定义兔子: " +
                         string.Join(", ", Buns.ConvertAll(b => b.Name + "#" + b.Id).ToArray()));

            InjectLocalization();

            if (CustomItemsPlugin.SelfTest != null && CustomItemsPlugin.SelfTest.Value)
            {
                RunSelfTest();
            }
        }

        private static void ParseRenames(ItemManifest manifest)
        {
            if (manifest.renameBuns == null)
            {
                return;
            }

            foreach (BunRename rename in manifest.renameBuns)
            {
                if (rename == null || string.IsNullOrWhiteSpace(rename.from) || string.IsNullOrWhiteSpace(rename.to))
                {
                    continue;
                }

                string from = rename.from.Trim();
                string to = rename.to.Trim();
                Renames[from.ToUpperInvariant()] = to;

                if (Enum.TryParse(from, true, out BunType type) && type != BunType.None)
                {
                    Renames[((int)type).ToString()] = to;
                }

                LogUtil.Info($"[CustomContent] 兔子改名: {from} → {to}");
            }
        }

        private static void BuildOne(BunConfig config, BunSpec spec)
        {
            if (spec == null)
            {
                return;
            }

            if (!int.TryParse(spec.id, out int id) || id <= 0)
            {
                LogUtil.Error($"[CustomContent] 兔子 id 非法: '{spec.id}'");
                return;
            }

            BunType type = (BunType)id;
            if (config.GetBunDataByType(type) != null)
            {
                LogUtil.Error($"[CustomContent] 兔子 id {id} 已存在，跳过 '{spec.name}'。");
                return;
            }

            if (!Enum.TryParse(spec.baseBun, true, out BunType baseType) || baseType == BunType.None)
            {
                LogUtil.Error($"[CustomContent] '{spec.name}' 的 baseBun '{spec.baseBun}' 不是有效的 BunType。");
                return;
            }

            BunData baseData = config.GetBunDataByType(baseType);
            if (baseData == null)
            {
                LogUtil.Error($"[CustomContent] 找不到原版兔子 {baseType}。");
                return;
            }

            RecolorSettings settings = new RecolorSettings
            {
                HueShift = spec.hueShift,
                Saturation = spec.saturation <= 0f ? 1f : spec.saturation,
                SaturationFloor = Mathf.Clamp01(spec.saturationFloor),
                Brightness = spec.brightness <= 0f ? 1f : spec.brightness,
                FurOnly = !string.Equals(spec.recolorMode, "all", StringComparison.OrdinalIgnoreCase),
                HueTolerance = Mathf.Clamp(spec.hueTolerance <= 0f ? 0.09f : spec.hueTolerance, 0.01f, 0.5f),
                KeepOutline = spec.keepOutline,
            };

            string bunName = string.IsNullOrWhiteSpace(spec.name) ? "BUN" + id : spec.name.Trim();

            CustomBun bun = new CustomBun
            {
                Id = id,
                Name = bunName,
                Type = type,
                BaseType = baseType,
                Settings = settings,
                FurHues = CollectFurHues(baseData),
            };

            BunData data = new BunData
            {
                Id = type,
                BunName = bunName,
                IsSpecial = false,
                IsLop = baseData.IsLop,
                CanWearHat = baseData.CanWearHat,
                FurSheddingMultiplier = baseData.FurSheddingMultiplier,
                FurColor = Shift(baseData.FurColor, settings),
                AdditionalFurColors = CloneFurColors(baseData.AdditionalFurColors, settings),
                Personality = string.IsNullOrWhiteSpace(spec.personality) ? baseData.Personality : spec.personality,
                Favorites = new List<ConstructId>(baseData.Favorites),
                KeepsakeId = baseData.KeepsakeId,
                avatarHead = RecolorAnimation(bun, baseData.avatarHead, worldSprite: false),
                avatarHeadAlt = RecolorAnimation(bun, baseData.avatarHeadAlt, worldSprite: false),
                avatarBody = RecolorAnimation(bun, baseData.avatarBody, worldSprite: false),
                avatarSpecialAnimation = RecolorAnimation(bun, baseData.avatarSpecialAnimation, worldSprite: false),
            };

            bun.Data = data;
            config.AllBuns.Add(data);
            Buns.Add(bun);

            LogUtil.Info($"[CustomContent] + 兔子 {data.BunName} (id={id}, base={baseType}, " +
                         $"hue={settings.HueShift:0}, sat={settings.Saturation:0.00}, " +
                         $"mode={(settings.FurOnly ? "fur" : "all")}, 毛色基准={bun.FurHues.Length} 个, " +
                         $"头像帧={data.avatarHead.Frames.Count}, 身体帧={data.avatarBody.Frames.Count}, " +
                         $"图鉴帧={data.avatarSpecialAnimation.Frames.Count})");
        }

        /// <summary>收集 base 兔子的毛色色相，用于"只染毛、不染手持物品"。</summary>
        private static float[] CollectFurHues(BunData data)
        {
            List<float> hues = new List<float>();
            AddFurHue(data.FurColor, hues);
            if (data.AdditionalFurColors != null)
            {
                foreach (BunFurColor color in data.AdditionalFurColors)
                {
                    AddFurHue(color.Color, hues);
                }
            }
            return hues.ToArray();
        }

        private static void AddFurHue(Color color, List<float> hues)
        {
            Color.RGBToHSV(color, out float h, out float s, out _);
            if (s < 0.04f || hues.Contains(h))
            {
                return;
            }
            hues.Add(h);
        }

        private static List<BunFurColor> CloneFurColors(List<BunFurColor> source, RecolorSettings settings)
        {
            List<BunFurColor> list = new List<BunFurColor>();
            if (source == null)
            {
                return list;
            }

            foreach (BunFurColor color in source)
            {
                list.Add(new BunFurColor
                {
                    Color = Shift(color.Color, settings),
                    Percentage = color.Percentage,
                });
            }
            return list;
        }

        private static AvatarAnimation RecolorAnimation(CustomBun bun, AvatarAnimation source, bool worldSprite)
        {
            if (source == null)
            {
                return new AvatarAnimation();
            }

            AvatarAnimation anim = new AvatarAnimation
            {
                fps = source.fps,
                loop = source.loop,
            };

            foreach (Sprite frame in source.Frames)
            {
                Sprite recolored = worldSprite ? RecolorSprite(bun, frame) : RecolorIcon(bun, frame);
                if (recolored != null)
                {
                    anim.Frames.Add(recolored);
                }
            }

            return anim;
        }

        private static void InvalidateLookupCache(BunConfig config)
        {
            try
            {
                System.Reflection.FieldInfo field = AccessTools.Field(typeof(BunConfig), "_byType");
                field?.SetValue(config, null);
            }
            catch (Exception e)
            {
                LogUtil.Warn("[CustomContent] 无法清空 BunConfig 缓存: " + e.Message);
            }
        }

        // ------------------------------------------------------------- 改色

        /// <summary>无条件的色相旋转（用于 BunData 里的毛色数据）。</summary>
        internal static Color Shift(Color color, RecolorSettings settings)
        {
            if (color.a <= 0.001f || settings == null || settings.IsIdentity)
            {
                return color;
            }

            Color.RGBToHSV(color, out float h, out float s, out float v);
            return ShiftHsv(h, s, v, color.a, settings);
        }

        private static Color ShiftHsv(float h, float s, float v, float a, RecolorSettings settings)
        {
            h = Mathf.Repeat(h + settings.HueShift / 360f, 1f);
            s = Mathf.Clamp01(Mathf.Max(s * settings.Saturation, settings.SaturationFloor));
            v = Mathf.Clamp01(v * settings.Brightness);

            Color result = Color.HSVToRGB(h, s, v);
            result.a = a;
            return result;
        }

        /// <summary>
        /// 判断这个像素是不是"毛"：色相要贴近 base 兔子的毛色（或斑点色），
        /// 这样兔子手里/身下的道具（茶杯、枕头等）不会被一起染色。
        /// </summary>
        private static bool IsFurPixel(float h, float s, float[] furHues, float tolerance)
        {
            if (s < 0.05f || furHues == null || furHues.Length == 0)
            {
                return false;
            }

            foreach (float furHue in furHues)
            {
                float delta = Mathf.Abs(h - furHue);
                if (delta > 0.5f)
                {
                    delta = 1f - delta;
                }

                if (delta <= tolerance)
                {
                    return true;
                }
            }
            return false;
        }

        private static Sprite RecolorIcon(CustomBun bun, Sprite source)
        {
            if (source == null)
            {
                return null;
            }

            if (bun.IconCache.TryGetValue(source, out Sprite cached))
            {
                return cached;
            }

            Sprite result = RecolorSprite(bun, source);
            bun.IconCache[source] = result;
            return result;
        }

        internal static Sprite RecolorSprite(CustomBun bun, Sprite source)
        {
            if (source == null)
            {
                return null;
            }

            if (bun.SpriteCache.TryGetValue(source, out Sprite cached))
            {
                return cached;
            }

            Texture2D texture = RecolorTexture(bun, source.texture);
            if (texture == null)
            {
                return source;
            }

            Sprite sprite = Sprite.Create(
                texture,
                source.rect,
                new Vector2(source.pivot.x / source.rect.width, source.pivot.y / source.rect.height),
                source.pixelsPerUnit,
                0,
                SpriteMeshType.FullRect,
                source.border,
                false);

            sprite.name = source.name;
            bun.SpriteCache[source] = sprite;
            return sprite;
        }

        private static Texture2D RecolorTexture(CustomBun bun, Texture2D source)
        {
            if (source == null || bun.Settings == null || bun.Settings.IsIdentity)
            {
                return source;
            }

            if (bun.TextureCache.TryGetValue(source, out Texture2D cached))
            {
                return cached;
            }

            Color32[] pixels = ReadPixels(source);
            if (pixels == null)
            {
                return source;
            }

            Color32[] output = new Color32[pixels.Length];
            int opaque = 0;
            int matched = 0;

            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 pixel = pixels[i];
                if (pixel.a <= 2)
                {
                    output[i] = pixel;
                    continue;
                }

                Color color = pixel;
                Color.RGBToHSV(color, out float h, out float s, out float v);
                if (s < 0.05f)
                {
                    output[i] = pixel;
                    continue;
                }

                // 深色又高饱和 = 描边：保留原色，避免棕红描边被染成蓝绿
                if (bun.Settings.KeepOutline && v < 0.70f && s > 0.30f)
                {
                    output[i] = pixel;
                    continue;
                }

                opaque++;
                if (bun.Settings.FurOnly && !IsFurPixel(h, s, bun.FurHues, bun.Settings.HueTolerance))
                {
                    output[i] = pixel;
                    continue;
                }

                matched++;
                output[i] = ShiftHsv(h, s, v, color.a, bun.Settings);
            }

            // 毛色基准完全对不上（比如 base 兔子的 FurColor 和贴图不一致）时，退回整图染色
            bool fallback = bun.Settings.FurOnly && opaque > 0 && matched * 400 < opaque;
            if (fallback)
            {
                LogUtil.Warn($"[CustomContent] {bun.Name} 的贴图与毛色基准差异过大（命中 {matched}/{opaque}），该贴图改用整图染色。");
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 pixel = pixels[i];
                    if (pixel.a <= 2)
                    {
                        continue;
                    }

                    Color color = pixel;
                    Color.RGBToHSV(color, out float h, out float s, out float v);
                    if (s < 0.05f)
                    {
                        continue;
                    }
                    output[i] = ShiftHsv(h, s, v, color.a, bun.Settings);
                }
            }

            Texture2D texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
            {
                name = source.name + "_custom",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = source.filterMode,
            };
            texture.SetPixels32(output);
            texture.Apply(false, false);

            bun.TextureCache[source] = texture;
            return texture;
        }

        internal static Color32[] ReadPixels(Texture2D source)
        {
            try
            {
                return source.GetPixels32();
            }
            catch (Exception)
            {
                // 不可读贴图：先 Blit 到 RenderTexture 再读回
            }

            RenderTexture temporary = null;
            Texture2D readable = null;
            try
            {
                temporary = RenderTexture.GetTemporary(source.width, source.height, 0,
                    RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                Graphics.Blit(source, temporary);

                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = temporary;
                readable = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0);
                readable.Apply();
                RenderTexture.active = previous;

                return readable.GetPixels32();
            }
            catch (Exception e)
            {
                LogUtil.Warn("[CustomContent] 读取贴图失败: " + e.Message);
                return null;
            }
            finally
            {
                if (temporary != null)
                {
                    RenderTexture.ReleaseTemporary(temporary);
                }
                if (readable != null)
                {
                    Object.Destroy(readable);
                }
            }
        }

        // ------------------------------------------------------------- 贴图重定向

        /// <summary>命中 "Sprites/Buns/{自定义id}/..." 或跑步小游戏的 RunGame 路径时改为加载 base 兔子的资源。</summary>
        internal static bool TryRedirect(string path, out CustomBun bun, out string basePath)
        {
            bun = null;
            basePath = null;
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            string prefix;
            if (path.StartsWith("Sprites/Buns/", StringComparison.Ordinal))
            {
                prefix = "Sprites/Buns/";
            }
            else if (path.StartsWith("Sprites/MiniGames/RunGame/", StringComparison.Ordinal))
            {
                prefix = "Sprites/MiniGames/RunGame/";
            }
            else
            {
                return false;
            }

            int start = prefix.Length;
            int slash = path.IndexOf('/', start);
            if (slash < 0)
            {
                return false;
            }

            string idText = path.Substring(start, slash - start);
            if (!int.TryParse(idText, out int id))
            {
                return false;
            }

            foreach (CustomBun candidate in Buns)
            {
                if (candidate.Id != id)
                {
                    continue;
                }

                bun = candidate;
                basePath = prefix + candidate.BaseType + path.Substring(slash);
                return true;
            }

            return false;
        }

        internal static List<Sprite> RecolorSprites(CustomBun bun, List<Sprite> sprites)
        {
            if (sprites == null || bun == null)
            {
                return sprites;
            }

            List<Sprite> result = new List<Sprite>(sprites.Count);
            foreach (Sprite sprite in sprites)
            {
                result.Add(RecolorSprite(bun, sprite) ?? sprite);
            }
            return result;
        }

        // ------------------------------------------------------------- 图鉴 / 名字

        /// <summary>
        /// 图鉴详情页是按 BunName 播放动画的（BunBookInfoComponent.BunAvatarAnimationComponent
        /// .PlayAnimation(bunData.BunName)），自定义兔子没有预烘焙的动画，这里按需补一个。
        /// </summary>
        public static bool TryEnsureBookAnimation(Source.Components.AnimationComponent component, string animationName)
        {
            if (component == null || string.IsNullOrEmpty(animationName))
            {
                return false;
            }

            CustomBun bun = FindByName(animationName);
            if (bun == null || component.HasAnimation(animationName))
            {
                return false;
            }

            AvatarAnimation avatar = bun.Data != null ? bun.Data.avatarSpecialAnimation : null;
            if (avatar == null || avatar.Frames.Count == 0)
            {
                return false;
            }

            component.LoadAnimation(new Source.Components.Animation
            {
                Name = animationName,
                FrameRate = Mathf.Max(1, avatar.fps),
                LoopMode = Source.Components.AnimationLoopMode.Infinite,
                Sprites = new List<Sprite>(avatar.Frames),
            });

            LogUtil.Info($"[CustomContent] 已为图鉴补上 {bun.Name} 的专属动画（{avatar.Frames.Count} 帧）。");
            return true;
        }

        /// <summary>
        /// 名字查询：不管本地化表有没有加载/被重建，BUN_XXX 这类 key 都直接给回正确文字。
        /// 有些界面用 `bunType.ToString()` 拼 key（自定义兔子会变成 BUN_1000），所以 ID 也要认。
        /// </summary>
        public static bool TryGetNameText(string key, out string text)
        {
            text = null;
            if (string.IsNullOrEmpty(key) || !key.StartsWith("BUN_", StringComparison.Ordinal))
            {
                return false;
            }

            string token = key.Substring(4);

            if (Renames.TryGetValue(token, out string renamed))
            {
                text = renamed;
                return true;
            }

            foreach (CustomBun bun in Buns)
            {
                if (string.Equals(bun.Name, token, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(bun.Id.ToString(), token, StringComparison.Ordinal))
                {
                    text = bun.Name;
                    return true;
                }
            }
            return false;
        }

        private static CustomBun FindByName(string name)
        {
            foreach (CustomBun bun in Buns)
            {
                if (string.Equals(bun.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return bun;
                }
            }
            return null;
        }

        // ------------------------------------------------------------- 本地化

        internal static void InjectLocalization()
        {
            try
            {
                System.Reflection.FieldInfo field = AccessTools.Field(typeof(Localization), "_table");
                Dictionary<string, Dictionary<string, string>> table =
                    field?.GetValue(null) as Dictionary<string, Dictionary<string, string>>;
                if (table == null)
                {
                    return;
                }

                foreach (CustomBun bun in Buns)
                {
                    string nameKey = "BUN_" + bun.Name.ToUpperInvariant();
                    foreach (Dictionary<string, string> language in table.Values)
                    {
                        language[nameKey] = bun.Name;
                        language["BUN_" + bun.Id] = bun.Name;
                    }
                }

                foreach (KeyValuePair<string, string> rename in Renames)
                {
                    string key = "BUN_" + rename.Key.ToUpperInvariant();
                    foreach (Dictionary<string, string> language in table.Values)
                    {
                        language[key] = rename.Value;
                    }
                }
            }
            catch (Exception e)
            {
                LogUtil.Warn("[CustomContent] 注入本地化文本失败: " + e.Message);
            }
        }

        // ------------------------------------------------------------- 调试

        public static void ForceVisitAll()
        {
            GameState state = Globals.GameState;
            if (state == null)
            {
                LogUtil.Warn("[CustomContent] 还没进入游戏，无法召唤兔子。");
                return;
            }

            foreach (CustomBun bun in Buns)
            {
                BunState bunState = BunUtilities.FindBunState(bun.Type);
                if (bunState == null)
                {
                    LogUtil.Warn($"[CustomContent] 存档里没有 {bun.Name} 的 BunState。");
                    continue;
                }

                if (bunState.IsSpawned)
                {
                    LogUtil.Info($"[CustomContent] {bun.Name} 已经在岛上了。");
                    continue;
                }

                bool placed = BunUtilities.TryPlaceBun(GameController.World, bunState);
                LogUtil.Info($"[CustomContent] 召唤 {bun.Name}: {(placed ? "成功" : "没有空位")}");
            }
        }

        /// <summary>把原版兔子的头像/身体帧导出成 png，方便挑 base 和调色相。</summary>
        public static void DumpBaseBuns(BunConfig config)
        {
            try
            {
                string dir = System.IO.Path.Combine(CustomItemsPlugin.ModDirectory, "dump");
                System.IO.Directory.CreateDirectory(dir);

                foreach (BunData bun in config.AllBuns)
                {
                    if (bun == null)
                    {
                        continue;
                    }

                    DumpSprite(bun.avatarBody != null && bun.avatarBody.Frames.Count > 0 ? bun.avatarBody.Frames[0] : null,
                        System.IO.Path.Combine(dir, bun.BunName + "_body.png"));
                    DumpSprite(bun.avatarHead != null && bun.avatarHead.Frames.Count > 0 ? bun.avatarHead.Frames[0] : null,
                        System.IO.Path.Combine(dir, bun.BunName + "_head.png"));

                    if (bun.avatarSpecialAnimation != null)
                    {
                        for (int i = 0; i < bun.avatarSpecialAnimation.Frames.Count && i < 3; i++)
                        {
                            DumpSprite(bun.avatarSpecialAnimation.Frames[i],
                                System.IO.Path.Combine(dir, bun.BunName + "_special" + i + ".png"));
                        }
                    }
                }

                LogUtil.Info("[CustomContent] 原版兔子贴图已导出到 " + dir);
            }
            catch (Exception e)
            {
                LogUtil.Error("[CustomContent] 导出兔子贴图失败: " + e.Message);
            }
        }

        private static void DumpSprite(Sprite sprite, string path)
        {
            if (sprite == null || sprite.texture == null)
            {
                return;
            }

            Color32[] pixels = ReadPixels(sprite.texture);
            if (pixels == null)
            {
                return;
            }

            int textureWidth = sprite.texture.width;
            int width = Mathf.RoundToInt(sprite.rect.width);
            int height = Mathf.RoundToInt(sprite.rect.height);
            int x0 = Mathf.RoundToInt(sprite.rect.x);
            int y0 = Mathf.RoundToInt(sprite.rect.y);

            Color32[] output = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int sx = Mathf.Clamp(x0 + x, 0, sprite.texture.width - 1);
                    int sy = Mathf.Clamp(y0 + y, 0, sprite.texture.height - 1);
                    output[y * width + x] = pixels[sy * textureWidth + sx];
                }
            }

            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels32(output);
            texture.Apply();
            System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.Destroy(texture);
        }

        /// <summary>读档后确认自定义兔子的存档状态还在（没被 RepairBunStates 丢掉）。</summary>
        public static void LogBunSaveStates()
        {
            if (Globals.GameState == null)
            {
                return;
            }

            foreach (CustomBun bun in Buns)
            {
                BunState state = BunUtilities.FindBunState(bun.Type);
                LogUtil.Info($"[CustomContent] 存档状态 {bun.Name}: " +
                             (state == null
                                 ? "缺失"
                                 : $"存在 seen={state.IsSeen} spawned={state.IsSpawned} visits={state.Visits} friendship={state.FriendshipPoints}"));
            }
        }

        /// <summary>调试：直接开一局小兔快跑（用第一只自定义兔子）。</summary>
        public static void StartBunRun()
        {
            if (Buns.Count == 0)
            {
                LogUtil.Warn("[CustomContent] 没有自定义兔子，无法开始小兔快跑。");
                return;
            }

            CustomBun bun = Buns[0];
            if (Globals.GameState == null)
            {
                LogUtil.Warn("[CustomContent] 还没进入游戏。");
                return;
            }

            GameController.World.Send(new StartMinigameTrigger
            {
                MiniGameType = MiniGameType.BunRun,
                BunType = bun.Type,
            });

            LogUtil.Info($"[CustomContent] 请求开始小兔快跑：{bun.Name}（需要它已经在岛上，F9 可召唤）");
        }

        private static void RunSelfTest()
        {
            try
            {
                List<string> names = new List<string>();
                if (BunConfig.Instance != null && BunConfig.Instance.AllBuns != null)
                {
                    foreach (BunData data in BunConfig.Instance.AllBuns)
                    {
                        names.Add(data.BunName + "=" + Localization.LocalizedBunName(data.BunName));
                    }
                }
                LogUtil.Info("[CustomContent][兔子名对照] " + string.Join(", ", names.ToArray()));
            }
            catch (Exception e)
            {
                LogUtil.Warn("[CustomContent] 输出兔子名对照失败: " + e.Message);
            }

            foreach (CustomBun bun in Buns)
            {
                try
                {
                    int headFrames = bun.Data.avatarHead.Frames.Count;
                    int bodyFrames = bun.Data.avatarBody.Frames.Count;
                    int specialFrames = bun.Data.avatarSpecialAnimation.Frames.Count;
                    BunData lookedUp = BunConfig.Instance.GetBunDataByType(bun.Type);

                    string worldTest = "n/a";
                    if (AssetController.Assets != null && AssetController.Assets.BunAnimationConfig != null)
                    {
                        int tries = 0;
                        foreach (BunAnimation animation in AssetController.Assets.BunAnimationConfig.SpriteAnimations)
                        {
                            if (tries++ >= 15 || int.TryParse(animation.AnimationName, out _))
                            {
                                continue;
                            }

                            Source.Components.Animation resolved = BunUtilities.GetSpecificAnimation(bun.Type, animation.AnimationName);
                            if (resolved != null && resolved.Sprites != null && resolved.Sprites.Count > 0)
                            {
                                worldTest = animation.AnimationName + ":" + resolved.Sprites.Count + " 帧";
                                break;
                            }
                        }
                    }

                    LogUtil.Info($"[CustomContent][兔子自检] {bun.Name}#{bun.Id} lookup={(lookedUp != null)} " +
                                 $"head={headFrames} body={bodyFrames} special={specialFrames} world={worldTest}");

                    string nameText = Localization.Text("BUN_" + bun.Name.ToUpperInvariant());
                    string idText = Localization.Text("BUN_" + bun.Id);
                    LogUtil.Info($"[CustomContent][兔子自检] 名字显示: '{nameText}' / 数字 key: '{idText}'");

                    GameObject probe = new GameObject("CustomBunAnimationProbe");
                    try
                    {
                        Source.Components.AnimationComponent animator =
                            probe.AddComponent<Source.Components.AnimationComponent>();
                        bool injected = TryEnsureBookAnimation(animator, bun.Name);
                        LogUtil.Info($"[CustomContent][兔子自检] 图鉴动画注入={injected} 现有={animator.HasAnimation(bun.Name)}");
                    }
                    finally
                    {
                        Object.Destroy(probe);
                    }
                }
                catch (Exception e)
                {
                    LogUtil.Error($"[CustomContent][兔子自检] {bun.Name} 失败: {e}");
                }
            }
        }
    }
}

