using System;
using System.Collections.Generic;
using System.IO;
using Source;
using Source.Components;
using Source.Config;
using Source.Controllers;
using Source.Systems;
using Source.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UsagiShima.CustomItems
{
    internal sealed class CustomItem
    {
        public int Id;
        public string Name;
        public int ShopQuantity = 1;
        public GameObject Template;
        public Sprite Sprite;
        public ConstructData Data;
        public AudioClip Sfx;
        public float SfxVolume = 1f;
    }

    /// <summary>
    /// 把 manifest.json 里的物品注册进 ConstructConfig。
    /// 支持：单图 / 图集单元格 / 图集矩形，以及每件物品的自定义音效。
    /// </summary>
    internal static class ContentRegistrar
    {
        internal static readonly List<CustomItem> Items = new List<CustomItem>();

        /// <summary>不参与小兔快跑障碍物的物品（栅栏、地砖这类平的东西）。</summary>
        private static readonly HashSet<int> NoBunRunObstacle = new HashSet<int>();

        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();

        private static bool _registered;
        private static bool _registering;

        public static bool IsRegistered => _registered;

        /// <summary>给"添加物品"界面用：找一个还没被占用的新 ID。</summary>
        public static int NextItemId()
        {
            int max = 1099;
            ConstructConfig config = ConstructConfig.Instance;
            if (config != null && config.AllConstructs != null)
            {
                foreach (ConstructData data in config.AllConstructs)
                {
                    if (data != null)
                    {
                        max = Mathf.Max(max, (int)data.Id);
                    }
                }
            }
            return max + 1;
        }

        /// <summary>
        /// 运行期加一件物品（界面上点"添加"走这里）：注册进 ConstructConfig、写回 manifest、上架。
        /// </summary>
        public static bool TryAddRuntimeItem(ItemSpec spec, out string error)
        {
            error = null;

            ConstructConfig config = ConstructConfig.Instance;
            if (config == null)
            {
                error = "游戏还没加载完物品表，等一下再试";
                return false;
            }

            if (spec == null)
            {
                error = "参数为空";
                return false;
            }

            if (string.IsNullOrWhiteSpace(spec.name))
            {
                error = "名字不能为空";
                return false;
            }

            if (string.IsNullOrWhiteSpace(spec.baseItem) ||
                !Enum.TryParse(spec.baseItem.Trim(), true, out ConstructId baseId) ||
                baseId == ConstructId.None ||
                config.GetConstructByID(baseId) == null)
            {
                error = $"基础物品 '{spec.baseItem}' 不存在";
                return false;
            }

            string spritePath = Resolve(ManifestLoader.Directory, spec.sprite);
            if (string.IsNullOrWhiteSpace(spec.sprite) || spritePath == null || !File.Exists(spritePath))
            {
                error = "找不到贴图文件";
                return false;
            }

            if (string.IsNullOrWhiteSpace(spec.id))
            {
                spec.id = NextItemId().ToString();
            }

            if (!int.TryParse(spec.id, out int id) || id <= 0)
            {
                error = "ID 必须是正整数";
                return false;
            }

            int before = Items.Count;
            BuildOne(config, ManifestLoader.Current, spec);
            if (Items.Count == before)
            {
                error = "创建失败，具体原因看 BepInEx 日志";
                return false;
            }

            if (ManifestLoader.Current.items == null)
            {
                ManifestLoader.Current.items = new List<ItemSpec>();
            }
            ManifestLoader.Current.items.Add(spec);

            if (!ManifestLoader.Save(out string saveError))
            {
                error = "已加入游戏，但写回 manifest 失败：" + saveError;
                return true;
            }

            EnsureShopStock();
            return true;
        }

        public static void EnsureRegistered(ConstructConfig config)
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
                LogUtil.Error("[CustomContent] 注册自定义物品失败: " + e);
            }
            finally
            {
                _registering = false;
            }
        }

        private static void Register(ConstructConfig config)
        {
            ItemManifest manifest = ManifestLoader.Current;
            if (manifest.items == null || manifest.items.Count == 0)
            {
                LogUtil.Warn("[CustomContent] manifest 里没有物品。");
                return;
            }

            foreach (ItemSpec spec in manifest.items)
            {
                try
                {
                    BuildOne(config, manifest, spec);
                }
                catch (Exception e)
                {
                    LogUtil.Error($"[CustomContent] 物品 '{spec?.id}' 创建失败: {e}");
                }
            }

            LogUtil.Info($"[CustomContent] 已注册 {Items.Count} 件自定义物品: " +
                         string.Join(", ", Items.ConvertAll(i => i.Name + "#" + i.Id).ToArray()));

            EnsureShopStock();

            if (CustomItemsPlugin.SelfTest != null && CustomItemsPlugin.SelfTest.Value)
            {
                RunSelfTest();
            }
        }

        private static void BuildOne(ConstructConfig config, ItemManifest manifest, ItemSpec spec)
        {
            if (spec == null)
            {
                return;
            }

            if (!int.TryParse(spec.id, out int id) || id <= 0)
            {
                LogUtil.Error($"[CustomContent] 物品 id 非法: '{spec.id}'（必须是正整数）");
                return;
            }

            if (config.GetConstructByID((ConstructId)id) != null)
            {
                LogUtil.Error($"[CustomContent] id {id} 已被原版或其它 mod 占用，跳过 '{spec.name}'。");
                return;
            }

            if (id < 1000)
            {
                LogUtil.Warn($"[CustomContent] id {id} 小于 1000，未来游戏更新可能占用该编号，建议改用 1000+。");
            }

            if (string.IsNullOrWhiteSpace(spec.baseItem) ||
                !Enum.TryParse(spec.baseItem.Trim(), true, out ConstructId baseId) ||
                baseId == ConstructId.None)
            {
                LogUtil.Error($"[CustomContent] '{spec.name}' 的 baseItem '{spec.baseItem}' 不是有效的 ConstructId。");
                return;
            }

            ConstructData baseData = config.GetConstructByID(baseId);
            if (baseData == null || baseData.ConstructPrefab == null)
            {
                LogUtil.Error($"[CustomContent] 找不到原版物品 {baseId}（或它没有预制体）。");
                return;
            }

            Sprite baseSprite = FindBaseSprite(baseData);
            float worldWidth = baseSprite != null ? baseSprite.bounds.size.x : 1f;
            Vector2 basePivot = baseSprite != null
                ? new Vector2(baseSprite.pivot.x / baseSprite.rect.width, baseSprite.pivot.y / baseSprite.rect.height)
                : new Vector2(0.5f, 0.5f);
            if (spec.pivotY >= 0f)
            {
                // 立牌这类"高物件"要自己指定锚点，否则会以中心对齐、一半埋进地里
                basePivot = new Vector2(0.5f, Mathf.Clamp01(spec.pivotY));
            }

            if (!TryResolveSprite(manifest, spec, atlas: true, worldWidth: worldWidth, pivot: basePivot, out Sprite worldSprite))
            {
                LogUtil.Error($"[CustomContent] '{spec.name}' 解析世界贴图失败（sprite={spec.sprite}, atlas={spec.atlas}, cell={spec.cell}）");
                return;
            }

            Sprite iconSprite = worldSprite;
            if (TryResolveSprite(manifest, spec, atlas: false, worldWidth: 0f, pivot: new Vector2(0.5f, 0.5f), out Sprite customIcon) && customIcon != null)
            {
                iconSprite = customIcon;
            }

            float scale = spec.scale <= 0f ? 1f : spec.scale;
            GameObject template = BuildTemplate(baseData, worldSprite, id, scale, spec.spriteMode);
            if (template == null)
            {
                return;
            }

            AudioClip sfx = LoadSfx(spec);

            ConstructData data = new ConstructData
            {
                Id = (ConstructId)id,
                ItemName = string.IsNullOrWhiteSpace(spec.name) ? "Custom " + id : spec.name,
                Type = ParseType(spec.type, baseData.Type),
                Price = Mathf.Max(1, spec.price),
                CarrotType = string.Equals(spec.carrotType, "GoldCarrot", StringComparison.OrdinalIgnoreCase)
                    ? CarrotType.GoldCarrot
                    : CarrotType.Carrot,
                Icon = iconSprite,
                ConstructPrefab = template,
                IsOceanItem = baseData.IsOceanItem || spec.ocean,
                AllowInOcean = baseData.AllowInOcean || spec.ocean,
                AlwaysOceanBobble = baseData.AlwaysOceanBobble,
                IsLightItem = baseData.IsLightItem || spec.light,
            };

            config.AllConstructs.Add(data);
            Items.Add(new CustomItem
            {
                Id = id,
                Name = data.ItemName,
                ShopQuantity = Mathf.Max(1, spec.shopQuantity),
                Template = template,
                Sprite = worldSprite,
                Data = data,
                Sfx = sfx,
                SfxVolume = spec.sfxVolume,
            });

            if (!spec.bunRunObstacle)
            {
                NoBunRunObstacle.Add(id);
                LogUtil.Info($"[CustomContent] {data.ItemName}#{id} 不参与小兔快跑障碍物。");
            }

            LogUtil.Info($"[CustomContent] + {data.ItemName} (id={id}, base={baseId}, type={data.Type}, price={data.Price}" +
                         $"{(sfx != null ? ", sfx=OK" : "")}, scale={(spec.scale <= 0f ? 1f : spec.scale):0.00})");
        }

        private static AudioClip LoadSfx(ItemSpec spec)
        {
            if (string.IsNullOrWhiteSpace(spec.sfx))
            {
                return null;
            }

            string path = Resolve(ManifestLoader.Directory, spec.sfx);
            if (path == null || !File.Exists(path))
            {
                LogUtil.Warn($"[CustomContent] '{spec.name}' 找不到音效文件: {spec.sfx}");
                return null;
            }

            return AudioModule.Load(path);
        }

        // ---------------------------------------------------------------- 贴图

        private static bool TryResolveSprite(ItemManifest manifest, ItemSpec spec, bool atlas, float worldWidth, Vector2 pivot, out Sprite sprite)
        {
            sprite = null;

            // 1) 图集单元格 / 图集矩形
            string atlasName = atlas ? spec.atlas : (string.IsNullOrWhiteSpace(spec.atlas) ? null : spec.atlas);
            if (!string.IsNullOrWhiteSpace(atlasName))
            {
                AtlasSpec atlasSpec = FindAtlas(manifest, atlasName);
                if (atlasSpec == null)
                {
                    LogUtil.Error($"[CustomContent] '{spec.name}' 引用了不存在的图集 '{atlasName}'。");
                    return false;
                }

                string atlasPath = Resolve(ManifestLoader.Directory, atlasSpec.file);
                Texture2D texture = LoadTexture(atlasPath);
                if (texture == null)
                {
                    return false;
                }

                int cell = atlas ? spec.cell : (spec.iconCell >= 0 ? spec.iconCell : spec.cell);
                Rect rect;
                if (!TryGetAtlasRect(texture, atlasSpec, cell, atlas ? spec.spriteRect : spec.iconRect, out rect))
                {
                    LogUtil.Error($"[CustomContent] '{spec.name}' 的图集单元格 {cell} 超出范围。");
                    return false;
                }

                float ppu = atlas ? rect.width / Mathf.Max(0.01f, worldWidth) : 100f;
                sprite = MakeSprite(texture, rect, atlas ? pivot : new Vector2(0.5f, 0.5f), ppu, atlasSpec.name + "#" + cell);
                return sprite != null;
            }

            // 2) 单图 + 可选矩形
            string file = atlas ? spec.sprite : (string.IsNullOrWhiteSpace(spec.icon) ? null : spec.icon);
            if (string.IsNullOrWhiteSpace(file))
            {
                // 图标没单独配，调用方会复用世界贴图
                return !atlas;
            }

            string path = Resolve(ManifestLoader.Directory, file);
            Texture2D tex = LoadTexture(path);
            if (tex == null)
            {
                return false;
            }

            Rect full = new Rect(0f, 0f, tex.width, tex.height);
            string rectText = atlas ? spec.spriteRect : spec.iconRect;
            if (!string.IsNullOrWhiteSpace(rectText))
            {
                if (!TryParseRect(rectText, out full))
                {
                    LogUtil.Error($"[CustomContent] '{spec.name}' 的 rect '{rectText}' 格式应为 \"x,y,w,h\"。");
                    return false;
                }
            }

            float ppuFull = atlas ? full.width / Mathf.Max(0.01f, worldWidth) : 100f;
            sprite = MakeSprite(tex, full, atlas ? pivot : new Vector2(0.5f, 0.5f), ppuFull,
                Path.GetFileNameWithoutExtension(file));
            return sprite != null;
        }

        private static AtlasSpec FindAtlas(ItemManifest manifest, string name)
        {
            if (manifest.atlases == null)
            {
                return null;
            }

            foreach (AtlasSpec atlas in manifest.atlases)
            {
                if (atlas != null && string.Equals(atlas.name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return atlas;
                }
            }
            return null;
        }

        private static bool TryGetAtlasRect(Texture2D texture, AtlasSpec atlas, int cell, string explicitRect, out Rect rect)
        {
            if (!string.IsNullOrWhiteSpace(explicitRect) && TryParseRect(explicitRect, out rect))
            {
                return true;
            }

            int columns = Mathf.Max(1, atlas.columns);
            int rows = Mathf.Max(1, atlas.rows);
            if (cell < 0 || cell >= columns * rows)
            {
                rect = default;
                return false;
            }

            int column = cell % columns;
            int row = cell / columns;
            float x = atlas.margin + column * (atlas.cellWidth + atlas.spacing);
            float top = atlas.margin + row * (atlas.cellHeight + atlas.spacing);
            float y = texture.height - top - atlas.cellHeight;

            rect = new Rect(x, y, atlas.cellWidth, atlas.cellHeight);
            return true;
        }

        private static bool TryParseRect(string text, out Rect rect)
        {
            rect = default;
            string[] parts = text.Split(',');
            if (parts.Length != 4)
            {
                return false;
            }

            if (!float.TryParse(parts[0], out float x) || !float.TryParse(parts[1], out float y) ||
                !float.TryParse(parts[2], out float w) || !float.TryParse(parts[3], out float h))
            {
                return false;
            }

            rect = new Rect(x, y, w, h);
            return true;
        }

        private static Texture2D LoadTexture(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            if (Textures.TryGetValue(path, out Texture2D cached))
            {
                return cached;
            }

            if (!File.Exists(path))
            {
                LogUtil.Error("[CustomContent] 找不到贴图: " + path);
                return null;
            }

            byte[] bytes = File.ReadAllBytes(path);
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!texture.LoadImage(bytes))
            {
                LogUtil.Error("[CustomContent] 无法解码贴图: " + path);
                return null;
            }

            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.name = Path.GetFileNameWithoutExtension(path);
            Textures[path] = texture;
            return texture;
        }

        private static Sprite MakeSprite(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit, string name)
        {
            // 小兔快跑有硬性限制：精灵像素尺寸超过 465x310 的物件会被直接跳过
            if (rect.width > 465f || rect.height > 310f)
            {
                LogUtil.Warn($"[CustomContent] {name} 贴图 {rect.width:0}x{rect.height:0}px 超过小兔快跑上限（465x310），" +
                             "该物品不会出现在小兔快跑里；把 png 缩小到 280px 以内即可。");
            }

            try
            {
                Sprite sprite = Sprite.Create(texture, rect, pivot, Mathf.Max(1f, pixelsPerUnit), 0,
                    SpriteMeshType.FullRect, Vector4.zero, false);
                sprite.name = name;
                return sprite;
            }
            catch (Exception e)
            {
                LogUtil.Error($"[CustomContent] 创建 Sprite 失败（{name}, rect={rect}）: {e.Message}");
                return null;
            }
        }

        // ---------------------------------------------------------------- 预制体

        private static GameObject BuildTemplate(ConstructData baseData, Sprite sprite, int id, float scale, string spriteMode)
        {
            // 关键：先把原版预制体临时设为 inactive 再 Instantiate，
            // 克隆出来的模板就不会跑 Awake（EcsBridge 不会把它注册进 ECS 世界），
            // 否则它会变成"看不见但会撞"的幽灵障碍物，还会被各种遍历统计到。
            GameObject basePrefab = baseData.ConstructPrefab;
            bool wasActive = basePrefab.activeSelf;
            basePrefab.SetActive(false);
            GameObject template;
            try
            {
                template = Object.Instantiate(basePrefab);
            }
            finally
            {
                basePrefab.SetActive(wasActive);
            }

            template.name = $"[CustomItem {id}]";
            template.SetActive(false);
            Object.DontDestroyOnLoad(template);

            ConstructComponent component = template.GetComponent<ConstructComponent>();
            if (component == null)
            {
                LogUtil.Error($"[CustomContent] 原版物品 {baseData.Id} 的预制体没有 ConstructComponent。");
                Object.Destroy(template);
                return null;
            }

            component.ConstructId = (ConstructId)id;
            template.transform.localScale = Vector3.Scale(
                baseData.ConstructPrefab.transform.localScale,
                new Vector3(scale, scale, 1f));

            string mode = string.IsNullOrWhiteSpace(spriteMode) ? "main" : spriteMode.Trim().ToLowerInvariant();
            int replaced = 0;
            int mainParts = 0;
            List<string> spriteParts = new List<string>();

            foreach (ConstructPartComponent part in template.GetComponentsInChildren<ConstructPartComponent>(true))
            {
                if (part == null || part.SpriteComponent == null || part.SpriteComponent.spriteRenderer == null)
                {
                    continue;
                }

                bool isMain = part.type == ConstructPartComponent.ConstructPartType.MainSprite;
                if (isMain)
                {
                    mainParts++;
                }

                if (part.SpriteComponent.spriteRenderer.sprite != null)
                {
                    spriteParts.Add(part.type.ToString());
                }

                if (mode == "none")
                {
                    continue;
                }

                if (mode == "all" || isMain)
                {
                    part.SpriteComponent.spriteRenderer.sprite = sprite;
                    replaced++;
                }
            }

            if (mode != "none" && replaced == 0)
            {
                foreach (SpriteRenderer renderer in template.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    renderer.sprite = sprite;
                    replaced++;
                }
                LogUtil.Warn($"[CustomContent] {baseData.Id} 没有 MainSprite 部件，已替换全部 {replaced} 个 SpriteRenderer。");
            }

            if (mainParts > 1)
            {
                LogUtil.Warn($"[CustomContent] {baseData.Id} 有 {mainParts} 个 MainSprite 部件，它们会共用同一张贴图。");
            }

            return template;
        }

        private static Sprite FindBaseSprite(ConstructData baseData)
        {
            Sprite fallback = null;
            foreach (ConstructPartComponent part in baseData.ConstructPrefab.GetComponentsInChildren<ConstructPartComponent>(true))
            {
                if (part == null || part.SpriteComponent == null || part.SpriteComponent.spriteRenderer == null)
                {
                    continue;
                }

                Sprite sprite = part.SpriteComponent.spriteRenderer.sprite;
                if (sprite == null)
                {
                    continue;
                }

                if (part.type == ConstructPartComponent.ConstructPartType.MainSprite)
                {
                    return sprite;
                }

                if (fallback == null)
                {
                    fallback = sprite;
                }
            }
            return fallback;
        }

        // ---------------------------------------------------------------- 商店 / 调试

        public static void EnsureShopStock()
        {
            GameState state = Globals.GameState;
            if (state == null || state.ShopItems == null || Items.Count == 0)
            {
                return;
            }

            foreach (CustomItem item in Items)
            {
                Item existing = state.ShopItems.Find(i => i != null && i.ConstructId == (ConstructId)item.Id);
                if (existing != null)
                {
                    // 卖光了（Quantity 0）会一直显示"售罄"买不了，读档时补回库存
                    if (existing.Quantity <= 0)
                    {
                        existing.Quantity = Mathf.Max(1, item.ShopQuantity);
                        LogUtil.Info($"[CustomContent] 补货: {item.Name} x{existing.Quantity}");
                    }
                    continue;
                }

                state.ShopItems.Add(new Item
                {
                    ConstructId = (ConstructId)item.Id,
                    Quantity = Mathf.Max(1, item.ShopQuantity),
                    ItemListType = ItemListType.Shop,
                });
                LogUtil.Info($"[CustomContent] 已上架: {item.Name}");
            }
        }

        public static void GrantAllToInventory()
        {
            GameState state = Globals.GameState;
            if (state == null || state.InventoryItems == null)
            {
                LogUtil.Warn("[CustomContent] 还没进入游戏，无法发物品。");
                return;
            }

            foreach (CustomItem item in Items)
            {
                ItemUtilities.IncreaseItemQuantity(state.InventoryItems, (ConstructId)item.Id, 1, ItemListType.Inventory);
            }

            LogUtil.Info($"[CustomContent] 已把 {Items.Count} 件自定义物品放进背包（F8）。");
        }

        /// <summary>小兔快跑收集障碍物时调用：命中"平的东西"就整棵子树都不算障碍。</summary>
        public static bool IsBunRunExcluded(Transform transform)
        {
            if (transform == null)
            {
                return false;
            }

            return IsBunRunExcluded(transform.GetComponentInParent<ConstructComponent>());
        }

        public static bool IsBunRunExcluded(ConstructComponent component)
        {
            return component != null && NoBunRunObstacle.Count > 0 &&
                   NoBunRunObstacle.Contains((int)component.ConstructId);
        }

        /// <summary>调试：在镜头附近把每件自定义物品各摆一个，方便快速看效果 / 测小兔快跑。</summary>
        public static void PlaceSamplesNearCamera()
        {
            // 优先用鼠标指向的位置（InputController 每帧算好的世界坐标），最直观；
            // 没有鼠标数据时再退回相机中心。
            Vector3 center = Vector3.zero;
            bool hasCenter = false;
            if (Globals.PlayerInput != null)
            {
                center = Globals.PlayerInput.PointerWorldPos;
                center.z = 0f;
                hasCenter = true;
            }

            if (!hasCenter)
            {
                Camera camera = AssetController.Assets != null ? AssetController.Assets.WorldCamera : null;
                if (camera != null)
                {
                    center = camera.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, -camera.transform.position.z));
                    center.z = 0f;
                }
            }

            int index = 0;
            foreach (CustomItem item in Items)
            {
                Vector3 position = center + new Vector3(
                    (index % 5) * 1.6f - 3.2f,
                    -(index / 5) * 1.6f + 0.8f,
                    0f);
                GameObject spawned = ConstructUtilities.SpawnConstruct((ConstructId)item.Id, position);
                if (spawned != null)
                {
                    index++;
                }
            }

            LogUtil.Info($"[CustomContent] 已在镜头附近放置 {index} 件示例物品（F11），中心={center}。");
        }

        /// <summary>把岛上所有自定义物品收回背包（不丢东西，只是从地上收起来）。</summary>
        public static void RecallPlacedItems()
        {
            GameState state = Globals.GameState;
            if (state == null || GameController.World == null)
            {
                LogUtil.Warn("[CustomContent] 还没进入游戏。");
                return;
            }

            List<ConstructComponent> placed = new List<ConstructComponent>();
            foreach (ConstructComponent component in GameController.World.Query<ConstructComponent>().Build())
            {
                if (component != null && component.gameObject.activeInHierarchy && (int)component.ConstructId >= 1000)
                {
                    placed.Add(component);
                }
            }

            foreach (ConstructComponent component in placed)
            {
                int id = (int)component.ConstructId;
                ItemUtilities.IncreaseItemQuantity(state.InventoryItems, (ConstructId)id, 1, ItemListType.Inventory);
                ConstructPutAwaySystem.PutAwayConstruct(component);
            }

            LogUtil.Info($"[CustomContent] 已把 {placed.Count} 件自定义物品收回背包（F12）。");
        }

        /// <summary>
        /// 读档后清理存档里"查不到数据"的条目。
        /// 典型场景：以前加过的物品被删了，存档的商店/背包里还留着它的 ID，
        /// 商店刷新时 ConstructData 会是 null → 整个货架都买不了。
        /// </summary>
        public static void SanitizeSaveState()
        {
            GameState state = Globals.GameState;
            ConstructConfig config = ConstructConfig.Instance;
            if (state == null || config == null)
            {
                return;
            }

            int shopRemoved = state.ShopItems != null
                ? state.ShopItems.RemoveAll(i => i == null || config.GetConstructByID(i.ConstructId) == null)
                : 0;
            int inventoryRemoved = state.InventoryItems != null
                ? state.InventoryItems.RemoveAll(i => i == null || config.GetConstructByID(i.ConstructId) == null)
                : 0;

            if (shopRemoved > 0 || inventoryRemoved > 0)
            {
                LogUtil.Warn($"[CustomContent] 存档里有 {shopRemoved} 个失效的商店条目、{inventoryRemoved} 个失效的背包条目，已清理（否则商店会买不了）。");
            }
        }

        /// <summary>调整"当前选中（或鼠标下）的物品"的大小（[ 缩小 / ] 放大 / \ 还原），原版物品也支持。</summary>
        public static void ResizeSelected(float delta, bool reset = false)
        {
            ConstructComponent selected = Globals.SelectedConstruct;
            if (selected == null && Globals.PlayerInput != null)
            {
                // 鼠标附近 0.5 个世界单位内找一件物品，不用点得很准
                Collider2D[] hits = Physics2D.OverlapCircleAll(Globals.PlayerInput.PointerWorldPos, 0.5f);
                foreach (Collider2D hit in hits)
                {
                    ConstructComponent candidate = hit != null ? hit.GetComponentInParent<ConstructComponent>() : null;
                    if (candidate != null && !IsHat(candidate))
                    {
                        selected = candidate;
                        break;
                    }
                }
            }

            if (selected == null)
            {
                LogUtil.Warn("[CustomContent] 没找到要调整的物品：把鼠标移到岛上物品上，再按 [ / ]。");
                return;
            }

            if (IsHat(selected))
            {
                LogUtil.Warn("[CustomContent] 帽子不参与缩放（会跟兔子头部对不上）。");
                return;
            }

            Vector3 scale = selected.transform.localScale;
            float sign = Mathf.Sign(scale.x) == 0f ? 1f : Mathf.Sign(scale.x);
            float magnitude = reset ? 1f : Mathf.Clamp(Mathf.Abs(scale.x) + delta, 0.3f, 4f);

            selected.transform.localScale = new Vector3(sign * magnitude, magnitude, scale.z);
            if (selected.ConstructState != null)
            {
                selected.ConstructState.FlipState = selected.transform.localScale;
            }

            GameController.World.Send(new SaveLoadComponent { SaveLoadType = SaveLoadType.SaveGame });
            LogUtil.Info($"[CustomContent] 物品大小 = {magnitude:0.00}（[ 缩小 / ] 放大 / \\ 还原）");
        }

        /// <summary>把面板里填的缩放应用到当前选中的物品（原版物品也支持）。</summary>
        public static void ApplyScaleToSelected(float scale)
        {
            ConstructComponent selected = Globals.SelectedConstruct;
            if (selected == null || IsHat(selected))
            {
                LogUtil.Warn("[CustomContent] 没有选中可缩放的物品（帽子不支持）。");
                return;
            }

            scale = Mathf.Clamp(scale, 0.3f, 4f);
            float current = selected.transform.localScale.x;
            float sign = Mathf.Sign(current) == 0f ? 1f : Mathf.Sign(current);
            selected.transform.localScale = new Vector3(sign * scale, scale, selected.transform.localScale.z);
            if (selected.ConstructState != null)
            {
                selected.ConstructState.FlipState = selected.transform.localScale;
            }

            GameController.World.Send(new SaveLoadComponent { SaveLoadType = SaveLoadType.SaveGame });
            LogUtil.Info($"[CustomContent] 已把选中物品缩放到 {scale:0.00}。");
        }

        private static bool IsHat(ConstructComponent component)
        {
            return component != null && component.GetComponent<HatComponent>() != null;
        }

        public static bool TryGetSfx(ConstructId id, out AudioClip clip, out float volume)
        {
            foreach (CustomItem item in Items)
            {
                if (item.Id == (int)id)
                {
                    clip = item.Sfx;
                    volume = item.SfxVolume;
                    return clip != null;
                }
            }

            clip = null;
            volume = 1f;
            return false;
        }

        public static void RunSpawnProbe()
        {
            int index = 0;
            foreach (CustomItem item in Items)
            {
                try
                {
                    Vector3 pos = new Vector3(index * 2f, 0f, 0f);
                    GameObject spawned = ConstructUtilities.SpawnConstruct((ConstructId)item.Id, pos);
                    if (spawned == null)
                    {
                        LogUtil.Error($"[CustomContent][生成探针] {item.Name}#{item.Id} 生成失败（返回 null）。");
                        continue;
                    }

                    ConstructComponent component = spawned.GetComponent<ConstructComponent>();
                    SpriteRenderer mainRenderer = FindMainRenderer(spawned);

                    LogUtil.Info($"[CustomContent][生成探针] {item.Name}#{item.Id} active={spawned.activeSelf} " +
                                 $"constructData={(component != null && component.ConstructData != null)} " +
                                 $"sprite={(mainRenderer != null && mainRenderer.sprite == item.Sprite)} " +
                                 $"sfx={(item.Sfx != null)}");

                    Object.Destroy(spawned);
                }
                catch (Exception e)
                {
                    LogUtil.Error($"[CustomContent][生成探针] {item.Name} 异常: {e}");
                }

                index++;
            }
        }

        private static SpriteRenderer FindMainRenderer(GameObject root)
        {
            foreach (ConstructPartComponent part in root.GetComponentsInChildren<ConstructPartComponent>(true))
            {
                if (part != null && part.type == ConstructPartComponent.ConstructPartType.MainSprite &&
                    part.SpriteComponent != null && part.SpriteComponent.spriteRenderer != null)
                {
                    return part.SpriteComponent.spriteRenderer;
                }
            }
            return null;
        }

        private static void RunSelfTest()
        {
            foreach (CustomItem item in Items)
            {
                try
                {
                    GameObject clone = Object.Instantiate(item.Template);
                    ConstructComponent component = clone.GetComponent<ConstructComponent>();
                    SpriteRenderer mainRenderer = FindMainRenderer(clone);

                    bool idOk = component != null && (int)component.ConstructId == item.Id;
                    bool spriteOk = mainRenderer != null && mainRenderer.sprite == item.Sprite;
                    bool iconOk = item.Data != null && item.Data.Icon != null;

                    LogUtil.Info($"[CustomContent][自检] {item.Name}#{item.Id} prefab=OK id={idOk} sprite={spriteOk} icon={iconOk}");
                    Object.Destroy(clone);
                }
                catch (Exception e)
                {
                    LogUtil.Error($"[CustomContent][自检] {item.Name} 实例化失败: {e}");
                }
            }
        }

        private static ConstructType ParseType(string raw, ConstructType fallback)
        {
            if (!string.IsNullOrWhiteSpace(raw) &&
                Enum.TryParse(raw.Trim(), true, out ConstructType parsed))
            {
                return parsed;
            }
            return fallback;
        }

        private static string Resolve(string baseDir, string relative)
        {
            if (string.IsNullOrWhiteSpace(relative))
            {
                return null;
            }
            return Path.IsPathRooted(relative) ? relative : Path.GetFullPath(Path.Combine(baseDir, relative));
        }
    }
}




