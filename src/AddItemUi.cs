using System;
using System.Collections.Generic;
using System.IO;
using Source;
using Source.Components;
using Source.Config;
using Source.Controllers;
using Source.Utilities;
using UnityEngine;

namespace UsagiShima.CustomItems
{
    /// <summary>
    /// 游戏内"添加物品"面板（F7）：
    /// 左边浏览 inbox/ 和 art/ 里的 png，右边填名字/价格/基础物品，点一下就能加进游戏并存回 manifest。
    /// </summary>
    internal sealed class AddItemUi : MonoBehaviour
    {
        internal static bool Visible;
        internal static AddItemUi Instance;

        private static readonly string[] BaseChoices =
        {
            "Bush", "SmallBush", "CherryBlossomTree", "PineTree", "MapleTree",
            "WatermelonCushion", "StumpCushion", "StoneGardenLantern", "Campfire",
            "ParkBench", "WoodenFence", "KoiPond", "RedBall",
        };

        private readonly List<string> _files = new List<string>();
        private Vector2 _fileScroll;
        private Vector2 _rightScroll;
        private string _selected;
        private Texture2D _preview;
        private string _previewPath;
        private Font _font;

        private string _name = "";
        private string _price = "50";
        private string _baseItem = "Bush";
        private string _scale = "1.0";
        private bool _light;
        private string _status = "";

        private Rect _rect = new Rect(40f, 40f, 660f, 720f);
        private float _bodyHeight = 400f;

        private static string InboxDirectory => Path.Combine(CustomItemsPlugin.ModDirectory, "inbox");
        private static string ArtDirectory => Path.Combine(CustomItemsPlugin.ModDirectory, "art");

        private void Awake()
        {
            Instance = this;
            // IMGUI 默认字体没有中文字形，用系统字体
            _font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 15);
            if (_font == null)
            {
                _font = Font.CreateDynamicFontFromOSFont("SimHei", 15);
            }

            EnsureInbox();
            RefreshFiles();
        }

        private void EnsureInbox()
        {
            try
            {
                System.IO.Directory.CreateDirectory(InboxDirectory);
                string readme = Path.Combine(InboxDirectory, "把素材放这里.txt");
                if (!File.Exists(readme))
                {
                    File.WriteAllText(readme,
                        "把要加进游戏的 png 丢到这个文件夹，游戏里按 F7 打开\"添加物品\"面板即可选择。\r\n" +
                        "建议：透明背景、内容居中、长边 <= 280px（超过 310px 的物件在小兔快跑里不会出现）。\r\n",
                        new System.Text.UTF8Encoding(false));
                }
            }
            catch (Exception e)
            {
                LogUtil.Warn("[CustomContent] 创建 inbox 目录失败: " + e.Message);
            }
        }

        internal void Toggle()
        {
            Visible = !Visible;
            if (Visible)
            {
                _rect = new Rect(12f, 12f,
                    Mathf.Clamp(Screen.width - 24f, 320f, 760f),
                    Mathf.Clamp(Screen.height - 24f, 240f, 720f));
                // 用屏幕高度算内容高度，不能在 DrawWindow 里读 _rect.height（GUILayout.Window 会按内容撑大 rect，
                // 那样会形成"高度->内容->高度"的死循环，窗口会一路涨到几万像素）
                _bodyHeight = Mathf.Clamp(_rect.height - 60f, 200f, 660f);
                RefreshFiles();
                Cursor.visible = true;
                LogUtil.Info($"[CustomContent] 添加物品面板已打开（Screen={Screen.width}x{Screen.height}）");
            }
        }

        private void RefreshFiles()
        {
            _files.Clear();
            Collect(ArtDirectory, "art");
            Collect(InboxDirectory, "inbox");
        }

        private void Collect(string directory, string label)
        {
            try
            {
                if (!System.IO.Directory.Exists(directory))
                {
                    return;
                }

                string[] paths = System.IO.Directory.GetFiles(directory, "*.png");
                Array.Sort(paths, StringComparer.OrdinalIgnoreCase);
                foreach (string path in paths)
                {
                    _files.Add(label + "/" + Path.GetFileName(path));
                }
            }
            catch (Exception e)
            {
                LogUtil.Warn($"[CustomContent] 扫描 {label} 失败: {e.Message}");
            }
        }

        private string FullPath(string relative)
        {
            string name = relative.Substring(relative.IndexOf('/') + 1);
            string folder = relative.StartsWith("inbox/", StringComparison.Ordinal) ? InboxDirectory : ArtDirectory;
            return Path.Combine(folder, name);
        }

        private void Select(string relative)
        {
            if (_selected == relative && _preview != null)
            {
                return;
            }

            _selected = relative;
            string path = FullPath(relative);

            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                if (_preview != null && _previewPath != path)
                {
                    Destroy(_preview);
                    _preview = null;
                }

                if (_preview == null)
                {
                    _preview = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!_preview.LoadImage(bytes))
                    {
                        Destroy(_preview);
                        _preview = null;
                        _status = "这张图读不出来";
                        return;
                    }
                    _previewPath = path;
                }

                if (string.IsNullOrWhiteSpace(_name) || _name == Path.GetFileNameWithoutExtension(_previewPath))
                {
                    _name = Path.GetFileNameWithoutExtension(relative);
                }

                _status = _preview.width > 465 || _preview.height > 310
                    ? $"注意：{_preview.width}x{_preview.height}px 太大，小兔快跑里不会出现（建议 ≤280）"
                    : "";
            }
            catch (Exception e)
            {
                _status = "读取失败：" + e.Message;
            }
        }

        private void OnGUI()
        {
            if (!Visible)
            {
                return;
            }

            if (_font != null)
            {
                GUI.skin.font = _font;
            }

            GUI.depth = 0;
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;

            _rect = GUILayout.Window(913377, _rect, DrawWindow, "添加物品  (F7 关闭)");
        }

        private void DrawWindow(int id)
        {
            float bodyHeight = _bodyHeight;
            float listWidth = Mathf.Min(230f, _rect.width * 0.34f);

            GUILayout.BeginHorizontal();

            // 左：素材列表
            GUILayout.BeginVertical(GUILayout.Width(listWidth));
            GUILayout.Label($"素材（{_files.Count}）");
            _fileScroll = GUILayout.BeginScrollView(_fileScroll, GUILayout.Height(bodyHeight - 110f));
            foreach (string file in _files)
            {
                bool isSelected = file == _selected;
                if (GUILayout.Button((isSelected ? "▶ " : "") + file, GUILayout.Height(24f)))
                {
                    Select(file);
                }
            }
            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("刷新列表", GUILayout.Height(24f)))
            {
                RefreshFiles();
            }
            if (GUILayout.Button("打开 inbox", GUILayout.Height(24f)))
            {
                OpenFolder(InboxDirectory);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("打开 art", GUILayout.Height(24f)))
            {
                OpenFolder(ArtDirectory);
            }
            if (GUILayout.Button("打开 mod 目录", GUILayout.Height(24f)))
            {
                OpenFolder(CustomItemsPlugin.ModDirectory);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            // 右：预览 + 表单（整体可滚动，小窗口下也能操作）
            _rightScroll = GUILayout.BeginScrollView(_rightScroll, GUILayout.Height(bodyHeight));
            GUILayout.BeginVertical();

            float previewHeight = Mathf.Clamp(_bodyHeight * 0.32f, 110f, 220f);
            Rect previewRect = GUILayoutUtility.GetRect(10f, previewHeight, GUILayout.ExpandWidth(true));
            GUI.Box(previewRect, GUIContent.none);
            if (_preview != null)
            {
                float aspect = (float)_preview.width / Mathf.Max(1, _preview.height);
                float width = previewRect.width - 8f;
                float height = width / aspect;
                if (height > previewRect.height - 8f)
                {
                    height = previewRect.height - 8f;
                    width = height * aspect;
                }
                Rect fit = new Rect(
                    previewRect.x + (previewRect.width - width) * 0.5f,
                    previewRect.y + (previewRect.height - height) * 0.5f,
                    width,
                    height);
                GUI.DrawTexture(fit, _preview, ScaleMode.ScaleToFit, true);
            }
            else
            {
                GUI.Label(previewRect, "  ← 左边选一张 png 预览");
            }

            GUILayout.Space(4f);
            GUILayout.Label("名字");
            _name = GUILayout.TextField(_name ?? "");
            GUILayout.Label("价格（胡萝卜）");
            _price = GUILayout.TextField(_price ?? "50");
            GUILayout.Label("基础物品（决定碰撞体，可手填 ConstructId）");
            _baseItem = GUILayout.TextField(_baseItem ?? "Bush");

            GUILayout.BeginHorizontal();
            for (int i = 0; i < BaseChoices.Length; i++)
            {
                if (i % 3 == 0 && i > 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                if (GUILayout.Button(BaseChoices[i], GUILayout.Height(22f)))
                {
                    _baseItem = BaseChoices[i];
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("缩放", GUILayout.Width(40f));
            float scaleValue = float.TryParse(_scale, out float parsedScale) ? parsedScale : 1f;
            float newScale = GUILayout.HorizontalSlider(Mathf.Clamp(scaleValue, 0.3f, 4f), 0.3f, 4f);
            if (!Mathf.Approximately(newScale, scaleValue))
            {
                _scale = newScale.ToString("0.00");
            }
            _scale = GUILayout.TextField(_scale ?? "1.0", GUILayout.Width(52f));
            _light = GUILayout.Toggle(_light, "发光");
            GUILayout.EndHorizontal();

            if (GUILayout.Button("把上面的缩放应用到「选中的物品」", GUILayout.Height(24f)))
            {
                float scaleToApply = float.TryParse(_scale, out float applyScale) ? applyScale : 1f;
                ContentRegistrar.ApplyScaleToSelected(scaleToApply);
                _status = $"已把选中物品缩放到 {scaleToApply:0.00}（选中办法：编辑模式点一下岛上物品）";
            }

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("发到背包", GUILayout.Height(30f)))
            {
                Add(toInventory: true, placeAtCamera: false);
            }
            if (GUILayout.Button("放到镜头前", GUILayout.Height(30f)))
            {
                Add(toInventory: false, placeAtCamera: true);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.Label(_status ?? "");
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndHorizontal();

            GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
        }

        /// <summary>快捷键用：把当前选中的素材直接加到背包（和面板上的按钮同一条路径）。</summary>
        public void AddSelectedToInventory()
        {
            if (string.IsNullOrEmpty(_selected))
            {
                LogUtil.Warn("[CustomContent] 还没选中素材（先按 F7 打开面板选一张图）。");
                return;
            }
            Add(toInventory: true, placeAtCamera: false);
            LogUtil.Info("[CustomContent] " + (_status ?? ""));
        }

        /// <summary>在资源管理器里打开指定文件夹（面板按钮 / F5 用）。</summary>
        internal static void OpenFolder(string path)
        {
            try
            {
                System.IO.Directory.CreateDirectory(path);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "\"" + path + "\"",
                    UseShellExecute = true,
                });
                LogUtil.Info("[CustomContent] 已打开文件夹: " + path);
            }
            catch (Exception e)
            {
                LogUtil.Warn("[CustomContent] 打开文件夹失败: " + e.Message);
            }
        }

        private void Add(bool toInventory, bool placeAtCamera)
        {
            if (string.IsNullOrEmpty(_selected))
            {
                _status = "先在左边选一张图";
                return;
            }

            ItemSpec spec = new ItemSpec
            {
                id = "",
                name = string.IsNullOrWhiteSpace(_name) ? Path.GetFileNameWithoutExtension(_selected) : _name.Trim(),
                price = int.TryParse(_price, out int price) ? Mathf.Max(1, price) : 50,
                baseItem = string.IsNullOrWhiteSpace(_baseItem) ? "Bush" : _baseItem.Trim(),
                sprite = _selected,
                scale = float.TryParse(_scale, out float scale) && scale > 0f ? scale : 1f,
                light = _light,
                spriteMode = "main",
                shopQuantity = 2,
            };

            if (!ContentRegistrar.TryAddRuntimeItem(spec, out string error))
            {
                _status = "失败：" + error;
                return;
            }

            int id = int.Parse(spec.id);
            if (toInventory && Globals.GameState != null)
            {
                ItemUtilities.IncreaseItemQuantity(Globals.GameState.InventoryItems, (ConstructId)id, 1, ItemListType.Inventory);
            }

            if (placeAtCamera)
            {
                Camera camera = AssetController.Assets != null ? AssetController.Assets.WorldCamera : null;
                Vector3 position = camera != null ? camera.transform.position : Vector3.zero;
                position.z = 0f;
                ConstructUtilities.SpawnConstruct((ConstructId)id, position);
            }

            _status = $"已添加：{spec.name}（ID {id}）——已写回 manifest.json，下次启动也在";
        }
    }
}


