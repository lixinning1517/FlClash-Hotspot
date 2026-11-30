# 热点代理开关

安卓手机上的 FlClash 提供局域网代理，Windows 热点代理开关负责按 Wi-Fi 名称开启或关闭手动代理。电脑连上目标热点时会使用 Windows 已保存的代理地址和端口。切到其他 Wi-Fi、关闭 Wi-Fi 或仅使用网线时，手动代理会关闭。

![使用示例热点的主窗口](docs/preview.png)

## 下载

- 安卓手机从 [FlClash 官方发布页](https://github.com/chen08209/FlClash/releases/tag/v0.9.5) 下载适合设备架构的 APK。多数安卓手机使用 `android-arm64.apk`。
- Windows 10 或 11 在本仓库 Releases 找带有 `proxy-switch-v` 标签的版本，下载 `ProxySwitch-*.msi`。安装向导在「目标文件夹」页提供「更改」按钮。

## 联合配置

1. 手机上打开 FlClash，导入自己的配置并启动代理。在首页「内网 IP」卡片打开「局域网代理」，记下显示的端口。部分版本也能在「常规」里修改局域网代理和混合端口。
2. 手机开启热点，电脑连接该热点。Windows 可用 `ipconfig` 查看当前 Wi-Fi 的「默认网关」IPv4 地址，这是手机作为热点时可供电脑访问的地址。
3. 在电脑开始菜单打开「热点代理开关」，点「Windows 代理设置」，填写上一步的地址和手机 FlClash 的混合端口。保存后，在程序的「目标热点」行点「更换…」并选择「使用当前 Wi-Fi」，最后开启「按热点自动切换」。
4. 用浏览器打开需要代理的网站。若电脑无法连上手机代理，可运行 `Test-NetConnection -ComputerName <手机热点网关IPv4> -Port <混合端口>`，确认 `TcpTestSucceeded`。如果连接失败，检查手机端代理是否仍在运行、局域网代理是否开启，以及端口和当前热点网关是否填对。

连上热点后，FlClash 需要继续运行。浏览器等采用系统代理的应用会使用这组设置。

## 使用

- 双击 `ProxySwitch.exe` 打开主窗口。在「目标热点」一行点「更换…」可修改目标名称，也可以从当前连接填入。开启「按热点自动切换」后，程序约每 4 秒核对一次。名称区分大小写，支持中文和空格。
- 自动模式下，关闭窗口会收进任务栏托盘。单击托盘图标查看当前 Wi-Fi 和代理状态。绿色对勾表示手动代理已开启，灰色横杠表示已关闭。
- 在主窗口点「暂停自动切换」后，可以用主按钮或单击托盘图标手动切换。托盘右键菜单可取消「登录后自动运行」或退出程序。暂停或退出会保留当时的代理状态。
- 手机的代理地址或端口变化时，点击「Windows 代理设置」更新。若系统中同时启用了自动配置脚本或自动检测，这些设置仍由 Windows 管理。

## 启用脚本

将 `Enable-HotspotProxy.ps1` 与 `ProxySwitch.exe` 放在同一个文件夹，在该目录的 PowerShell 中运行。

```powershell
.\Enable-HotspotProxy.ps1
```

脚本把程序放进当前用户的 `%LOCALAPPDATA%\Programs\ProxySwitch`。初次运行时会打开热点设置，保存后开始按热点切换。脚本默认设置登录后在托盘中运行，参数 `-SessionOnly` 可跳过添加启动项。个人热点设置保存在 `%LOCALAPPDATA%\ProxySwitch\hotspot.conf`。

## 网络识别

程序按实际连接的无线网络名称（SSID）匹配。多个 Wi-Fi 适配器同时连接时，只要有一个连上目标热点就开启。Wi-Fi 状态暂时无法读取时，程序显示原因，保留当前开关，随后重试。若提示需要权限，可在 Windows「设置 → 隐私和安全性 → 位置」检查相应选项。

## 源码和验证

在 Windows 上运行 `build.cmd test` 可用系统自带的 .NET Framework 编译器构建可执行文件并执行内存回归测试。测试覆盖热点、其他网络、断开、重连、手动开关、缺失地址、配置标志保留和系统调用失败。

运行 `build-installer.cmd "WiX 3 工具所在目录"` 可构建 MSI，输出到本目录的 `dist`。

GitHub 上的 ProxyTray 展示了托盘单击操作，Windows Proxy Toggler 展示了桌面快捷方式切换。此程序另外按 Wi-Fi 自动管理开关。[ProxyTray](https://github.com/Lingxi-Li/ProxyTray) · [Windows Proxy Toggler](https://github.com/ElectricRCAircraftGuy/Windows_Proxy_Toggler)

## 发布

可在 `Actions → Windows hotspot companion` 手动运行构建，或推送 `proxy-switch-v1.0.2` 这样的版本标签。工作流会执行测试，并产出 Windows MSI 和 SHA-256 校验文件。标签触发的工作流会将它们发布到 GitHub Releases，并附上 FlClash 官方 APK 的下载入口。

目前构建产物为未签名版本。准备使用 Authenticode 时，可在有公开版本后申请 SignPath Foundation。获批后可设置为同时签署 MSI 内的 `ProxySwitch.exe` 和 MSI 本身。[申请条件](https://signpath.org/terms) · [MSI 内外层签名示例](https://docs.signpath.io/artifact-configuration/examples)

## 开源许可

Windows 热点代理开关采用 [MIT 许可证](LICENSE)。FlClash 采用其上游 [GPL-3.0 许可证](../../LICENSE)。
