# 牢许压缩

牢许压缩是一款给 Windows 用的“空城计”压缩工具。它把选中的文件和文件夹打成标准 ZIP，保留文件名、扩展名、目录层级和空文件夹。**解压后，每个文件都是 0 字节。** 打包过程保留源文件，ZIP 只适合展示目录结构，无法用来恢复正文。

例如，打包一个 111 KB 的 `00 - Review Index.pdf`，解压后仍会得到同名 PDF。资源管理器可以按扩展名显示 PDF 图标，但文件里没有可供阅读器打开的页面。

## 快速开始

1. 在 Windows x64 上安装 **.NET 10 桌面运行时（Windows Desktop Runtime x64）**。
2. 下载并解压本仓库，或使用 Git 克隆仓库。打开 [程序目录](bin/Release/net10.0-windows/)，保留目录内的配套文件，双击 **牢许压缩.exe**。
3. 将文件和文件夹一起拖入窗口，也可以用 **添加文件…** 和 **添加文件夹…** 多次添加。
4. 点击 **开始压缩…**，选择新的 ZIP 保存路径。完成弹窗会显示生成位置。可将 ZIP 解压到空目录查看效果。

## Windows 11 右键菜单（可选）

把仓库放在准备长期保留的位置，在仓库根目录打开 PowerShell，运行以下命令，为当前用户注册 **使用牢许压缩**。随仓库提供的是未签名的 x64 菜单扩展，注册时使用 `-AllowUnsigned`。

```powershell
$appDir = (Resolve-Path '.\bin\Release\net10.0-windows').Path
Add-AppxPackage -Path '.\bin\Release\LaoXuMenu.msix' -ExternalLocation $appDir -AllowUnsigned
```

在资源管理器中选中一个或多个文件、文件夹，右键点击 **使用牢许压缩**，选中的项目会一起载入窗口。要移除菜单扩展，可运行：

```powershell
Get-AppxPackage -Name LaoXu.Compression.Menu | Remove-AppxPackage
```

## 从源码运行

安装 .NET 10 SDK 后，在仓库根目录启动 Windows Forms 主程序：

```powershell
dotnet run --project .\LaoXu.csproj
```

窗口与 ZIP 写入逻辑位于 [Program.cs](Program.cs)，资源管理器菜单扩展的 C++ 实现和注册清单位于 [Shell](Shell/)。
