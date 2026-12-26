---
name: eplan-mcp-router
description: >-
  用于本机 EPLAN Electric P8 2.9 SP1（2.9.4.14642）电气工程的实时交互读写、
  原理图绘制与审图、R01 工程资料模板与预检、本机 MS Access 部件库检索、
  Data Portal 精确查号、R05 标杆免 C# 蓝图一键出图及 PyMuPDF 视觉门禁验收。
  通过已接入的 eplan MCP 服务（145 个融合工具：135 个实时/安全交互工具 +
  10 个工程流水线工具）驱动本机 EPLAN 2.9 SP1。凡涉及 EPLAN 2.9 工程读写、
  电气出图、部件查号、原理图审图或 PDF 验收时必须先加载本技能。
metadata:
  author: local-custom
  eplan_version: '2.9.4.14642'
  upstream_mcp: asckye/eplan-mcp (ported to net9.0 + net472 + Newtonsoft 6.0.8 + 2.9.4 text-bounds patch)
  upstream_skill_r01: SuperWater925/eplan-engineering-skill (api-kit ported to 2.9.4)
  upstream_skill_v22: jkdodin2003/eplan-electrical-schematic-skill (v2.2.0 2.9 compat, rework & QA gates)
---

# EPLAN Electric P8 2.9 SP1 专属三库融合 MCP 路由与工业制图规范

## 1. 本机接入基线

- **目标软件**：EPLAN Electric P8 2.9 SP1 (x64, `2.9.4.14642`)，授权已实测含 `APIExtension`、`ElectricP8`、`ProPanel`。
- **MCP 服务名**：`eplan`（Stdio 模式，由本机定制版 `eplanmcp.exe` 提供 145 个融合工具，已修补 2.9.4 `PropertyPlacement.GetBoundingBox()` 相对坐标偏移，支持完整 R1–R9 实时防碰撞检查）。
- **三库融合引擎协同**：
  1. **实时交互引擎（135 工具，源自 `asckye/eplan-mcp`）**：当本机 EPLAN 2.9 GUI 打开（并已加载 `EplanMcp.Bridge.Eplan.dll` 插件）或通过 `EplanMcp.Bridge.Offline.exe` 启动无界面桥时，使用 `eplan_session_status`、`eplan_project_*`、`eplan_page_*`、`eplan_device_*`、`eplan_connection_*`、`eplan_page_review`、`eplan_report_*`、`eplan_export_*` 等工具实时读写与单步 `Ctrl+Z` 撤销。
  2. **离线工程流水线引擎（10 个 `eplan_eng_*` 工具，源自 `SuperWater925/eplan-engineering-skill`）**：无需打开 EPLAN GUI 即可独立完成：
     - `eplan_eng_parts_search_mdb`：直接只读检索本机 2.9.4 部件库（默认 `ESS_part001.mdb`，2,933+ 部件）；
     - `eplan_eng_dataportal_match`：联网查官方 EPLAN Data Portal（CN/Global 40+ 品牌 + 2D 宏核验）；
     - `eplan_eng_parts_resolve`：联合本机部件库与 Data Portal 闭环解析物料与 2D 宏（严禁静默降级）；
     - `eplan_eng_catalog_query`：查询内置 40 组品牌针脚预设、37 符号/55 变体速查与 28 初选 BOM；
     - `eplan_eng_r01_template` / `eplan_eng_r01_inspect` / `eplan_eng_r01_compile`：15 表 R01 输入模板、引用预检与免 C# 蓝图编译；
     - `eplan_eng_dsl_build`：调用 2.9.4 原生 `EplanApiLauncher.exe build-project-dsl` 一键按 R05 标杆生成工程；
     - `eplan_eng_verify_all`：独立 API 几何回读、安装板四列清单核验与 PDF 导出；
     - `eplan_eng_pdf_qa`：PyMuPDF 视觉红框审图门禁（叠字/出框/空白/跳转）与旧图 PDF 预提取。
  3. **2.9 实战避坑手册与交付门禁脚本（源自 `jkdodin2003/eplan-electrical-schematic-skill` v2.2.0）**：
     - 专项规范手册（位于本技能 `references/` 目录，按需读取）：
       - `references/eplan-29-compat.md`：EPLAN 2.7–2.9 SP1 API 破坏性差异、自定义 `.fn1` 注入、`11022` 作者名防泄露、`.lck` 过滤；
       - `references/existing-project-rework.md`：已有客户老图改造与双层端子排重构防返工手册；
       - `references/symbol-routing-and-standards.md`：实测 IEC/SPECIAL 符号速查、T 节点菊花链拓扑与 GB 高辨识度相色；
       - `references/layout-aesthetics-and-collision.md`：出版级 A3 黄金分区模板、字号层级与防碰撞回归；
       - `references/verification-and-pitfalls.md`：五重验收闭环与报错码（`001-010/024/025`、`005-018/025/039`、`007-005/009`）自修复字典；
       - `references/pdf-object-verification.md`：器件级 PDF 跳转坐标门禁规范。
     - 独立质检与辅助工具（位于 `<eplan29-mcp>\engineering\scripts\gates\`）：
       - `visual_qa_audit.py`（180 DPI 渲染、碰撞/越框 + PDF Info/XMP 元数据及本机用户名防污染扫描）
       - `page_manifest_gate.py` / `pdf_object_gate.py`（页清单与器件级 PDF 跳转门禁）
       - `make_gb_a3_frame.py`（中文国标 GB/IEC A3 `.fn1` 图框生成器）
       - `query_eplan_docs.py`（零依赖免费官方 EPLAN 文档 RAG 查询）

## 2. 工具选择路由

| 场景 | 优先工具链路 |
| --- | --- |
| 检查 EPLAN 2.9 在线连接状态 | `eplan_session_status` → `eplan_project_list` |
| 查询项目/页/设备/连接/端子/电缆/PLC | `eplan_page_list` / `eplan_device_list` / `eplan_connection_list` / `eplan_circuit_trace` / `eplan_terminal_strip_list` / `eplan_plc_get` |
| 查本机 2.9.4 部件库或官网型号 | `eplan_eng_parts_search_mdb`（不依赖 EPLAN 启动）→ `eplan_eng_dataportal_match` → `eplan_eng_catalog_query` |
| 局部改图、放器件、连线、审图、改字 | `eplan_symbol_search` → `eplan_device_place` / `eplan_connection_create` / `eplan_page_text_replace`（默认预览）→ `eplan_page_review` → `eplan_export_image` |
| 从零建整套工业标准电气工程 | `eplan_eng_r01_template` → `eplan_eng_r01_inspect` → `eplan_eng_parts_resolve` → `eplan_eng_r01_compile` → `eplan_eng_dsl_build` → `eplan_eng_verify_all` → `eplan_eng_pdf_qa` |
| 旧图 PDF 重绘迁移 | `eplan_eng_pdf_qa(mode="extract")` 提取源图清单 → 逐回路重绘/蓝图生成 → `eplan_eng_verify_all` + `eplan_eng_pdf_qa(mode="qa")` |

## 3. 安全模型与工业制图铁律

1. **写入默认只预览（Dry-Run First）**：调用 `eplan_*` 写入工具时，先省略 `dry_run` 或设 `dry_run=true` 向用户展示完整变更清单，确认后再真实写入；真实项目写入受 EPLAN 审批弹窗保护，删除类（Destructive）操作自动先备份。
2. **严禁直接改唯一生产原件**：调用 `eplan_eng_dsl_build` 等离线批量生成工具前，务必在工程副本（`.elk` working copy）上执行。
3. **缺件严禁静默降级手绘**：`eplan_eng_parts_resolve` 与 `eplan_eng_dsl_build` 默认禁止程序化替代宏；遇到退出码 `3`（缺官方 2D 宏）必须暂停询问用户（提供官方 `.ema` / 更换型号 / 明确授权手绘后才可开启 fallback）。
4. **工程师四张账与闭环验收**：出图前拉通供电树、跨页断点（两点点对点、三点以上唯一星源）、电位隔离与端子/电缆账；成图后必须执行 `eplan_page_review` 或 `eplan_eng_verify_all` + `eplan_eng_pdf_qa` 检查叠字、出框、悬空线和原厂错误归零。

## 4. EPLAN 2.9 SP1 已知版本边界

以下为 EPLAN 2023–2026 新增 API，在 2.9 SP1 上会明确返回 `CAPABILITY_MISSING`（不静默破坏数据）：
- 通用反射调用 `eplan_api_try`（请改用 134 个专用结构化工具或 `eplan_action_run`）
- `MDPartsDatabase.ImportParts` 写部件库（请在 EPLAN 部件管理界面导入，检索请用 `eplan_eng_parts_search_mdb`）
- 二维码放置（`QRCode`）、角度标注（`DimensionItem.CreateAngular`）、`Location.Remove` 及 `CableUnit`/`DaisyChain` 等 2024+ 新增对象类型。
