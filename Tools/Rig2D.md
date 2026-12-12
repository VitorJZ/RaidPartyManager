# Rig2D 角色接入与离线校验

角色的展示入口是 `Presentation/MainMenuMarch.cs` 和 `Presentation/BattleSpriteView.cs`。两处共用 `Presentation/Rig2D` 下的布局、骨骼求解器和网格。主菜单将星辉术师放在领队位置，仅改变展示队列。战斗中继续由原有时钟发出动作相位、命中点与停顿信号。特效、音效、战斗判定、存档和血条都沿用原有入口。

## 资源约定

以 `Assets/RaidPartyManager/Art/Rig2D` 为根目录。

| 路径 | 用途 |
| --- | --- |
| `Resources/Rig2D/catalog.json` | 已安装角色的精确 ID，大小写与角色资产相同 |
| `Heroes/Resources/Rig2D/<ID>/rig_layout.json` | 英雄的母图尺寸、分层、关节、着地数据及动作参数 |
| `Enemies/Resources/Rig2D/<ID>/rig_layout.json` | 首领、精英和普通敌人共用的配置结构 |
| 同目录的 `atlas.png` | 从独立 RGBA 层去除透明外边距后打包，保留母图坐标和图层顺序 |

图集启用双线性过滤、透明度和多级渐远纹理，禁用非二次幂缩放。每位角色使用一张图集。加载时会核验 ID、层级和尺寸。未注册、缺资源或配置验证失败的角色仍使用原图集路径。克隆工作树后须确保 Git LFS 已还原 PNG 实体。

## 骨骼与动作

- `schema = 2` 的母图坐标从左上角开始，单位为像素，横向向右，纵向向下。`layers` 按从后到前的绘制顺序排列。`skeleton.joints` 以父关节在前的顺序声明。层级和遮挡顺序相互独立。
- `rootX` 和 `ground` 表示画面基准。`unitsPerPixel` 与 `footInset` 用于映射原角色在战斗单格里的尺寸与落脚位置。每只脚各自记录鞋跟、前掌、步相和地影。对需要转面的小腿，`visibility` 的 3、4 分别表示站姿版和步行版，1、2 分别表示睁眼和闭眼。
- `propJoint` 绑定道具所在关节。握点 `gripX/Y` 和发光或动作端点 `emitterX/Y` 为不同坐标。在同一个相位调用 `RegisteredPose.Prop` 可取得变换后的位置。双手共同持有的物件另设 `pairedHand`，约束第二只手并保持肘段长度。
- 仅指定 `releaseOnContact` 的箭层在攻击或特技触发接触时隐藏。停顿期间保持隐藏，返回待机、开始下一轮或回看蓄力时恢复。弓、箭袋与手保持可见。
- `RigWalkClock` 用实际道路像素速度和显示尺寸求步幅。队员较小时会缩短步行周期以免支撑脚相对地面滑动。两足、四足和蛛足都有独立支撑点。悬浮、轮式及无足体型可用其他接触投影。
- 保留专门的首领入场演出和复活动画。角色分件仅管理 Idle、Walk、Attack、Special、Hit、Death 六种基础动作。

## 无需启动编辑器的检查

在仓库根目录执行。要求 Python 3.10 以上和 .NET SDK 8 以上。检查程序使用系统已有的编译器及参考程序集，不安装依赖。

```powershell
python Tools/VerifyRig2D.py
```

系统只有 .NET 运行时的 Windows 环境，可指定已经存在的 SDK 根目录。例如使用美术工作站的 SDK 和报告目录。

```powershell
python Tools/VerifyRig2D.py --sdk "A:\unity game\UnityEditor\6000.6.9f1\Editor\Data\DotNetSdk" --report "A:\unity game\讨伐队经理美术改稿\_自动化批产_2D分件骨骼\verification\standalone.json"
```

脚本从现有 CharacterAsset、目录及注册表交叉核对带战斗图集的角色，检查 PNG 文件头、数据块校验和、图集尺寸、元数据和 GUID。随后直接编译项目的 RigLayout、RigMotion、RegisteredPose，逐角色检查六动作、顶点、姿态容差、可见性、双手约束和菜单速度。命令不调用编辑器，不触发 PlayMode 或 EditMode。

## 可见编辑器验收

1. 通过工作树打开项目，等导入完成。点 Play 后在主菜单观察星辉术师和队员，缩放窗口，检查脚跟、前掌与路面相对位置。
2. 进入战斗，检查战士、弓手、法师的待机、步行、出手、特技、受击和终姿。月蚀箭姬与天弓应在离手后收起手中箭层。
3. 在低语墓园观察哭墙石像抬爪和近翼，查看边缘。再检查机巧遗都的轮式敌人和血月首领的多足、悬挂物与地影。
4. 在目标机器上留意纹理导入、帧率、显存、UI 裁切和地影遮挡。离线求解器无法代替这些实机检查。
