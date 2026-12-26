# EPLAN Electric P8 2.9 SP1 — Fused MCP & Engineering Skill (`eplan29-mcp`)

专为 **EPLAN Electric P8 2.9 SP1 (x64, `2.9.4.14642`)** 深度定制的三库融合 MCP 服务与工业电气制图技能套件，在一套统一架构内同时提供 **135 个实时安全交互工具** + **10 个离线工程流水线工具** + **2.9 实战避坑规范与质检门禁脚本**。

---

## 一、三库融合来源与架构

| 来源仓库 | 融合内容 | 本机 2.9 SP1 关键适配 |
| :--- | :--- | :--- |
| [`asckye/eplan-mcp`](https://github.com/asckye/eplan-mcp) | 135 个实时安全交互 MCP 工具（项目/页/符号/设备/连线/审图/报表/导出、R1–R9 防碰撞、单步 `Ctrl+Z` 撤销、真实项目写入审批弹窗） | 迁移 Host 至 `.NET 9`、Bridge 至 `.NET Framework 4.7.2`、锁定 `Newtonsoft.Json 6.0.8` 兼容 2.9.4 原生宿主、适配 2.9 API 差异，并**修补 2.9.4 `PropertyPlacement.GetBoundingBox()` 相对坐标偏移**（`EplanTextBounds.cs`） |
| [`SuperWater925/eplan-engineering-skill`](https://github.com/SuperWater925/eplan-engineering-skill) | 10 个 `eplan_eng_*` 离线工程流水线工具（R01 15 表进件模板与校验、本机 `.mdb` 部件库检索、EPLAN Data Portal 在线查号与 2D 宏核验、40 品牌针脚预设、R05 声明式 DSL 蓝图生成、PyMuPDF 红框视觉审图） | `EplanApiLauncher` / `EplanApiRuntime` 完整迁移至 EPLAN 2.9.4 API；新增 64 位 ODBC 只读 `.mdb` 检索脚本 `query_mdb_parts.py` |
| [`jkdodin2003/eplan-electrical-schematic-skill`](https://github.com/jkdodin2003/eplan-electrical-schematic-skill) | v2.2.0 EPLAN 2.7–2.9 实战避坑手册、客户老图与双层端子排重构防返工手册、出版级排版与报错码自修复字典，以及 5 个独立质检/辅助脚本 | 6 份专项手册集成至 `skill/eplan-mcp-router/references/`；`visual_qa_audit.py`、`page_manifest_gate.py`、`pdf_object_gate.py`、`make_gb_a3_frame.py`、`query_eplan_docs.py` 集成至 `engineering/scripts/gates/` |

---

## 二、目录结构

```text
eplan29-mcp/
├── eplan-mcp/                      # 145 工具 MCP 宿主 (.NET 9) + EPLAN 2.9 插件 & 离线桥 (.NET 4.7.2)
│   └── src/
│       ├── EplanMcp.Host/          # Stdio MCP 服务 (含 Tools/Engineering/EngineeringTools.cs)
│       ├── EplanMcp.Bridge.Eplan/  # EPLAN 2.9.4 GUI 插件 (含 Eplan29Compat.cs & EplanTextBounds.cs)
│       ├── EplanMcp.Bridge.Offline/# EPLAN 2.9.4 无界面离线桥
│       ├── EplanMcp.Bridge.Core/   # 共享核心逻辑与 R1-R9 布局检查引擎
│       └── EplanMcp.Contracts/     # 通信协议与数据结构
├── engineering/                    # 离线工程流水线与质检门禁
│   ├── api-kit-src/                # EPLAN 2.9.4 原生 DSL 生成与独立校验工具源码
│   ├── catalog/                    # 40 品牌针脚预设、IEC 符号速查与初选 BOM
│   ├── rules/                      # 视觉与原理图规则定义
│   ├── templates/                  # R01 / 蓝图模板
│   └── scripts/                    # R01/Data Portal/.mdb 检索与 gates/ 质检脚本
└── skill/
    └── eplan-mcp-router/           # 配套 Agent Skill 与 6 份 2.9 专项实战手册
```

---

## 三、环境要求与编译部署

### 前置依赖
- **EPLAN Electric P8 2.9 SP1 (x64, `2.9.4.x`)**，授权需包含 `APIExtension`、`ElectricP8`
- **.NET 9 SDK** + **.NET Framework 4.7.2 Developer Pack**
- **Python 3.12+**（用于离线脚本，推荐 `uv` 创建 `engineering/.venv` 并安装 `openpyxl`、`pymupdf`、`pyodbc`）
- **Microsoft Access Database Engine (64-bit ODBC)**（仅 `eplan_eng_parts_search_mdb` 检索 `.mdb` 部件库需要）

### 编译步骤
```powershell
# 1. 编译 145 工具 MCP Host、EPLAN 2.9 GUI 插件与离线桥
dotnet build .\eplan-mcp\src\EplanMcp.Host\EplanMcp.Host.csproj -c Release
dotnet build .\eplan-mcp\src\EplanMcp.Bridge.Eplan\EplanMcp.Bridge.Eplan.csproj -c Release
dotnet build .\eplan-mcp\src\EplanMcp.Bridge.Offline\EplanMcp.Bridge.Offline.csproj -c Release

# 2. 注册 EPLAN 2.9 GUI 插件
.\eplan-mcp\src\EplanMcp.Host\bin\Release\net9.0\eplanmcp.exe install-addin --variant "Electric P8"

# 3. 准备 Python 离线工程环境
uv venv .\engineering\.venv --python 3.12
uv pip install --python .\engineering\.venv\Scripts\python.exe openpyxl pymupdf pyodbc
```

### MCP 客户端配置示例（Stdio）
```json
{
  "mcpServers": {
    "eplan": {
      "command": "<你的路径>\\eplan29-mcp\\eplan-mcp\\src\\EplanMcp.Host\\bin\\Release\\net9.0\\eplanmcp.exe",
      "args": []
    }
  }
}
```

---

## 四、致谢与许可

本项目基于上述三份优秀开源项目进行面向 EPLAN Electric P8 2.9 SP1 的兼容性移植、Bug 修补与工作流整合，各原始组件保留其原有开源许可证与版权声明。
