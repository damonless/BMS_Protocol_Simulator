---
title: BMS_Protocol_Simulator 零缺陷加固与主机轮询升级总计划书
status: FROZEN (Gate 1 Passed — 2026-12-07)
baseline: git b337a12 (tag: baseline-v1.1-pre-audit)
toolchain: .NET Framework 4.0 csc.exe (4.8.9221.0 / C# 5.0)
artifact: single-file BMS_Protocol_Simulator.exe (< 500 KB)
---

# BMS_Protocol_Simulator 零缺陷加固与主机轮询升级总计划书

## 0. 顶部总控盘（Master Control Board）

- **双优先级铁律**：**Priority 1（现有功能特别是从机模拟零缺陷 & 3KU / 6KU / UPS1-3K 零退化）** > **Priority 2（主机轮询工程级抓包 / 4 维时延 / 全字段诊断升级）**。
- **防漂移硬约束**：一卡一会话；严守每卡读写白名单；新增与拆出 `.cs` 文件物理行 `<= 600`（禁 `Utils` / `Helpers` / `Common` / `Misc`）；每卡退出门禁为 `build.bat` 退出码 `0` 且 `tests\run_tests.bat` 退出码 `0`。
- **关键解锁**：用户已补充完整 31 页 `PYLON low voltage Protocol RS485 Version 3.6` 规范并拍板 `Q1–Q7`、`H1–H9`（`H1` 严格按 `0.01A` 忽略旧版红字），`Q7` 门禁已解除。

| 卡片 | 阶段 | 核心交付 | 覆盖缺陷 | 状态 | 预估增量 | 里程碑门禁 | Commit SHA |
| :--- | :---: | :--- | :--- | :---: | :---: | :---: | :---: |
| **C0** | P0 | 冻结 `Q1–Q7` 与 `H1–H9`、落盘本计划书、打基线 Tag | — | Done | ~490L 文档 | **Gate 1 蓝图冻结** | `4092963` |
| **C1** | P1 | 修复 `build.bat` 退出码 + 零依赖 C# 测试脚手架 (`tests\`) + 纯函数校验接缝 | `D-C01` | Done | ~350L | 编译+空跑通过 | `cb1de21` |
| **C2** | P1 | 从机双流解帧器、延时精度、AutoAdapt 竞态、单 ID 日志与串口生命周期加固 | `D-C02..C04, C07..C10` | Done | ~320L | Suites 1–2 通过 | `9798a33` |
| **C3a** | P1 | 从机 Modbus 三协议 PDF 合规修复（CVTE / Growatt / Voltronic，严守 H5–H8） | `D-S01..S13` | Done | ~450L | Suite 1+3 通过 | `a8dd029` |
| **C3b** | P1 | 从机 Pylontech V3.6 / Shengyang / JBD 合规修复（含 JBD `0xFB` P0 反转修复） | `D-S14..S20` | Done | ~420L | Suite 1+3 通过 | `83c9590` |
| **C4** | P1 | 从机 UI 校验 / 联锁 / 全清恢复 / 压差自动档 / 主从参数物理隔离前置 | `D-C05, C06, C10(UI)` | Done | ~280L | **Gate 2 从机零缺陷** | `05bf5f3` |
| **C5** | P2 | `_masterSnapshot` 隔离 + `ISerialTransport` + 主机事务与 4 维时延引擎 | `D-H01..H04(核心)` | Done | ~950L (2文件) | Suite 4 通过 | `a437674` |
| **C6a** | P2 | 主机上下文解码重构（CVTE / Growatt / Voltronic / Shengyang 全字段） | `D-H07, H09..H11` | Done | ~500L | Suite 1+3 通过 | `2183247` |
| **C6b** | P2 | 主机上下文解码重构（Pylontech V3.6 / JBD 全字段）+ 智能从机扫描器 | `D-H04..H06, H08` | Done | ~500L | Suite 1+3 通过 | `97dac40` |
| **C7** | P2 | 拆出并重构 `ProtocolDissector`（消除协议劫持、注入上下文、全展开 Pylon/位域） | `D-H12` | Done | ~900L (2文件) | Suite 5 通过 | `fd707cb` |
| **C8** | P2 | 50ms 合并 UI 刷新 + 右侧 3-Tab 全量看板 + MD/CSV/JSON 固件对照报告导出 | `D-H03(UI), D-H13` | Done | ~950L (2文件) | **Gate 3 主机升级完备** | `1615a58` |
| **UX** | P2+ | Pre-C10 用户体验全量打磨 `UX-01..UX-20`（布局/快捷键/防误触/可读性） | — | Done | ~450L | 体验验收通过 | `94330df` |
| **C9** | P3 | *（可选）* 自定义 HEX / 寄存器块主动探测台 (`CustomProbeControl.cs`) | `D-H14` | Skipped (用户确认跳过) | ~450L | Suite 4+5 通过 | — |
| **C10** | P4 | 全量 5 套件回归、同步 `BMS测试工具使用说明书.md`、台架实机验收与发版 | `D-C11` | Done | 文档 | **Gate 4 发版签字** | *本次提交* |

---

## 1. 定位、全项目基线盘点、目标、反目标与全局术语表

### 1.1 源码与协议规范基线

| 资产文件 | 规模 / 页数 | 职责与核心现状 |
| :--- | :---: | :--- |
| [BmsDataModel.cs](../BmsDataModel.cs) | 465 L | 12 模拟量 + 6 状态 + 9 告警 + 8 保护 + INI 7 项持久化；主从共用单模型，无单体数组/多温/身份串/原始寄存器快照。 |
| [BmsProtocols.cs](../BmsProtocols.cs) | 4,403 L | 6 协议主从编解码 + `InverterDetector` + `FrameAnatomyInspector` 全堆于单文件；`TryDecodeMasterResponse` 缺请求上下文。 |
| [SerialCommManager.cs](../SerialCommManager.cs) | 1,313 L | 单后台线程串口引擎，主从共用 614 行 `WorkerLoop`；热插拔限时关闭思路较好，但解帧、事件同步与主机时延存在高危缺陷。 |
| [MainForm.cs](../MainForm.cs) | 3,063 L | `1200×740`（`MinimumSize 1060×640`）WinForms 窗体；左半区参数与标志位，右半区日志监视器。 |
| [build.bat](../build.bat) | 22 L | 调用 `.NET 4.0 csc.exe` 编译单文件 `.exe`；**P0 缺陷**：失败后 `echo` 将 `%ERRORLEVEL%` 冲刷为 `0`。 |
| [bms_default_config.ini](../bms_default_config.ini) / [说明书](../BMS测试工具使用说明书.md) | 8 L / 314 L | 7 项配置持久化；说明书存在量纲笔误、遗漏主机圣阳/JBD 与未兑现的 3s 失联标黄/全清恢复使能。 |
| **6 份协议规范 PDF** | **共 109 页** | **Pylontech V3.6**（**31p，完整 Ch.1–Ch.5**）、CVTE V1.3/1.4（13p）、Growatt Rev 2.01（15p）、Voltronic 20201208（6p）、圣阳 V1.30（11p）、JBD 通用规范（33p）。 |

### 1.2 现有功能健康度矩阵

| 功能域 | 现有功能清单 | 当前实盘状态 |
| :--- | :--- | :--- |
| **从机模拟（Priority 1）** | 6 协议应答与跨协议防串线白名单；24V(3KU/8S)/48V(6KU/16S) 与串数解耦；纯协议首帧自适应；全 ID/单 ID 过滤；4 项故障注入（断线/错校验/延时/压差）；协议置灰；失焦/Enter/Ctrl+S 校验与 Esc 回滚；保护↔使能↔限流联锁；全清恢复 | 主体可用，但存在 JBD `0xFB` MOS 反转（P0）、Growatt `0x10` 握手与 `0x0025 len 5` 拦截（P0）、CVTE 拦截 SN `0x0001..10`（P0）、双流解帧 `0x7E` 删头与 JBD 250ms 死代码（P0）及 15+ 项 P1 边界缺陷。 |
| **主机轮询（Priority 2）** | 100~2000ms 周期/单步轮询、暂停恢复、在线从机扫描弹窗、只读面板回显、3.0s 失联提示 | 不可用于客户电池抓包：时延恒 `0ms`、无事务绑定、未收字段刷 `6KU` 假默认值、扫描假阳性、多协议丢字段/互踩错解。 |
| **公共与诊断工具** | USB-485 热插拔清理、5000 行视口保持、高亮/过滤/导出、双击【报文深度解剖器】、INI 持久化 | 过滤直接丢原始包、时间戳无毫秒、解剖器存在协议劫持（Growatt 首帧被标成 Voltronic）与起址误判。 |

### 1.3 显式反目标（Explicit Non-Goals）
1. 不迁 `.NET 6+`，不引入 NuGet 或外部 DLL，严守 `build.bat` 编译单文件 `.exe`（`< 500 KB`）。
2. 不对稳定运行中的从机代码做大爆炸重写，先建自动化回归护栏再按卡精准修复。
3. 不在未经拍板下破坏 `3KU / 6KU / UPS1-3K` 已实测依赖的历史行为（严格遵守 `H1–H9`）。
4. 不做网络同步、复杂波形绘图或破坏 `1060×640` 从机操作布局的重型改版。

### 1.4 全局唯一术语表（Canonical Glossary）

| 术语 | 唯一含义 |
| :--- | :--- |
| `CVTE` / `GROWATT` / `VOLTRONIC` / `PYLONTECH` / `SHENGYANG` / `JBD` | 六大通信协议唯一标准标识（代码内部 `LIB_MODBUS` 统一对外呈现 `SHENGYANG`）。 |
| `SlaveSimulator` / `MasterPoller` | 两种互斥工作模式：从机模拟（响应逆变器）与主机轮询（主动采集真实电池包）。 |
| `RTT_total` / `T_first_raw` / `T_turnaround_est` / `T_frame` | 四维时延：总往返时间、TX 发出至首字节到达、扣减 TX 理论线上传输后的电池响应估算、首字节至末字节传输耗时。 |
| `CaptureRecord` | 主机单次事务或总线杂包的零丢失结构化抓包记录（含毫秒时间戳、TX/RX 原始字节、4 维时延、捕获时协议与上下文）。 |
| `MasterTelemetrySnapshot` | 主机专属只读遥测快照，与从机 `BmsDataModel` 物理隔离，每字段携带 `HasValue`、数组与原始寄存器/位图快照。 |

---

## 2. 去重缺陷总账（45 项统一编号）与 6 协议 PDF 终审裁决表

### 2.1 Priority 1：从机模拟 PDF 合规缺陷账（`D-S01 ~ D-S20`）

| 编号 | 级别 | 协议 | 缺陷摘要（PDF 实证 vs 源码位置） | 归属卡 |
| :--- | :---: | :--- | :--- | :---: |
| **D-S01** | **P0** | CVTE | `0x0001~0x0010`（32B SN，PDF p.5–6）被白名单拦截且未实现（`BmsProtocols.cs:L243-L249`） | C3a |
| **D-S02** | **P1** | CVTE | `0x0022` 电流缺 `[-32768,32767]` 钳位，超 `±327.67A` 符号翻转（`L339`） | C3a |
| **D-S03** | **P1** | CVTE | `0x0028 Bit6` 伪造为 `WarnLowCapacity`（PDF p.10 `Bit6..15` 全预留，`L376`，见 `H5`） | C3a |
| **D-S04** | **P1** | CVTE | 缺 `0x10` 写支持（`0x00C8` 切从机缓存/OTA，PDF p.4/12）；白名单误拦 `0x0030` 单读、`0x0011..1F` 跨段与 `0x0060 len 10`（`L231-L248`，守 `H6`） | C3a |
| **D-S05** | **P2** | CVTE | 未接 NTC `0x0069~0x006E` 应填 `0x0000`（`0x0064=4`）、`0x0035` 与 `0x0066` 温差矛盾、ID `0x01~0x0F` 未约束（`L251,L433,L463`） | C3a |
| **D-S06** | **P0** | GROWATT | **Rev 1.24/2.01 `0x10` 握手帧**（`01 10 00 13 00 01 02 00 00 CRC` -> 8B ACK）被完全丢弃（PDF p.2/5–6；`L594-L602`） | C3a |
| **D-S07** | **P0** | GROWATT | 白名单把 `0x0015~0x0029` 限死 `regCount<=2`，阻断 Rev 2.01 `0x0025~0x0029`（5 寄存器单体极值+串数）（`L608`，守 `H6`） | C3a |
| **D-S08** | **P1** | GROWATT | `0x0010`/`0x0017` 电流缺 `±32767` 钳位致符号翻转（`L675,L719`） | C3a |
| **D-S09** | **P1** | GROWATT | 仅勾 `WarnVoltDiff` 时置 `0x0014 Bit10` 而 `0x0013 Bit2 (ErrorValid)` 为 `0`（PDF p.10；`L686,L709`，见 `H8`） | C3a |
| **D-S10** | **P1/P2** | GROWATT | 子段读取（`0x0002~0F`/`0x0070`/`0x0072~80`/Pack2 `0x0031~52`）未开放 + `0x0018` 缺 `-127..127℃` 钳位（`L606-L611,L723`，守 `H6`） | C3a |
| **D-S11** | **P1** | VOLTRONIC | 白名单拦截 `0x0003..06`（FW/HW 版）、`0x0011 len 17..20`、`0x0010` 合并读、`0x0075..76`（Run time to empty，PDF p.3–6；`L999-L1010`） | C3a |
| **D-S12** | **P1** | VOLTRONIC | 不存在电芯/探头在 `0x0041..4A`/`0x0051..55` 未返回 `0x0000`（PDF p.4–5 脚注；`0x0026..2F` 见 `H7` 防 `-273.1℃`） | C3a |
| **D-S13** | **P1/P2** | VOLTRONIC | 未约束 ID `1~16`、缺 `0x10` 写支持及 `0x00F0` 系统故障态（仅限合法 Voltronic 请求，不破坏 `H6` 56 故障隔离，`L996-L1123`） | C3a |
| **D-S14** | **P0（已解锁）** | PYLONTECH | **V3.6 Ch.3 已实锤**：`92H` 混入 `63H` 少 `CommandVal` 前缀且 `MaxDis` 应有符号负值/Bit4 强充2/Bit3 满充；`42H` 应为 `1mAh`+24b `>65.535Ah`+`INFOFLAG` 且无尾随 SOC；`44H` 应含 `DATAFLAG`+`DisCurr`+`Status1..5(+opt Status6)`（`L1499-L1621`） | C3b |
| **D-S15** | **P1** | PYLONTECH | 未校验 RX `LCHKSUM`/`LENID` 与 `VER`（硬编码回 `~20`）；`64H` 误回 `"00"`（V3.6 p.31 应为 `0000` 空 INFO）；未知 `CID2` 误回 `RTN=00`（应回 `04H`，`L1350-L1696`） | C3b |
| **D-S16** | **P1** | PYLONTECH | `62H` 将 `WarnVoltDiff` 错置入 `warn2 Bit7`（V3.6 p.28 为**温差一致性**告警，必删！`L1469`）；`61H 0.01A` 与 `62H` OV/UV 别名依 `H1/H2` 保留 | C3b |
| **D-S17** | **P1/P2** | PYLONTECH | 单 ID 默认 `SpecificId=1` 拒收 `0x02`/`0x12`，`ReplyAllIds` 未拒 `0x00`/`0xFF`（`H4`）；`60H` 空格填充应为 `0x00` NUL 填充、`61H` 模块号不应为非法 `"0001"`（`L1361-L1447`） | C3b |
| **D-S18** | **P2** | SHENGYANG | 异常码混淆（`regCount==0`/错长帧应回 `0x03` 非法数据操作而非 `0x02/0x01`，PDF p.7–8）；无符号上限 `65535` 撞 `0xFFFF`（应钳 `65534`），温度缺 `-40..120℃` 钳位（`L2151-L2326`） | C3b |
| **D-S19** | **P0** | JBD | **`0x5A 0xFB`（控 MOS）`YY=0x00` 反转充/放电 MOS！** 规范 `YY=0x00` 放电、`0x01` 充电、`0x03` 预放、`0x0A` 全部（PDF p.10–11），代码误按旧 `0xE1` 掩码反转（`L2882-L2890`） | C3b |
| **D-S20** | **P1/P2** | JBD | `0xFA` 写参数未查 `_inFactoryMode`（不回 `0x81`）且截断载荷仍回 `0x00`；`0x03 Bit12` 误用 `&&` 应为 `\|\|`；`CALLBACK_ID` 遇 `0xDD` 截断（须校验 `0xDD` 是否为下帧合法头）；`0xFA` Param 29/30/倍率/25 溢出；`0xF6` 硬编码 15S（`L116,L2603,L2732,L2825-L3013`） | C3b |

### 2.2 Priority 1：公共底座、从机解帧与 UI 缺陷账（`D-C01 ~ D-C11`）

| 编号 | 级别 | 位置 | 缺陷摘要 | 归属卡 |
| :--- | :---: | :--- | :--- | :---: |
| **D-C01** | **P0** | `build.bat:L18-22` | 编译失败后 `echo [ERROR]` 将 `%ERRORLEVEL%` 冲刷为 `0`，导致门禁永远假通过 | C1 |
| **D-C02** | **P0** | `SerialCommManager.cs:L490-507, L849-873` | 从机双流解帧器遇含 `0x7E` 分片二进制帧零等待删除前方合法帧头 | C2 |
| **D-C03** | **P0** | `SerialCommManager.cs:L880-890` | 从机 JBD 250ms 分片保护被 `L885` (`>=35ms`) 遮蔽成死代码，慢分片 JBD 帧在 35ms 提前截断 | C2 |
| **D-C04** | **P1** | `SerialCommManager.cs:L787-804` | 从机 Modbus 解帧遗漏 `0x06`/`0x10` 写帧，无法即时切帧导致粘包 | C2 |
| **D-C05** | **P1** | `MainForm.cs:L778-788` | 用户切动 `cboCellDelta` 后选回 `20mV` 写入 `20` 而非 `0`，导致压差告警自动注 `240mV` 永久失效（加 `自动(20/240mV)`=0） | C4 |
| **D-C06** | **P1** | `MainForm.cs:L1301-1676` | 【全清恢复】漏恢复充放使能位；保护态提交正限流致 UI↔Wire 不同步；锁内操作 UI；`ValidateNumeric` 缺条件 `CV>Cutoff`（`H9`）、`Ctrl+S` 绕校验、小数精度与 `InvariantCulture` | C4 |
| **D-C07** | **P1** | `SerialCommManager.cs:L816-976` | JBD 无回调请求无故多等 15~31ms；故障注入延时经 15.6ms 滴答膨胀 ~1.56× 且阻塞单线程造成 FIFO 堆积 | C2 |
| **D-C08** | **P1** | `BmsProtocols.cs:L3219-3382` / `MainForm.cs:L2670-2697` | `InverterDetector._latchedModel` 跨协议不重置；Voltronic `0x0040/50/01` 误切 CVTE/Growatt；AutoAdapt 异步回调顶掉手动切换并覆写 INI | C2 |
| **D-C09** | **P1** | `SerialCommManager.cs:L956-957` | 单 ID 过滤 `[忽略]` 日志被 `det.RawSignature` 吞没 | C2 |
| **D-C10** | **P1/P2** | `SerialCommManager.cs:L179-351, L1299-1309` / `MainForm.cs:L2990-3047` | `Open()` 未清 FIFO；20+ 处事件无快照存关窗 NRE；`L1302` 误把 UI `InvalidOperationException` 当串口拔出强断；计数器/属性缺 `Interlocked`/`volatile`；`OnResize` 锁死分割条；15 处 `Font` 未释放；状态栏写死 `8-N-1` | C2/C4 |
| **D-C11** | **P2** | `BMS测试工具使用说明书.md` / `MainForm.cs:L2944-2952` | 说明书量纲笔误、遗漏主机圣阳/JBD；状态栏未实现 3.0s 失联标黄 | C10 |

### 2.3 Priority 2：主机轮询与报文解剖器缺陷账（`D-H01 ~ D-H14`）

| 编号 | 级别 | 范围 | 缺陷与缺口摘要 | 归属卡 |
| :--- | :---: | :--- | :--- | :---: |
| **D-H01** | **P0** | 模型与切换 | 物理隔离 `_slaveModel` vs `_masterSnapshot`（每字段带 `HasValue`/单体数组/多温/身份串/原始寄存器与位图）；根治假默认值与切回从机抹参数 | C5 |
| **D-H02** | **P0** | 轮询与时延 | 废除 `swIdle` 假 `0ms` 与盲发；建 `MasterPollingEngine` 事务状态机 + `ISerialTransport` + 短超时阻塞 `Read()` + 4 维时延 + `8N1/8E1/8O1` | C5 |
| **D-H03** | **P0** | Raw 抓包流 | 有界 `20,000` 条 `CaptureRecord` 环形库（坏包/短包/异常帧/杂包全留痕、毫秒时间戳）、非破坏性过滤 + `50ms` UI 合并刷新 Timer | C5/C8 |
| **D-H04** | **P0** | 在线扫描器 | 校验回包 ID/RTN、剔除回显假阳性、按协议定制地址集（JBD 仅探单次不报 16 台、Pylon 探 `0x12..72`/`0x02..0F`）、修取消竞态 | C5/C6b |
| **D-H05** | **P0** | Pylon 主机 TX | `60H–64H` 改发 `LENGTH=0000` 与有效主机 `ADR`（`0x12..72` / 兼容 `0x02`），摆脱默认非法 `0x01` | C6b |
| **D-H06** | **P0** | Pylon 主机 RX | 上下文绑定解包：根治 `61H↔42H` 与 `60H↔61H` 碰撞、修 `44H` 误清 `62H` 保护、修 `INFOFLAG!=00` 错位、修 `42H 1mAh`+24b 容量与 `SOC` 覆写、补全 `61H` 26 项与 `60H/42H/47H/51H/93H/96H` | C6b |
| **D-H07** | **P0** | Voltronic 主机 | 补轮询 `0x0025..2F` 温度与 `0x0001..06`/`0x0010..24`/`0x0075..76`；上下文分发根除 `regCount==10` 碰撞；修 `0x0070 len 3` 丢 Cutoff/MaxChgI；支持 `0xC000` 兼容与 `0x83/0x90/0xF0` | C6a |
| **D-H08** | **P1** | JBD 主机 | 消耗尾随 `CALLBACK_ID`；**真实解析 `0x04` 全串单体电压**；补轮询 `0x05/0xAA/0xFA/0x00`；补 `0x03` 全部字段与无告警尾清旧 `Warn*`；修正 `0x84` 文案 | C6b |
| **D-H09** | **P0** | Shengyang 主机 | 无符号过滤 `0xFFFF`（有符号标注 `-0.01A/-0.1℃` 碰撞）；按 `*` 动态解析 `0x11` 并纳入轮询；补全 `0x1004/100D/100E/1010..1012/1015` 与 `0x1007 Bit1/8/9/12` | C6a |
| **D-H10** | **P1** | CVTE 主机 | 上下文绑定 + 标准/全量轮询（`0x0001..1F`/`0x002D..36`/`0x0040..5A`/`0x0060..6E`）、解析 `0x10` 与 `0x83/0x90`、透出完整位图 | C6a |
| **D-H11** | **P1** | Growatt 主机 | 支持 `0x10` 握手 + 标准/全量轮询（`0x0001..0F`/`0x0024..29`/`0x0071..80`）、上下文绑定、解析 `0x001C/1D/1F/22 Bit14..15` 与异常帧 | C6a |
| **D-H12** | **P1** | 解剖器重构 | 拆出 `ProtocolDissector`：消除 Growatt 8B→Voltronic 与 CVTE `0x0011`→Voltronic 劫持；直读 `CaptureRecord` + 配对 TX 起址；支持 `0x10`、Pylon `INFO`/`LCHKSUM`/`RTN`、6 协议位域展开、修 JBD `0x06/0x07/0x84` | C7 |
| **D-H13** | **P1** | 看板与报告导出 | 右半区 3-Tab（`实时抓包流` / `电池全量看板`[时延 Min/Avg/Max/P95 + 身份 + 单体表 + 多温表 + 原始寄存器/位图全表] / `自定义探测`）+ 一键导出 MD/CSV/零依赖 JSON | C8 |
| **D-H14** | **P2/选** | 自定义探测台 | 任意 HEX（可选自动补校验）或 Modbus 功能码+起址+长度探测 + 多尺度试解（`÷10/÷100/÷1000/0.1K/ASCII/Bitmask`） | C9 |

### 2.4 六大协议 PDF 字节级终审裁决表（执行卡直接引用，无需重查 PDF）

| 协议 | 核心规范与关键字节布局终审结论 |
| :--- | :--- |
| **PYLONTECH V3.6 (31p 全本)** | • **帧头/校验**：`VER=20H, CID1=46H`，须同时校验 `LCHKSUM` 与 `CHKSUM`；`ADR` 保留 `0x00/0xFF`，单组 `0x02..0x11`，多组 `0x0n + 0x10*m`（`0x12..0x7F`）；`60H–64H` TX `LENGTH=0000` 并兼容 `0x02` 与 `0x12..0x72`。`RTN` 错码：`01` VER、`02` CHKSUM、`03` LCHKSUM、`04` CID2、`05` 格式、`06` 数据无效、`90` ADR、`91` 内部通信错。<br>• **`61H` (p.25–27)**：26 项 / 49B / 98 hex，**系统电流严格 `0.01A` (`Accuracy=2`, 有符号)**，不支持项填 `0xFF`。<br>• **`62H` (p.28–29)**：4B (`Alarm1/Alarm2/Protect1/Protect2`)，`Alarm2 Bit7`=单芯温差一致性、`Bit4`=内部通信错。<br>• **`63H` (p.29–30)**：9B / 18 hex (`D012`)，`MaxDisI` 在 V3.6 p.30 例程为有符号负值 `FDEE=-53.0A`（6KU 从机保留无符号正值，主机用 `Abs((short))/10.0`），`Status` `Bit7` ChgEn/`Bit6` DisEn/`Bit5` ForceChg/`Bit4` FullChgReq。<br>• **`64H` / `4FH` / `51H` / `93H` / `96H`**：`64H`/`4FH` RX `LENGTH=0000`；`51H` `BatName(10B,0x00填充)+SwVer(2B)+MfgName(20B)`；`93H` `CmdVal(1B)+SN(16B)`；`96H` `CmdVal(1B)+MfgVer(2B)+MainlineVer(3B)`。<br>• **`42H` (p.13–15)**：TX `LENID=02H, INFO=ADR`；RX `INFOFLAG(1B: b4=开关,b0=告警) + CmdVal(1B) + M + M×CellV(2B,1mV) + N + N×Temp(2B,0.1K) + Curr(2B有符号,0.1A) + ModV(2B,1mV) + RemCap1(2B,1mAh; >65Ah填FFFF) + UserDef(1B: 02或04) + TotCap1(2B,1mAh; >65Ah填FFFF) + Cycles(2B) + [UserDef==04时: RemCap2(3B u24,1mAh) + TotCap2(3B u24,1mAh)]`，**无尾随 SOC 字节**。<br>• **`44H` (p.17–19)**：RX `DATAFLAG(1B) + CmdVal(1B) + M + M×CellAlarm + N + N×TempAlarm + ChgCurr + ModVolt + DisCurr + Status1..5(5B) + [可选Status6(1B)]`；`Status1`(`b7` ModUV/`b6` ChgOT/`b5` DisOT/`b4` DOC/`b2` COC/`b1` CellUV/`b0` ModOV)、`Status2`(`b3` ModPwr/`b2` DisMOS/`b1` ChgMOS/`b0` PreMOS)、`Status3`(`b7` EffChg/`b6` EffDis/`b5` Heater/`b3` Full/`b0` Buzzer)、`Status4/5`(Cell 1..16 故障)。<br>• **`92H` (p.20–21)**：RX `LENID=14H` (10B，无 `INFOFLAG`)：`CmdVal(1B) + CV(1mV) + Cutoff(1mV) + MaxChgI(0.1A) + MaxDisI(2B有符号负值,0.1A) + Status(1B: b7=ChgEn, b6=DisEn, b5=ForceChg1, b4=ForceChg2, b3=FullChgReq)`。<br>• **`47H` (p.16–17)**：TX `LENID=00`，RX `INFOFLAG(1B) + 12×2B` 保护阈值（充/放限流为 `0.1A` 有符号）。 |
| **CVTE V1.3/1.4** | `0x0001..10` SN(32B, 无效 `0x0000`)、`0x0011..1F` (`"CVTE_COM"`)、`0x0020..36`（`10mV`/`10mA`/`1℃`/`10mAh`）、`0x0040..5A`（26 串 `1mV`）、`0x0060..6E`（`1℃`）、`0x0080..C8`（`0x10` 写）；`0x0028 Bit6..15` 预留；ID `0x01~0x0F`。 |
| **GROWATT Rev 2.01** | `0x10` 握手（`01 10 00 13 00 01 02 00 00 CRC` -> 8B ACK）、`0x0001..0F`、`0x0010..29`（`10mV`/`10mA`/`10mAh`/`1℃` `-127..127`）、`0x0031..52` 并联 Pack 2、`0x0070..90`（`1mV` 电芯）、`0x0022 Bit14..15` 电池化学类型。 |
| **VOLTRONIC 20201208** | 4B 响应头 `[ID][03][RegCntH][RegCntL]`；`0x0001..06`、`0x0010..24`（`0.1V` 单体）、`0x0025..2F`（`0.1K` 温度）、`0x0030..35`、`0x0040..55`、`0x0060..69`（`00/01/02/F0`）、`0x0070..74`（字面 `0x00C0`，主机兼容 `0xC000`）、`0x0075..76`（Run time to empty, 4B `S`）。 |
| **SHENGYANG V1.30** | 地址 `0..15`；`0x04` (`0x1000..1016`)；`0x11` `*` 分隔变长 1..15B Model + 2B SW + 2B HW + 20B SN；`0x1005/06/07` 实证 `Byte0=LSB, Byte1=MSB`；`0xFFFF` 无效哨兵（无符号过滤，有符号标注 `-0.01A/-0.1℃` 碰撞）；异常码 `0x01/0x02/0x03`。 |
| **JBD V12** | `0x03`（`23+2N` + 可选 9B 尾，`FET Bit7=1` 切 `100mA/100mAh`，保护/告警 Bit0..15）、`0x04`（`1mV`）、`0x05`、`0xAA`（24B）、`0xFA`（先厂测 `0x5A 0x00 0x02 0x56 0x78`）、`0xFB`（`YY=00` 放/`01` 充/`03` 预放/`0A` 全，`XX=00` 开/`01` 关）、`0xF6/0x0A/0x0B/0x06..08/0xFC/0x00`、`CALLBACK_ID`（`0x77` 后 0..4B）、错码 `0x84`=修改工厂密码失败。 |

---

## 3. 已冻结决策锚点（`Q1–Q7`）与现网兼容规则（`H1–H9`）

### 3.1 核心架构与范围决策（`Q1 ~ Q7` — 全部已拍板）

| 锚点 | 核心决策结论 | 拍板状态 |
| :--- | :--- | :---: |
| **Q1 模块化拆分** | 严守 `.NET 4.0 / C# 5.0` 单 `.exe`；Phase 1 在现有文件精准修从机；Phase 2 起新增与拆出能力按单一职责拆为 `<=600L` 独立 `.cs` 文件并入 `build.bat`。 | `[x] 用户已拍板：方案 A` |
| **Q2 主机升级范围** | 锁定 **`Tier 1 + Tier 2`（`C5–C8`）** 为必选主线；`Tier 3`（`C9` 自定义探测台）保留为独立可选尾卡，过 Gate 3 后按需开启。 | `[x] 用户已拍板：方案 A` |
| **Q3 UI 布局演进** | 从机模式保持简洁零视觉退化（仅补压差自动档与记住分割条）；主机模式右半区升级为多 Tab 看板，顶部增 `8N1/8E1/8O1`、`ID 0~247`、`标准/全量` 与 `导出报告`。 | `[x] 用户已拍板：方案 A` |
| **Q4 时延与抓包策略** | 短超时（`10ms`）阻塞 `port.Read()` + 会话级配对 `timeBeginPeriod(1)`；输出 `RTT_total`/`T_first_raw`/`T_turnaround_est`/`T_frame`；`20,000` 条环形库 + `50ms` UI 合并刷新 + MD/CSV/零依赖 JSON 导出。 | `[x] 用户已拍板：方案 A` |
| **Q5 兼容 vs 严格 PDF** | 实机兼容优先，明确缺陷必修：默认保留 `H1/H2/H5/H6/H7` 已验证 3KU/6KU 兼容特性，立即修复无争议 BUG（`J-S1`/`G-S1`/`C-S1`/`P-S6 warn2 Bit7` 等）。 | `[x] 用户已拍板：方案 A` |
| **Q6 Commit 规范** | 延续本仓 `[type][YYYYMMDD] - <中文摘要>`，通过 `git commit -F <file>` 附加 `Card:` / `Why:` / `Verify:` 三行尾标，严禁 `--no-verify`。 | `[x] 用户已拍板：方案 A` |
| **Q7 Pylontech Ch.3 门禁** | 用户已补充完整 31 页 Pylontech V3.6 PDF，**Ch.3（`42H/44H/47H/4FH/51H/92H/93H/96H`）已解锁**，纳入 `C3b` 与 `C6b` 一次对齐。 | `[x] 已解锁（V3.6 PDF 到位）` |

### 3.2 现网兼容与涟漪效应冻结规则（`H1 ~ H9`）

| 编号 | 差异点与历史实证 | 冻结执行规则 |
| :--- | :--- | :--- |
| **H1** | Pylontech `61H` 电流：`0.01A`（V3.6 p.25 `Accuracy=2` & `b337a12`）vs 旧版红字 `0.1A` | **用户明示不用管红字**：从机与主机严格按 **`0.01A`** 解析，消除一切二义性。 |
| **H2** | Pylontech `62H` OV/UV 别名（`71ef7a2`）vs `warn2 Bit7` | **保留** `0x80\|0x20` 与 `0x40\|0x10` 兼容 3KU+6KU；**必删** `WarnVoltDiff -> warn2 \|= 0x80` 错映射。 |
| **H3** | Pylontech Ch.3 规范依据 | 已由 31 页 V3.6 PDF 完整解锁（见 §2.4）。 |
| **H4** | Pylontech `SpecificId (1..15)` 拒收 `0x02`/`0x12` | 拒绝保留地址 `0x00/0xFF`；`ReplyAllIds` 兼容 `0x02` 与 `0x12..72`；单 ID 模式支持标准组映射或直接 Hex ADR。 |
| **H5** | `3c0033d` 解耦与 CVTE `0x0028 Bit6` | **保留** `3c0033d` 两处刻意解耦；**移除** CVTE 伪造 `0x0028 Bit6` 并在从机置灰 `chkWarnLowCap`。 |
| **H6** | 跨协议白名单防串线（保 Fault 56 通信失联，`9ba54db`） | 放开 CVTE/Growatt/Voltronic 合法寄存器时严守互斥排除（Growatt 排除 CVTE `0x0020 len 12/13` 与 Voltronic `0x0040 len 11`/`0x0050 len 6`；CVTE `0x0001..10` 末址 `<=0x0010` 排除 Growatt `len 35`）。 |
| **H7** | Voltronic `0x0026..2F` 填 `0` 变 `-273.1℃`；`0x0074` `0x00C0` vs `0xC000` | `0x0041..4A`/`0x0051..55` 空位清 `0x0000`；`0x0026..2F` 保持 `0x0025=10` 防 6KU 误报 `-273.1℃`；从机 `0x0074` 保 `0x00C0`，主机自动兼容 `0xC000`。 |
| **H8** | Growatt `WarnVoltDiff` 置 `0x0014 Bit10` 时 `0x0013 Bit2` 为 0 | 只要 `err != 0` 即置 `0x0013 Bit2=1`，保证状态字与错误字语义一致。 |
| **H9** | `CV > Cutoff` 校验与 INI 向后兼容 | 仅当 `numCutoffVolt.Enabled == true`（Pylontech/Voltronic）时强制校验 `CV > Cutoff`；INI 保持 7 个旧键 100% 兼容。 |

---

## 4. 目标架构、模块边界与故障降级防线

### 4.1 单向依赖拓扑（Single-EXE `.NET 4.0 / C# 5.0`）

```mermaid
flowchart TD
    M["数据层: BmsDataModel + MasterCaptureModels"]
    V["校验层: ParameterValidator"]
    P["协议层: BmsProtocols + MasterModbusCodecs + MasterPylonJbdCodecs + ProtocolRegisterMaps"]
    D["诊断层: ProtocolDissector + CaptureReportExporter"]
    C["通信层: ISerialTransport + SerialCommManager + MasterPollingEngine"]
    U["界面层: MainForm + MasterDashboardControl + CustomProbeControl"]

    M --> V
    M --> P
    P --> D
    M --> D
    M --> C
    P --> C
    V --> U
    C --> U
    D --> U
```

### 4.2 规划源码文件映射表（均由 `build.bat` 编译入单一 `.exe`）

| 文件路径 | 归属卡 | 物理行上限 | 职责边界 |
| :--- | :---: | :---: | :--- |
| `BmsDataModel.cs` / `BmsProtocols.cs` / `SerialCommManager.cs` / `MainForm.cs` | C1–C4 | 存量逐卡瘦身 | 保留从机稳定底座，仅修复缺陷并摘除解剖器与校验逻辑 |
| `ParameterValidator.cs` | C1/C4 | `<= 250L` | 纯函数数值范围、`CV > Cutoff` 与保护↔限流联锁校验 |
| `MasterCaptureModels.cs` | C5 | `<= 450L` | `MasterTelemetrySnapshot`、`PollTransaction`、`CaptureRecord` 与时延统计器 |
| `MasterPollingEngine.cs` | C5 | `<= 600L` | `ISerialTransport`、半双工事务状态机、阻塞读 + 4 维时延测量与智能扫描器 |
| `MasterModbusCodecs.cs` / `MasterPylonJbdCodecs.cs` | C6a/C6b | 各 `<= 550L` | 上下文绑定主机请求构造与全字段解码（含标准/全量两档） |
| `ProtocolRegisterMaps.cs` / `ProtocolDissector.cs` | C7 | 各 `<= 600L` | 6 协议寄存器/命令静态字典与上下文感知报文解剖器（从 `BmsProtocols.cs` 迁出） |
| `MasterDashboardControl.cs` / `CaptureReportExporter.cs` | C8 | 各 `<= 550L` | `DoubleBuffered` 实时全量看板控件与 MD/CSV/零依赖 JSON 导出器 |
| `CustomProbeControl.cs` *(可选)* | C9 | `<= 450L` | Tier 3 自定义 HEX/寄存器块探测与多尺度试解面板 |

### 4.3 故障场景与降级防线矩阵

| 故障场景 | 触发条件 | 系统防线与降级策略 |
| :--- | :--- | :--- |
| **USB-485 热插拔 / 串口失效** | 运行中拔线或端口丢失 | `_lifecycleLock` 原子递增 `_sessionId`，`SafeClosePortBounded` 限时非阻塞清理并释放 `timeEndPeriod(1)`，不把 UI `BeginInvoke` 异常误判为串口断开。 |
| **半帧 / 尾噪 / 跨协议碰撞** | 低波特率分包、`0x7E` 嵌于二进制、RS485 毛刺 | 从机修正 `IsValidPylonCandidate` 与 JBD 250ms 门限顺序；主机所有未命中/坏校验/短字节均入 `CaptureRecord`，零静默丢弃。 |
| **关窗 / 关扫描弹窗竞态** | 后台触发回调瞬间窗体销毁 | 所有事件先取局部委托快照再调用；UI 改用 `50ms` 合并刷新 Timer 队列消费，彻底消灭跨线程 NRE 与 `BeginInvoke` 洪峰。 |
| **高频抓包 OOM / 界面卡顿** | `100ms` 全量轮询长时间抓包 | `CaptureRecord` 环形上限 `20,000` 条，P95 采用 512 点滑动窗，`DataGridView` 开启 `DoubleBuffered` 按 Key 原地更新单元格。 |
| **客户非标帧或异常码** | 电池回 `0x83/0x90`、非零 `RTN` 或未知命令 | 协议解码异常捕获后仍保留原始帧入库标注异常原因，绝不吞包；解码器不以未采集默认值污染 `_masterSnapshot`。 |
| **GDI / 字体句柄泄漏** | 长时间测试或频繁切模式 | 统一缓存字体并在 `OnFormClosing` 释放；停止全部闪烁与合并刷新 Timer。 |

---

## 5. 核心技术与交互变更规格（Delta Specs）

- **5.1 从机与底座修复（C1–C4）**：保持 `IBmsProtocolHandler.TryProcessQuery` 原签名稳定；补齐 `0x06`/`0x10` 从机即时切帧、JBD `0xFB` `YY=0x00/0x01/0x03/0x0A` 精确控制与 `0xFA` 厂测校验、Pylontech V3.6 `60H–64H`/`42H/44H/47H/4FH/51H/92H/93H/96H`、CVTE `0x0001..10`/`0x10`、Growatt `0x10`/`0x0025..29`、Voltronic `0x0003..06`/`0x0075..76`；补齐 `cboCellDelta` 自动档与【全清恢复】同步使能。
- **5.2 主机轮询与解剖升级（C5–C8）**：`MasterPollingEngine` 按事务状态机收发（发帧即记录 `TxStartTicks` 与理论线上传输时长 `TxWireMs`，`10ms` 超时阻塞 `Read()` 捕获首字节与帧结束时刻）；`MasterModbusCodecs`/`MasterPylonJbdCodecs` 支持「标准快速」与「全量采集」双档轮询；`ProtocolDissector` 注入配对 TX 起始地址与协议上下文，消除 8B/4B 头碰撞与文本正则提取污染。
- **5.3 WinForms 交互与 INI 兼容（C4/C8）**：`SlaveSimulator` 独占 `_slaveModel`（切去主机再切回参数零丢失）；`MasterPoller` 独占 `_masterSnapshot` 并以右侧 Tab 容器展示「实时抓包流」与「电池全量看板」（时延统计卡 + 身份 + 逐节电芯 + 多路温度 + 原始寄存器/位图全表）；开放校验位/停止位与目标 ID `0~247`；`bms_default_config.ini` 保持现有 7 键 100% 向后兼容。

---

## 6. 零依赖自动化回归与量化验收矩阵

### 6.1 测试护栏（`tests\BmsSelfTests.cs` + `tests\run_tests.bat`）
使用本机同款 `.NET 4.0 csc.exe` 编译运行，零外部依赖，涵盖 5 套回归套件：
- **Suite 1**：6 协议 PDF 黄金向量（从机编码 + 主机解码逐字节断言）。
- **Suite 2**：串口解帧器对抗测试（`0x7E` 分片、JBD 250ms、4B 分片 `CALLBACK_ID` + 紧邻双帧、噪声 `~`、`0x06/0x10` 与 5B 异常帧）。
- **Suite 3**：主从内存回环（`FakeLoopbackTransport` 驱动 6 协议端到端往返、AutoAdapt 防误切、扫描器准确性）。
- **Suite 4**：事务时延与 Raw 抓包测试（固定延迟/坏包/超时/杂包注入，校验 4 维时延与环形库零丢包）。
- **Suite 5**：解剖器与参数校验联锁回归（8B/4B 消歧、上下文注入、`CV > Cutoff` 条件校验、全清恢复不变量）。

### 6.2 里程碑门禁与量化验收表（`AC-01 ~ AC-12`）

| 门禁 | 触发点 | 核心放行条件 |
| :--- | :---: | :--- |
| **Gate 1 蓝图冻结** | C0 | `Q1–Q7` & `H1–H9` 拍板，`MASTER-PLAN.md` 落盘，基线 Tag `baseline-v1.1-pre-audit` 创建。 |
| **Gate 2 从机零缺陷** | C4 | `build.bat` 退出 `0`；Suites 1/2/3/5 全通过（`AC-01 ~ AC-04` 100% 达标）；从机路径零回归。 |
| **Gate 3 主机升级完备** | C8 | 全 5 套件通过（`AC-05 ~ AC-11` 达标）；6 协议全量采集、4 维时延、看板与报告导出实测无误。 |
| **Gate 4 发版签字** | C10 | 说明书同步、3KU/6KU 逆变器台架从机回测通过 + 真实客户电池主机抓包导出成功（`AC-12`）。 |

| AC 编号 | 验收项 | 硬断言指标 | 门禁 | 验证层 |
| :--- | :--- | :--- | :---: | :---: |
| **AC-01** | 构建与退出码 | `build.bat` 产单 `.exe`（`< 500 KB`），成功退出 `0`，注错必退出非 `0` | Gate 2/3/4 | 自动 |
| **AC-02** | 从机 6 协议合规 | Suite 1 全量从机黄金帧（含 `J-S1`、`G-S1/S2`、`C-S1`、`P-S14..S17`）100% 通过 | Gate 2 | 自动 |
| **AC-03** | 从机解帧抗干扰 | Suite 2 `0x7E` 分片、JBD 250ms、4B 回调、`0x06/0x10`、Fault-56 隔离 100% 通过 | Gate 2 | 自动 |
| **AC-04** | 从机 UI 与联锁 | Suite 5 全清恢复同步使能、保护态不脱节、`CV>Cutoff` 条件拦截、切模式不丢从机参数 | Gate 2 | 自动+手测 |
| **AC-05** | 主机 4 维时延 | 回环注入 50ms 延迟时，`RTT_total` / `T_turnaround_est` 误差 `<= 3ms`，无恒 `0ms` | Gate 3 | 自动+实机 |
| **AC-06** | 主机零假默认值 | 仅收部分帧或异常帧时，未收字段 `HasValue=false` 且 UI 显空/`--`，零残留默认值 | Gate 3 | 自动 |
| **AC-07** | 主机 6 协议全采集 | 6 协议全量轮询均采得单体电压、多路温度、身份信息、原始寄存器/位图及异常帧 | Gate 3 | 自动+实机 |
| **AC-08** | 零丢失 Raw 抓包 | 坏校验/短包/杂包 100% 入 `CaptureRecord`；过滤与关 `显示HEX` 不丢包且双击可解剖 | Gate 3 | 自动 |
| **AC-09** | 从机扫描准确性 | JBD 单包仅报 1 台、回显空载报 0 台、慢包不报幽灵 ID、取消扫描 100% 生效 | Gate 3 | 自动 |
| **AC-10** | 解剖器零劫持 | Suite 5 覆盖 Growatt 8B、CVTE `0x0011`、Voltronic 1-reg、`0x10`、Pylon `INFO` 全通过 | Gate 3 | 自动 |
| **AC-11** | 报告导出与稳态 | 导出 MD/CSV/JSON 含完整 HEX、时延统计与解码表；100ms 轮询 10 分钟无句柄泄漏 | Gate 3/4 | 自动+台架 |
| **AC-12** | 实机台架签字 | 接真实 3KU/6KU 逆变器从机零退化 + 接客户电池抓包导出完整时延与字段报告 | Gate 4 | 实机台架 |

**最小台架实机验收清单**：① 接 3KU/6KU 逆变器验证 Pylontech/CVTE/Growatt/Voltronic 从机通信正常与配错协议 5s 报 Fault 56；② 接真实客户电池运行主机全量轮询并导出报告，核验时延与全寄存器解析。

---

## 7. 分阶段单卡执行计划（`C0 ~ C10`）

```mermaid
flowchart LR
    C0["C0: 冻结蓝图与基线Tag"] --> C1["C1: 构建门禁与测试框架"]
    C1 --> C2["C2: 从机解帧与串口生命周期"]
    C2 --> C3a["C3a: 从机 Modbus 三协议"]
    C3a --> C3b["C3b: 从机 Pylon/圣阳/JBD"]
    C3b --> C4["C4: 从机 UI 与联锁隔离"]
    C4 --> G2{"Gate 2: 从机零缺陷"}
    G2 --> C5["C5: 主机快照与4维时延引擎"]
    C5 --> C6a["C6a: 主机 Modbus 四协议"]
    C6a --> C6b["C6b: 主机 Pylon/JBD 与扫描器"]
    C6b --> C7["C7: ProtocolDissector 重构"]
    C7 --> C8["C8: 看板与报告导出"]
    C8 --> C9["C9(可选): 自定义探测台"]
    C8 --> C10["C10: 全量回归与发版"]
    C9 -.-> C10
```

| 卡号 | 目标与交付物 | 覆盖缺陷 | 预估增量 | 读白名单 | 写白名单 | 退出门禁 & 建议 Commit |
| :--- | :--- | :--- | :---: | :--- | :--- | :--- |
| **C1** | 修 `build.bat` 退出码；建 `tests\BmsSelfTests.cs` + `tests\run_tests.bat`；抽 `ParameterValidator.cs` 与 `TryExtractSlaveFrame` | `D-C01` | ~350L | `build.bat`, `.gitignore`, `SerialCommManager.cs`, `MainForm.cs` | `build.bat`, `.gitignore`, `ParameterValidator.cs`, `SerialCommManager.cs`, `tests\*` | `build.bat` & `run_tests.bat` exit `0`<br>`[test][YYYYMMDD] - 修复构建退出码并建立零依赖自动化测试框架` |
| **C2** | 修 `0x7E` 删头、JBD 250ms 死代码、`0x06/0x10` 从机切帧、延时精度、`InverterDetector` 碰撞与竞态、单 ID 日志、事件快照与 FIFO | `D-C02..C04, C07..C10` | ~320L | `SerialCommManager.cs`, `BmsProtocols.cs`, `MainForm.cs` | `SerialCommManager.cs`, `BmsProtocols.cs(InverterDetector)`, `MainForm.cs(AutoAdapt/生命周期)`, `tests\*` | `build.bat` & `run_tests.bat` (Suites 1–2) exit `0`<br>`[fix][YYYYMMDD] - 修复从机双流解帧、自适应碰撞与串口生命周期缺陷` |
| **C3a** | 从机 CVTE (`0x0001..10`/`0x10`/`0x0028`/`±32767`)、Growatt (`0x10`/`0x0025..29`/Pack2/`Bit2`)、Voltronic (`0x0003..06`/`0x0075..76`/ID/零填) 合规修复 | `D-S01..S13` | ~450L | `docs\MASTER-PLAN.md`, `BmsProtocols.cs`, `MainForm.cs` | `BmsProtocols.cs`, `MainForm.cs(UpdateProtocolControlStates)`, `tests\*` | `build.bat` & `run_tests.bat` (Suites 1,3) exit `0`<br>`[fix][YYYYMMDD] - 修复CVTE/Growatt/Voltronic从机协议合规缺陷` |
| **C3b** | 从机 Pylontech V3.6 (`60H–64H`/`42H`/`44H`/`47H`/`51H`/`92H`/`93H`/`96H`/`LCHKSUM`)、圣阳 (`0x03`/钳位)、JBD (`0xFB` P0 反转/`0xFA`/Bit12/智能 `0xDD`) 修复 | `D-S14..S20` | ~420L | `docs\MASTER-PLAN.md`, `BmsProtocols.cs`, `BmsDataModel.cs` | `BmsProtocols.cs`, `tests\*` | `build.bat` & `run_tests.bat` (Suites 1,3) exit `0`<br>`[fix][YYYYMMDD] - 修复Pylontech V3.6/圣阳/JBD从机协议及0xFB反转缺陷` |
| **C4** | 压差 `自动(20/240mV)`、全清恢复同步使能、保护↔限流同步、`CV>Cutoff` 条件校验、`Ctrl+S`/舍入/`InvariantCulture`、分割条记忆与字体释放 (**过 Gate 2**) | `D-C05, C06, C10(UI)` | ~280L | `BmsDataModel.cs`, `ParameterValidator.cs`, `MainForm.cs` | `BmsDataModel.cs`, `ParameterValidator.cs`, `MainForm.cs`, `tests\*` | `build.bat` & `run_tests.bat` (Suites 1,2,3,5) exit `0`<br>`[fix][YYYYMMDD] - 修复从机UI校验联锁、压差自动档与资源生命周期` |
| **C5** | 建 `MasterCaptureModels.cs` 与 `MasterPollingEngine.cs`：物理隔离 `_masterSnapshot`、阻塞读+`timeBeginPeriod(1)` 4 维时延、20K `CaptureRecord` 与 `ISerialTransport` | `D-H01..H04(核心)` | ~950L | `SerialCommManager.cs`, `BmsDataModel.cs`, `BmsProtocols.cs` | `MasterCaptureModels.cs`, `MasterPollingEngine.cs`, `SerialCommManager.cs`, `build.bat`, `tests\*` | `build.bat` & `run_tests.bat` (Suite 4) exit `0`<br>`[feature][YYYYMMDD] - 实现主机物理隔离快照与高精度4维时延事务引擎` |
| **C6a** | 建 `MasterModbusCodecs.cs`：CVTE / Growatt / Voltronic / 圣阳主机上下文编码与全字段（单体/多温/身份/原值/异常帧）解码 | `D-H07, H09..H11` | ~500L | `docs\MASTER-PLAN.md`, `MasterCaptureModels.cs`, `BmsProtocols.cs` | `MasterModbusCodecs.cs`, `MasterPollingEngine.cs`, `build.bat`, `tests\*` | `build.bat` & `run_tests.bat` (Suites 1,3,4) exit `0`<br>`[feature][YYYYMMDD] - 实现Modbus四协议主机上下文全字段采集解码` |
| **C6b** | 建 `MasterPylonJbdCodecs.cs`：Pylontech V3.6 全指令 + JBD (`0x04` 单体/全 NTC/`0xFA`/`0x05`/`0xAA`) 主机解码 + 智能从机扫描器 | `D-H04..H06, H08` | ~500L | `docs\MASTER-PLAN.md`, `MasterCaptureModels.cs`, `MasterPollingEngine.cs`, `BmsProtocols.cs` | `MasterPylonJbdCodecs.cs`, `MasterPollingEngine.cs`, `build.bat`, `tests\*` | `build.bat` & `run_tests.bat` (Suites 1,3,4) exit `0`<br>`[feature][YYYYMMDD] - 实现Pylontech V3.6/JBD主机全字段解码与精准扫描` |
| **C7** | 拆出 `ProtocolRegisterMaps.cs` + `ProtocolDissector.cs`，修 8B/4B 劫持、上下文起址注入、`0x10` 与 Pylon `INFO` 全展开 | `D-H12` | ~900L | `docs\MASTER-PLAN.md`, `BmsProtocols.cs`, `MasterCaptureModels.cs` | `ProtocolRegisterMaps.cs`, `ProtocolDissector.cs`, `BmsProtocols.cs`, `build.bat`, `tests\*` | `build.bat` & `run_tests.bat` (Suite 5) exit `0`<br>`[refactor][YYYYMMDD] - 独立拆分并重构上下文感知六协议报文解剖器` |
| **C8** | 建 `MasterDashboardControl.cs` + `CaptureReportExporter.cs`：50ms 合并刷新、3-Tab 全量看板、非破坏过滤、MD/CSV/JSON 导出、开放 `8N1/8E1/8O1` 与 ID `0~247` (**过 Gate 3**) | `D-H03(UI), D-H13` | ~950L | `MainForm.cs`, `MasterCaptureModels.cs`, `MasterPollingEngine.cs`, `ProtocolDissector.cs` | `MasterDashboardControl.cs`, `CaptureReportExporter.cs`, `MainForm.cs`, `build.bat`, `tests\*` | `build.bat` & `run_tests.bat` (全 5 套件) exit `0`<br>`[feature][YYYYMMDD] - 新增主机全量遥测看板与固件开发抓包报告导出` |
| **C9** | *（可选）* 建 `CustomProbeControl.cs`：自定义 HEX（自动校验）/ Modbus 寄存器块探测 + 多尺度自动试解 | `D-H14` | ~450L | `MasterPollingEngine.cs`, `ProtocolDissector.cs`, `MainForm.cs` | `CustomProbeControl.cs`, `MainForm.cs`, `build.bat`, `tests\*` | `build.bat` & `run_tests.bat` exit `0`<br>`[feature][YYYYMMDD] - 新增主机自定义HEX与非标寄存器探测台` |
| **C10** | 同步 `BMS测试工具使用说明书.md`、补 3s 失联状态栏标黄、跑全量回归与台架验收 (**过 Gate 4**) | `D-C11` | ~120L | 全部文档与测试结果 | `BMS测试工具使用说明书.md`, `MainForm.cs`, `docs\MASTER-PLAN.md` | `build.bat` & `run_tests.bat` exit `0` + 台架签字<br>`[docs][YYYYMMDD] - 同步使用说明书并完成全量回归发版验收` |

---

## 8. 执行纪律、熔断机制与风险回滚预案

- **会话与审查纪律**：一卡一会话；严格按读/写白名单操作；遵循四步工程流与存量缺陷三级分流；每卡完成必运行 `/turn-audit` 红队抽检，禁止顺手重构无关代码。
- **熔断条件**：单卡超过 30 步、改动超 1,200 行、同一测试连续 3 次失败、上下文发生压缩或遇到越界阻塞时立即停手回报。
- **Commit 纪律**：严格按 `Q6` 格式使用 `git commit -F <file>` 提交，严禁 `--no-verify`；未经用户要求不主动推送远端。

| 风险 | 触发场景 | 预防防线 | 回滚手段 |
| :--- | :--- | :--- | :--- |
| **改主机误伤从机模拟** | 共享解帧或数据模型耦合导致老逆变器断联 | 先过 Gate 2 从机零缺陷；`_slaveModel` 与 `_masterSnapshot` 物理隔离；`TryProcessQuery` 签名不动 | 10 秒切回 `baseline-v1.1-pre-audit` 或 `Gate-2` 里程碑 Tag |
| **C# 5.0 编译/UI 洪峰崩溃** | 误用高版本语法或 `100ms` 高频刷新卡死 | 每卡强制 `build.bat` 编译；UI 走 `50ms` Timer 合并刷新 + `DoubleBuffered` 原地更新 | 回退当卡 Commit，保留前序已验证可运行版本 |
| **USB-485 物理底噪误导判断** | FTDI 默认 16ms 延迟定时器抬高实测 `RTT` | 报告明确拆分 `T_first_raw` / `T_turnaround_est` / `T_frame` 并提示驱动延迟设置 | 无破坏性，纯观测口径标注 |
