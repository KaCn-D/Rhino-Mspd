# Schrodinger

Windows Rhino 本体工具箱。一个 `Schrodinger.rhp` 注册命令，同名 `Schrodinger.rui` 提供 `Mspd` 工具列，统一通过 `.yak` 安装。

本分支是 **0.1.0-preview.1，Windows Rhino 实机待验收**。预览集成的功能与按钮：

| 工具 | Rhino 命令 | 来源 |
| --- | --- | --- |
| 局部装配间隙 | `_LocalAssemblyClearance` | `d07f0d6` |
| 双轨约束均分曲线 | `_RailTweenCurves` | `bc401ad` |
| 命名构造平面快切 | `_QuickCPlane` | `a387813` |

[下载入口](https://github.com/KaCn-D/Rhino-Mspd/releases/tag/schrodinger-v0.1.0-preview.1) · [安装与验收](docs/Windows-Acceptance.md) · [长期交付规则](AGENTS.md)

## 构建预览版

使用 .NET SDK 8.0.408、Python 3.12 和 `rhino3dm==8.17.0`：

```bash
python -m pip install rhino3dm==8.17.0
bash scripts/build-preview.sh
```

脚本在 `artifacts/` 生成一个 `.yak` 和验收样件 ZIP，运行原有测试并检查程序集中的命令、工具列与按钮宏。预览包采用 McNeel 公布的 Yak ZIP 容器格式。Windows Rhino 加载和工具列显示仍需实机测试。
