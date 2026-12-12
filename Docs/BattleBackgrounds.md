# 区域战斗背景

依据《讨伐队经理-图鉴》的「区域图鉴」制作。编号沿用 Excel。每张图由 ImageGen 分别生成，使用约 16∶9 的横幅构图，为双方各四名角色留出连续的站位空间。

演练场景从这 13 张背景中随机选用一张，战前准备、回合推进和结算都沿用该图。重新进入场景或点击「重置演练」时重新抽取。背景按原始比例铺满整屏，位于所有角色、特效和界面下方，并略微压暗以突出角色和状态。

![旧版 13 个场地构图参考](Previews/RegionBattleBackgrounds.jpg)

| 编号 | 楼层 | 场地 | 画面线索 |
| --- | --- | --- | --- |
| 01 | 1 | [弥雾码头](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/01-MistboundDocks.png) | 潮雾、湿木栈道和远处的残帆 |
| 02 | 1 | [风蚀荒原](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/02-WindsweptBadlands.png) | 横扫的风沙和风蚀岩拱 |
| 03 | 1 | [回声矿洞](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/03-EchoMine.png) | 矿灯、木梁和层层退远的矿巷 |
| 04 | 2 | [低语墓园](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/04-WhisperingGraveyard.png) | 歪斜墓碑、铁栏和低处的紫雾 |
| 05 | 2 | [瘟疫沼泽](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/05-PlagueMarsh.png) | 长满苔藓的水面和黄绿色瘴气 |
| 06 | 2 | [黑市街道](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/06-BlackMarketStreet.png) | 关闭的摊棚、昏黄灯笼和湿石路 |
| 07 | 3 | [机巧遗都](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/07-ClockworkRuinedCapital.png) | 青铜巨轮、连拱工坊和幽蓝魔法光 |
| 08 | 3 | [月蚀修道院](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/08-EclipseMonastery.png) | 断裂回廊和蚀月 |
| 09 | 3 | [双日沙海](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/09-TwinSunDunes.png) | 高低错开的两轮太阳和层叠沙丘 |
| 11 | 4 | [永劫钟塔](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/11-EternalBellTower.png) | 悬在高处的巨钟和钟楼回廊 |
| 12 | 4 | [血月猎场](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/12-BloodMoonHuntingGrounds.png) | 血月、深林和荒废猎棚 |
| 13 | 4 | [虚无裂谷](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/13-VoidRift.png) | 浮岩、黑玄武岩和深处的虚空光缝 |
| 14 | 特殊场地 | [终末斗兽场](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/14-FinalArena.png) | 环形看台、残破拱门和开阔竞技场 |

<details>
<summary>ImageGen 生成提示词</summary>

每张图使用同一段构图说明，再加上该场地的描述。

```text
Use case: stylized-concept. Asset type: standalone production background for a dark-fantasy 2D turn-based RPG. Generate ONE full-bleed wide horizontal landscape, ideally exactly 16:9. Painterly hand-crafted high-density pixel art with nuanced palette, stepped clusters and visible fine pixel highlights, anime dark-fantasy game aesthetic, strong silhouette hierarchy, no photorealism or 3D look. The game overlays four allied sprites at screen left and four enemies at right, all on one level horizontal row. Use a mostly straight-on side-stage perspective with just enough downward angle to see the floor. Compose one continuous unobstructed NEAR-LEVEL traversable foreground from left edge to right edge, its footline around 74% down. Keep the entire middle-lower band from 48% to 80% low-contrast and uncluttered, with a calm mid-dark value so fighters, red health bars and effects pop. Layer the detailed architecture or silhouettes mainly behind and above the fighter height, emphasizing atmosphere and the unique landmark. Deep yet playable, high-quality cohesive pixel painting. No creatures or people anywhere, no UI, platform frames, words, letters, watermark, collage, flat bordered layout, or black letterbox. Fill the canvas.
```

### 弥雾码头

```text
Location 弥雾码头. Abandoned medieval tidal harbor. A broad wet wooden quay and old grey stone wharf run horizontally along foreground, in faded desaturated teal. Behind it, one decaying sail cargo ship and mooring pylons recede into rolling sea fog, rigging barely seen, tiny amber navigation lanterns high or far to the edges. Paint fog in layers and keep the foreground visible; the fog hints that attacks can miss. Cool fog blue, sea green and charcoal, touches of amber.
```

### 风蚀荒原

```text
Location 风蚀荒原. Open, inhospitable wind-eroded badlands, not dunes. A nearly flat band of dry grey ochre hardpan and worn gravel crosses the foreground. Clearly wind-carved sandstone mesas, broken stone fins, old earth-colored rock pillars on the distant skyline; directional dust sheets and fine grit drift from one side but allow readable battler silhouettes. Muted dry rust, umber, grey, warm clouded sky. Depict harsh wind steadily wearing things away.
```

### 回声矿洞

```text
Location 回声矿洞. Interior of an old hand-hewn mine, with dark hollow shafts receding behind a wide level ledge of slate. Partly buried mine track and broken minecart in distant right recess, sparse upright timber braces fading into darkness, tiny amber oil lamps and muted smoky cyan mineral veins on upper rocks and back wall. The repeating shaft arches imply echoes. Mineral highlights sparse, no giant crystals on combat floor. Palette charcoal, smoky slate, aged wood, small warm pools.
```

### 低语墓园

```text
Location 低语墓园. Ancient hill cemetery in a late blue hour. Wide level path of dark worn flagstones in foreground, fallen leaves and minimal detail. Behind it weathered tilted carved headstones, cracked mausoleum arch near an edge, bare yew branches and wrought iron railings. A shallow violet ground mist curls among graves. No characters, apparitions or recognizable human faces. Dark mauve, cool indigo, stone grey, with faint cold rim light.
```

### 瘟疫沼泽

```text
Location 瘟疫沼泽. Miasmic marsh in murky green twilight. A continuous dark old earthen causeway reinforced with a few slabs, easy to stand on across the foreground. Behind it stagnant pools, dead cypress, bog reeds, muted olive-green spores and pockets of noxious haze that catch faint chartreuse light. Mildew, dark still water, sparse algae. Quiet combat band. Tonal sepia-black, peat brown, moss green, restrained yellow-green accents. Organic swamp, not luminous neon.
```

### 黑市街道

```text
Location 黑市街道. A secretive medieval commercial street after closing at night. A broad, continuous wet cobbled street crosses foreground as a flat combat stage. Behind it narrow timber buildings, closed canvas awnings, hooks, wooden crates and restrained warm lantern glow from closed stalls, a fretted iron gate along the back. No merchants or people. Quiet behind unit silhouettes. Midnight blue, smoked burgundy and warm brass, highlights recede into middle distance. Imply clandestine trade through architecture and props.
```

### 机巧遗都

```text
Location 机巧遗都. Abandoned clockwork capital, fantasy steampunk ruins. Wide level dark paving of stone and tarnished metal across foreground. Behind it collapsed medieval foundries and machine towers, a few enormous exposed stationary cogwheels high on the flanks, oxidized brass conduits and quiet narrow blue spell conduits around a half-buried mechanism. Smoked turquoise, graphite and muted old gold. Weathered civilization, no futuristic screens, no robots, keep markings abstract. The faint magical light carries more emphasis than the inactive machines.
```

### 月蚀修道院

```text
Location 月蚀修道院. Ruined gothic monastery cloister. Long nearly level stone courtyard crosses the foreground. Broken ribbed arches and pointed windows line the distant sides, giving glimpses of a dark eclipsed moon with delicate penumbra clearly visible in the upper sky, a trace of lilac cursed residue gathered high at broken tracery. Smoky silver, deep blue-grey, muted amethyst. Open, lofty architecture; low contrast on combat floor; keep strong lights high or far back.
```

### 双日沙海

```text
Location 双日沙海. Vast dry sand sea beneath precisely TWO small separate suns at visibly unequal elevations, one pale cream and one muted warm copper, both in upper third and well separated. Broad solid level ancient sandstone platform dusted with sand across foreground; beyond it layered flowing dune ridges and a tiny distant eroded marker for scale. Heat haze, old rose ochre and smoked gold, horizon in dusty mauve. Opposite dual cast lights subtle in midground. Quiet readable darker combat band.
```

### 永劫钟塔

```text
Location 永劫钟塔. Inside the vertical stone chamber of a timeless monumental bell tower. A single massive, deeply aged bronze bell hangs high above the distant arena, framed by ropes and upper buttresses with window slots. A wide solid uninterrupted near-level stone landing spans the foreground, with subtle physical cracks not luminous. Several tiers of stairs and clock escapement only behind it, atmospheric smoke purple and cool charcoal punctuated with old bronze and pale cold exterior light. Somber and massive; do not let hanging bell obstruct the combat band.
```

### 血月猎场

```text
Location 血月猎场. An abandoned hunting reserve at night under one prominent deep blood-red full moon. Clear flat turf-and-earth glade across the foreground. Distant wild black forest, low in silhouette, weathered hunting lodge or blind barely seen on far edge and discreet broken fence behind the clearing, tall grass at frame edges. Undertones deep plum, cool charcoal, burnt crimson moonlight in middle and back, controlled warm accents. Moon high, fight space dark neutral and open. No prey, monsters or blood.
```

### 虚无裂谷

```text
Location 虚无裂谷. A desolate planar gorge split by an immense abyss behind the combat ledge; the foreground is a solid continuous near-level slab of black basalt spanning the width. Torn layered cliffs and sparse floating shards suspended in extreme distance, a deep seam of dusty violet-blue light and very subtle gravitational ribbons low in the chasm well beyond the stage. Midnight slate, muted indigo, concentrated lilac light far back. Alien stillness, easy-to-read floor. Do not split the actual combat ledge or place floating shards at character height.
```

### 终末斗兽场

```text
Location 终末斗兽场. A grand abandoned terminal colosseum. Vast weathered concentric stone spectator tiers, broken arcade and monumental gates in distance. Broad flat dark sandy flagstones cross the whole foreground, subtly swept into a battered dueling surface, viewed from the side at character height. Sparse dim braziers higher on the tiers, overcast dusk through broken vaulted opening, charcoal stone, dusty crimson, ash gold. Grand silhouette and readable width; no audience, banners with symbols, monsters or fighters.
```

</details>

默认画风使用迷你世界布景。[背景](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Sky/)和[场景物件](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Set/)分开存放。`MiniatureLayers` 控制[活动图层](../Assets/RaidPartyManager/Art/MiniatureWorld/Resources/Miniatures/Motion/)的摇摆、漂移和转动。每个首领房间按首领 ID 加载专属背景。
