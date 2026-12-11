using System;
using System.Collections.Generic;

namespace UsagiShima.CustomItems
{
    [Serializable]
    public class ItemSpec
    {
        public string id;                  // 新物品数字 ID，建议 >= 1000
        public string name;                // 显示名（也是存档里的 ItemName）
        public int price = 10;             // 售价（胡萝卜）
        public string baseItem;            // 克隆哪个原版物品，例如 "Bush"
        public string sprite;              // 贴图 png 路径（相对 manifest.json）
        public string icon;                // 可选：商店图标 png，留空则用 sprite
        public float scale = 1f;           // 整体缩放（同时缩放碰撞体）
        public string spriteMode = "main"; // main = 只替换主贴图, all = 替换全部图层, none = 保留原版外观
        public int shopQuantity = 1;       // 上架时每次补货的数量
        public bool light;                 // 强制当作发光物
        public bool ocean;                 // 允许放进海里
        public string carrotType = "Carrot";
        public string type;                // 可选：Item / Plant / Building / Hat

        // ---- 图集（批量导入）----
        public string atlas;               // 引用 manifest 顶层 atlases 里的图集名
        public int cell = -1;              // 图集里的格子序号（0 开始，行优先，从左上角数）
        public int iconCell = -1;          // 图标用哪一格，默认同 cell
        public string spriteRect;          // 也可直接写 "x,y,w,h"（Unity 坐标，左下角原点）
        public string iconRect;            // 图标区域 "x,y,w,h"

        // ---- 音效 ----
        public string sfx;                 // wav 路径，取出/放置该物品时播放
        public float sfxVolume = 1f;

        // ---- 小兔快跑 ----
        public bool bunRunObstacle = true; // false = 不当作小兔快跑里的障碍物（原版栅栏/地砖就是这样）

        // ---- 锚点 ----
        public float pivotY = -1f;         // 0~1，-1 = 沿用 baseItem 的锚点；立牌这类高物件建议 0.2 左右（底部贴地）
    }

    [Serializable]
    public class AtlasSpec
    {
        public string name;                // 图集名，供 item.atlas 引用
        public string file;                // png 路径
        public int cellWidth = 128;
        public int cellHeight = 128;
        public int columns = 1;
        public int rows = 1;
        public int margin = 0;
        public int spacing = 0;
    }

    [Serializable]
    public class BunSpec
    {
        public string id;                  // 新兔子数字 ID，建议 >= 1000（BunType 是 int 枚举）
        public string name;                // 名字，例如 "wy"
        public string baseBun = "Mochi";   // 用哪只原版兔子改色
        public float hueShift = 200f;      // 色相旋转（度）
        public float saturation = 1f;      // 饱和度倍率
        public float saturationFloor;      // 饱和度下限（0~1），让浅色兔子也能染出明显颜色
        public float brightness = 1f;      // 明度倍率
        public string recolorMode = "fur"; // fur = 只染毛色（不动手里拿的物品）, all = 整张图都染
        public float hueTolerance = 0.09f; // fur 模式下，与毛色色相相差多少以内算毛发（0~0.5）
        public bool keepOutline = true;    // 保留深色描边（不把棕红色描边染成蓝绿色）
        public string personality = "";    // 性格，对应 BUN_PERSONALITY_XXX；留空沿用原版
    }

    [Serializable]
    public class BunRename
    {
        public string from;                // 原版兔子，例如 "Mochi"
        public string to;                  // 想显示的中文名
    }

    [Serializable]
    public class ItemManifest
    {
        public List<AtlasSpec> atlases = new List<AtlasSpec>();
        public List<ItemSpec> items = new List<ItemSpec>();
        public List<BunSpec> buns = new List<BunSpec>();
        public List<BunRename> renameBuns = new List<BunRename>();
    }
}
