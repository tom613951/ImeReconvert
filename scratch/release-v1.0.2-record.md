# ImeReconvert v1.0.2 发布记录

- 发布日期：2026-12-15
- Tag：`v1.0.2`
- Release：https://github.com/tom613951/ImeReconvert/releases/tag/v1.0.2

## 发行资产

| 文件 | 字节数 | SHA256 |
|---|---:|---|
| `ImeReconvert-v1.0.2-portable-win-x64.exe` | 107,976,068 | `28A18A177E855606FBB1D1AEB1265605DAEFE37A6BEBFF0D6FFFC4DD7253B113` |
| `ImeReconvert-v1.0.2-lite-win-x64.exe` | 449,727 | `500017A8BD806412520555857657B5FE44B93A85553D3A036D4DF5E1FDF7D5AD` |

## 打包与验证

- `dotnet publish ImeReconvert.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o .\dist`
- `dotnet publish ImeReconvert.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o .\dist-lite`
- 两包 `--self-test`：退出码 0，`SELF_TEST_PASS`
- 版本元数据：`Version=1.0.2`、`AssemblyVersion=1.0.2.0`、`FileVersion=1.0.2.0`
- 发布说明：`scratch/release-v1.0.2-notes.md`
