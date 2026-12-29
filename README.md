# Usagi Shima 自定义内容 Mod

> 非官方 mod，与游戏作者无关；本仓库不含游戏本体、程序集或原始贴图。`art/` 下的示例素材由作者（含 AI 生成）制作，示例兔子为运行时 HSV 改色，不包含原版贴图。


给《兔兔岛 / Usagi Shima: Bunny Island》(Steam appid 3144010, Unity 2022.3 + Mono) 用的内容扩展框架。
不替换游戏文件、不改原始 AssetBundle，全部在运行期注册，所以商店、背包、放置、图鉴、存档都走原版流程。

当前版本：**v0.9.0**

自带示例：

| 类型 | 内容 |
| --- | --- |
| 兔子 | **WY**（用 Mochi 改色成的天蓝色兔子，图鉴里也有条目） |
| 植物 | 绣球花丛、向日葵花丛（图集导入）、**樱花树** |
| 摆件 | 草莓大福坐垫、月亮石灯笼、招财猫摆件（图集导入 + 发光）、**樱花灯笼柱**、**红灯笼柱**、**初音未来立牌**（自带青色光晕） |
| 栅栏 | **樱花木栅栏**、**石墙**、**藤蔓栅栏** |
| 音效 | 向日葵取出时有 `pop`、招财猫取出时有 `coin` |

---

## 1. 从源码构建和安装

> **先退出游戏并备份存档。** 未安装插件时加载含自定义条目的存档，游戏可能丢弃这些条目。卸载前先处理自定义物品和兔子，并保留一份卸载前的备份。

下载的源码需要先编译。若已有包含 DLL、清单和素材的完整插件目录，准备好 BepInEx 后可直接跳到第 3 步。

1. 在 Windows 上安装 .NET SDK 6+，将 **BepInEx 5.4.23.x x64（Mono）** 安装到游戏根目录。确认该目录下有 `BepInEx\core` 和 `Usagi Shima_Data\Managed`。
2. 在仓库根目录打开 PowerShell，按实际安装位置修改第一行。默认仅构建到 `dist`，不会写入游戏目录。

   ```powershell
   $gameDir = "D:\SteamLibrary\steamapps\common\Usagi Shima Bunny Island"
   .\build.ps1 -GameDir $gameDir
   ```

3. 将 `dist\UsagiShima.CustomItems` 整个文件夹复制到游戏的 `BepInEx\plugins\` 下。检查 `UsagiShima.CustomItems.dll`、`manifest.json`、`art\` 和 `sounds\` 是否位于同一层，避免多套一层目录。
4. 启动游戏，在 `BepInEx\LogOutput.log` 中查找以下注册记录。

```
[CustomContent] + 兔子 WY (id=1000, base=Mochi, hue=168, sat=1.00, mode=fur, 毛色基准=1 个, 头像帧=1, 身体帧=1, 图鉴帧=4)
```

### 游戏内快捷键

   - **F5**：直接打开 `inbox` 文件夹（放素材的地方）
   - **F7**：打开「添加物品」面板（见下节），这是最省事的加物品方式
   - **F6**：把面板里当前选中的素材直接加到背包
   - **F8**：每种自定义物品各发一个到背包（立刻试摆）
   - **F9**：直接召唤自定义兔子来岛上（不用等它自然来访）
   - **F10**：直接开一局小兔快跑　**F11**：把示例物品摆到镜头前　**F12**：把岛上所有自定义物品收回背包
   - **[** / **]**：缩小 / 放大**当前选中（或鼠标下）的物品，原版物品也能调**（编辑模式点一下物品选中）　**\\**：还原成 1.0

卸载：删掉 `BepInEx\plugins\UsagiShima.CustomItems`。
卸载前建议先把自定义物品卖掉/收掉、让自定义兔子离岛，否则读档时这些条目会因为查不到数据被丢弃（不崩档）。

---

## 1.5 游戏内「添加物品」面板（F7）

不用手改 JSON，直接在游戏里挑图、填名字就能加：

1. 把 png 丢进 `BepInEx\plugins\UsagiShima.CustomItems\inbox\`
   （`art\` 里现有的素材也会一起列出来，方便复用）
   - 懒得找路径？游戏里按 **F5**，或点面板上的 **打开 inbox** / **打开 art** / **打开 mod 目录**，直接弹出资源管理器
2. 进游戏按 **F7** 打开面板：
   - 左边是素材列表（`art/…`、`inbox/…`），点一下就会在右上预览，并自动把文件名填进「名字」
   - 左下角四个按钮：**刷新列表**（刚丢进来的图要先刷一次）、**打开 inbox**、**打开 art**、**打开 mod 目录**
   - 右边可改：名字、价格、**基础物品**（决定碰撞体/行为，有一排常用按钮，也可以自己填任意 `ConstructId`）、缩放、发光
   - 图片超过 465×310 会在底部提示：这种图在小兔快跑里不会出现（建议长边 ≤280）
3. 点 **发到背包** 或 **放到镜头前**：
   - 自动分配一个没被占用的新 ID（从 1100 起往上找）
   - 立刻注册进游戏并上架，同时**写回 `manifest.json`**（写之前会自动备份成 `manifest.json.bak`），下次启动也还在
4. 面板打开时会暂时屏蔽游戏输入，不会被拖到岛上；按 F7 关闭

> 想让物品**不参与小兔快跑**（栅栏、地砖这类平的东西），在 manifest 里给该物品写 `"bunRunObstacle": false`。

---

## 2. manifest.json

一个文件描述所有内容，改完重启游戏生效，不用重新编译。

```jsonc
{
  "atlases": [
    { "name": "spring", "file": "art/spring_sheet.png",
      "cellWidth": 256, "cellHeight": 256, "columns": 2, "rows": 2,
      "margin": 0, "spacing": 0 }
  ],

  "items": [
    {
      "id": "1004", "name": "向日葵花丛", "price": 45,
      "baseItem": "Bush", "type": "Plant",
      "atlas": "spring", "cell": 0,
      "scale": 1.15, "spriteMode": "main", "shopQuantity": 3,
      "sfx": "sounds/pop.wav", "sfxVolume": 0.8
    }
  ],

  "buns": [
    {
      "id": "1000", "name": "WY", "baseBun": "Mochi",
      "hueShift": 168, "saturation": 1.0, "saturationFloor": 0.45,
      "brightness": 0.96, "recolorMode": "fur", "hueTolerance": 0.09,
      "keepOutline": true, "personality": ""
    }
  ],

  "renameBuns": []
}
```

> `renameBuns` 可以把**原版兔子**改名（`from` 写 `BunType` 枚举名），只改显示，不动存档数据；改完图鉴、通知、弹窗统一生效。

### 2.1 物品字段

| 字段 | 必填 | 说明 |
| --- | --- | --- |
| `id` | ✅ | 新物品 ID，**建议 1000 以上**（原版用到 238），不能撞号。 |
| `name` | ✅ | 显示名（存档里的 `ItemName`）。 |
| `baseItem` | ✅ | 克隆哪个原版物品（决定碰撞体/尺寸/行为），必须是 `ConstructId` 名。 |
| `sprite` | ✅* | 世界贴图 png。用图集时可省略。 |
| `icon` | | 商店图标 png，省略则复用世界贴图。 |
| `atlas` / `cell` | | 从图集取第 `cell` 格（行优先，左上起，0 开始）。 |
| `iconCell` | | 图标用图集哪一格，默认同 `cell`。 |
| `spriteRect` / `iconRect` | | 也可以直接写 `"x,y,w,h"`（Unity 坐标，左下角原点），优先于 cell。 |
| `price` | | 售价（胡萝卜），默认 10。 |
| `scale` | | 整体缩放（连碰撞体），默认 1。 |
| `spriteMode` | | `main`（默认，只换主贴图）/ `all`（换所有图层）/ `none`（保留原版外观）。 |
| `shopQuantity` | | 补货库存，默认 1。 |
| `light` / `ocean` | | 当作发光物 / 允许放海里。 |
| `carrotType` | | `Carrot`（默认）或 `GoldCarrot`。 |
| `type` | | `Item` / `Plant` / `Building` / `Hat`，默认沿用 `baseItem`。 |
| `sfx` | | 取出/放置该物品时播放的 **16-bit PCM WAV**，路径相对 manifest。 |
| `sfxVolume` | | 0~1，默认 1。 |

### 2.2 图集字段

```jsonc
{ "name": "spring",          // 供 item.atlas 引用
  "file": "art/spring_sheet.png",
  "cellWidth": 256, "cellHeight": 256,   // 每格像素
  "columns": 2, "rows": 2,               // 排布
  "margin": 0, "spacing": 0 }            // 边距 / 格间距
```

格子按 **行优先、从左上角** 数：0,1 是第一行，2,3 是第二行。
一张图集可以塞几十个图标，物品条目只写 `"atlas": "spring", "cell": 7` 即可，不用切成一堆文件。
插件内部按 `cellWidth` 自动换算 PPU，所以格子多大都不影响最终世界尺寸。

### 2.3 兔子字段

| 字段 | 必填 | 说明 |
| --- | --- | --- |
| `id` | ✅ | 新兔子 ID，**建议 1000 以上**（`BunType` 是 int 枚举，原版 0–35）。 |
| `name` | ✅ | 名字，图鉴/通知里显示（BepInEx 会注入 `BUN_<名字大写>` 本地化 key）。 |
| `baseBun` | ✅ | 用哪只原版兔子当模板（毛发、动画、喜好、专属纪念品都会继承）。 |
| `hueShift` | | 色相旋转，0–360 度。205 ≈ 蓝色，120 ≈ 绿色，300 ≈ 紫色。 |
| `saturation` | | 饱和度倍率，默认 1。 |
| `saturationFloor` | | 饱和度下限 0–1。**浅色兔子（Mochi/Yuki/Cream）必须给这个值**，否则染出来是灰白。 |
| `brightness` | | 明度倍率，默认 1。 |
| `recolorMode` | | `fur`（默认）：只染毛色，兔子手里拿的阳伞/茶杯等道具保持原色；`all`：整张图都染（旧行为）。 |
| `hueTolerance` | | `fur` 模式下判定"这是毛"的色相容差，默认 0.09（约 32°）。道具也被染色就调小，毛没染全就调大。 |
| `keepOutline` | | 默认 `true`：深色描边（深棕红）保持原色，不会被染成蓝绿色。想连描边一起染就写 `false`。 |
| `personality` | | 性格 key 后缀，留空继承 `baseBun`。 |

> 名字规则：`name` 写什么就显示什么，建议全大写（如 `WY`），不要带空格。插件会自动搞定
> `BUN_WY` 这类 key；有些界面用 `bunType.ToString()` 拼成 `BUN_1000`，也会兜底回同一个名字。

---

## 3. 自定义兔子是怎么做的

1. 克隆 `baseBun` 的 `BunData`：毛色、`avatarHead/avatarHeadAlt/avatarBody/avatarSpecialAnimation` 四组帧全部按 HSV 改色后重建 `Sprite`。
   - **默认只染"毛"**：用 `BunData.FurColor`（+ 斑点色）的色相做基准，色相接近的像素才染色，
     所以兔子手里拿的阳伞、茶杯、抱枕这些道具保持原色，不会跟着变蓝；
   - 只动**饱和度 > 0.05** 的像素，描边、眼白、高光保持原样（描边本身是深棕色，会跟着毛色变深蓝，效果更统一）；
   - `hueShift` 改色相，`saturation/Floor` 控制浓度，`brightness` 控明暗。
2. 把新 `BunData` 加进 `BunConfig.AllBuns`，并清空它的 `_byType` 缓存。读档时游戏会自动给新兔子建 `BunState`，之后按"新兔子到访"的逻辑自然上岛。
3. 世界里的兔子不是读 `BunData`，而是走 `SpriteUtilities.LoadSprites("Sprites/Buns/{BunType}/...")`。插件用 Harmony 拦截这个路径：
   `Sprites/Buns/1000/*` → 改读 `Sprites/Buns/Mochi/*` → 逐帧改色后返回。跑步小游戏的 `LoadVisibleSprites` 同样处理。
4. **兔兔集（图鉴）里的动画**：详情页是 `AnimationComponent.PlayAnimation(bunData.BunName)` 按名字找预烘焙动画，
   自定义兔子没有这条动画，插件在 `PlayAnimation` 前缀里用 `avatarSpecialAnimation` 现补一个同名动画，所以图鉴里也会动。
5. 存档修复 `DebugSaveUtilities.IsRealBunType` 用 `Enum.IsDefined` 判定合法兔子，自定义 ID 不在枚举里会被当脏数据丢掉（好感度清零），所以打了 prefix 放行。
6. 名字：`Localization.Text` 的 postfix 兜底 `BUN_WY` 和 `BUN_1000` 两种 key，界面永远显示 `name` 字段的原文；`Localization.Load` 时还会把 key 注入本地化表，切语言也不会变回 key。

### 挑 base 和调色

- 想要"某只兔子换个颜色"，`baseBun` 选同体型、花纹简单的（`Mochi`、`Yuki`、`Cream`、`Panda` 最干净）。
- **`hueShift` 是相对原毛色的色相偏移**，不是目标色相。Mochi 的毛色色相约 32°，所以：
  `hueShift=168` → 约 200°（天蓝）、`hueShift=88` → 约 120°（草绿）、`hueShift=268` → 约 300°（紫）。
- 浅色兔子（Mochi/Yuki/Cream）直接 `hueShift` 几乎没效果，必须配 `saturationFloor`：
  0.30–0.40 很淡、0.45–0.55 比较像糖果色；`brightness` > 1 会更浅（天蓝建议 0.95–1.02）。
- 深色兔子（Celeste/Marue）适合压暗或换暖色，`brightness` 调 0.9–1.1。
- `keepOutline=true` 时描边保持深棕红（和游戏里其它物件统一）；想让描边也变色就设 `false`。
- 想微调又不想反复开游戏：插件有 `DebugDumpBunSprites = true`，启动后会把所有原版兔子的头像/身体帧导出到
  `BepInEx\plugins\UsagiShima.CustomItems\dump\`，可以先用图像软件试色再写回 manifest。

---

## 4. 工作原理（物品部分）

1. **物品表**：`Source.Config.ConstructConfig` 是 `ScriptableObject`，`Resources.Load<ConstructConfig>("ConstructConfig")` 加载，内含 `List<ConstructData> AllConstructs`；`ConstructData` 是普通 `[Serializable]` 类，可以直接 `new` 后 `Add`。
2. **注册时机**：插件 `Start()` 每 0.5 秒尝试 `Resources.Load`，拿到配置就注册；`ConstructConfig.get_Instance` / `BunConfig.get_Instance` 还有 postfix 兜底。这个时间点早于存档修复、商店、放置逻辑。
3. **预制体**：`ConstructUtilities._SpawnConstructGameObject` 会校验 `prefab.ConstructComponent.ConstructId == 请求的 id`，所以不能直接复用原版预制体。做法是实例化一个原版预制体当**模板**，改 `ConstructId`、换 `MainSprite`，`SetActive(false)` + `DontDestroyOnLoad` 留用。
4. **克隆激活**：inactive 模板实例化出来也是 inactive，postfix 里立刻 `SetActive(true)`，保证 `OnEnable` 里查 `ConstructData` 正常。
5. **商店**：`GuiShopSystem.RefreshShopStock` 按类型随机取 9 个，`IsEligibleForShopStock` 对未知 ID 默认 `true`；读档和补货后各补一次货，老存档也能买到。
6. **存档**：MessagePack 按 int 存枚举，自定义 ID 正常序列化；`RepairItemList` 只丢弃查不到 `ConstructData` 的条目。

补丁清单（`src/Patches.cs`）：

| 目标 | 类型 | 作用 |
| --- | --- | --- |
| `ConstructConfig.get_Instance` | postfix | 兜底注册物品 |
| `BunConfig.get_Instance` | postfix | 兜底注册兔子 |
| `ConstructUtilities._SpawnConstructGameObject` | postfix | 激活 inactive 克隆 |
| `GuiShopSystem.RefreshShopStock` | postfix | 补货 |
| `SaveLoadSystem.LoadGame` | postfix | 读档补货 + 打印兔子存档状态 |
| `ConstructUtilities.SpawnConstruct(ConstructId, Vector3, bool)` | postfix | 播放物品音效 |
| `DebugSaveUtilities.IsRealBunType` | prefix | 放行自定义 BunType |
| `SpriteUtilities.LoadSprites` | prefix | 兔子贴图重定向 + 改色 |
| `SpriteUtilities.LoadVisibleSprites` | prefix | 跑步小游戏贴图同上 |
| `AnimationComponent.PlayAnimation(string)` | prefix | 图鉴详情页按需补自定义兔子的专属动画 |
| `Localization.Text(string, bool)` | postfix | 名字兜底（`BUN_WY` / `BUN_1000` → `WY`） |
| `Localization.Load` | postfix | 注入 `BUN_<名字>` |

---

## 5. 构建细节

[构建脚本](build.ps1) 接受 `-GameDir` 指定安装目录。如果已经完成备份，希望在编译成功后直接复制到插件目录，可在第 1 节命令后添加 `-Deploy`。这会覆盖同名文件，请先保存自己修改过的清单和素材。

`build.ps1` 用 `csc` 直接编译 `src/*.cs`，引用游戏 `Managed` 里的
`Assembly-CSharp.dll` / `Assembly-CSharp-firstpass.dll` / UnityEngine 各模块 / `Newtonsoft.Json.dll`，
以及 `BepInEx\core` 的 `BepInEx.dll`、`0Harmony.dll`。

如果脚本提示缺少程序集，先核对游戏路径和 BepInEx 版本。游戏更新后应重新构建并检查启动日志。

示例素材生成脚本（Pillow / wave）：

```
python tools/gen_art.py art          # 三张单图 + 图标
python tools/gen_atlas.py art        # 图集 spring_sheet.png
python tools/gen_sfx.py sounds       # pop.wav / coin.wav
python tools/preview_recolor.py <dump 目录> out.png Mochi   # 离线预览改色
```

---

## 5.5 商店买不了？

插件读档时会自动清理**存档里查不到数据的物品条目**（比如某个 mod 物品被删了，商店里还留着它的 ID），
并在货架填充前再兜一次底 —— 否则一个坏条目就会让整页商品点不动。日志里会写：

```
[CustomContent] 存档里有 N 个失效的商店条目、M 个失效的背包条目，已清理（否则商店会买不了）。
```

同时卖光（数量 0）的自定义物品会在读档时自动补货。购买动作也会打日志：

```
[CustomContent][商店] Buy id=MushroomLamp qty=1 price=40 carrots=1280
```

---

## 6. 已知限制

- **改色不是重画**：只做 HSV 变换，花纹/斑点/眼睛高光都保留原版形状；想加斑点得走图集替换 `BunData` 帧（后续可做）。
- **动画沿用 base 兔子**：自定义兔子不会新增动画，base 没有的动画它也没有。
- **成就**：`BunWhisperer`（所有兔子都到挚友）会把自定义兔子算进去，等于要求也把 WY 刷满好感。
- **多层建筑**（`CozyHouse` 等）默认只换主贴图，其它图层保留原版；`spriteMode=all` 会让所有图层共用一张图，通常不好看。
- **帽子**（`Hat`）需要 `HatComponent` 和 Mako 展示逻辑，未专门适配。
- 碰撞体沿用 `baseItem`，贴图比原版大很多时调 `scale` 或换更接近的 base。
- 游戏更新后 `Assembly-CSharp.dll` 的类/方法名可能变化，看 `BepInEx\LogOutput.log` 里的 Harmony 报错对照新反编译结果改 `Patches.cs`。
- 卸载前清掉存档里的自定义条目，否则会被静默丢弃（不崩档）。

---

## 7. 后续可做

- 用图集替换 `BunData` 的动画帧（真正的新兔子外观，含斑点/耳型），而不只是改色。
- 兔子专属纪念品、自定义喜好家具（`BunData.Favorites`）。
- 物品自定义交互音效（现在只在取出/放置时播放）。
- 本地化 CSV 注入，让物品名也能显示成中文（现在商店只显示图标+价格）。




