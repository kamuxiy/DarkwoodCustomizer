<#
.SYNOPSIS
    给 amione.DarkwoodCustomizer 打上简体中文补丁（DLL 字符串 + BepInEx 配置）。

.DESCRIPTION
    上游发布包与仓库 tag 并不一致，因此不重编译源码，而是用 Mono.Cecil 只替换
    程序集里的字符串字面量，逻辑与方法体保持发布版原样；配置文件只改分区名、
    键名和注释说明，所有取值原样保留。

    需要 .NET SDK 7 或更高版本（用于 dotnet run 编译打补丁工具）。
    运行前请关闭游戏，DLL 被占用时无法写入。

.EXAMPLE
    .\apply-zh.ps1
    # 使用默认的 Steam 路径

.EXAMPLE
    .\apply-zh.ps1 -DllPath "D:\Games\Darkwood\BepInEx\plugins\amione.DarkwoodCustomizer.dll" -ConfigPath "D:\Games\Darkwood\BepInEx\config\amione.DarkwoodCustomizer.cfg"
#>
param(
    [string]$DllPath = "C:\Program Files (x86)\Steam\steamapps\common\Darkwood\BepInEx\plugins\amione.DarkwoodCustomizer.dll",
    [string]$ConfigPath = "",
    [string]$OutDir = "",
    [switch]$DllOnly,
    [switch]$ConfigOnly,
    [string]$GameManaged = ""
)

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$map = Join-Path $here "translations.tsv"

function Fail($msg) { Write-Host "[x] $msg" -ForegroundColor Red; exit 1 }
function Step($msg) { Write-Host "[*] $msg" -ForegroundColor Cyan }

if (-not (Test-Path $map)) { Fail "找不到 translations.tsv" }
if (-not $DllPath -or -not (Test-Path $DllPath)) { Fail "找不到插件 DLL: $DllPath（用 -DllPath 指定）" }
if (-not $ConfigPath) { $ConfigPath = Join-Path (Split-Path (Split-Path $DllPath -Parent) -Parent) "config\amione.DarkwoodCustomizer.cfg" }

if (Get-Process Darkwood -ErrorAction SilentlyContinue) { Fail "游戏正在运行，请先退出游戏" }

if (-not $OutDir) { $OutDir = Join-Path $here ("build-" + (Get-Date -Format "yyyyMMdd-HHmmss")) }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$work = Join-Path $OutDir "patched"
New-Item -ItemType Directory -Force -Path $work | Out-Null
$srcDllCopy = Join-Path $OutDir "amione.DarkwoodCustomizer.dll.orig"
Copy-Item $DllPath $srcDllCopy -Force
if (Test-Path $ConfigPath) { Copy-Item $ConfigPath (Join-Path $OutDir "amione.DarkwoodCustomizer.cfg.orig") -Force }

$env:BEPINEX_CORE = Join-Path (Split-Path (Split-Path $DllPath -Parent) -Parent) "core"
$env:GAME_MANAGED = if ($GameManaged) { $GameManaged } else { Join-Path (Split-Path (Split-Path $DllPath -Parent) -Parent) "Darkwood_Data\Managed" }

$project = Join-Path $here "patcher\zhpatch.csproj"

if (-not $ConfigOnly) {
    Step "构建补丁工具"
    & dotnet build $project -c Release -v q --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) { Fail "补丁工具编译失败" }
    $exe = Get-ChildItem (Join-Path $here "patcher\bin\Release") -Recurse -Filter "zhpatch.dll" | Select-Object -First 1
    if (-not $exe) { Fail "找不到编译产物" }

    $outDll = Join-Path $work "amione.DarkwoodCustomizer.dll"
    Step "给 DLL 打中文补丁"
    & dotnet $exe.FullName apply $srcDllCopy $outDll --map $map
    if ($LASTEXITCODE -ne 0) { Fail "DLL 打补丁失败（见上方 UNUSED 列表，通常意味着上游改了文案）" }
}

if (-not $DllOnly) {
    if (-not (Test-Path $ConfigPath)) {
        Write-Host "[!] 未找到配置文件，跳过（首次启动游戏后会自动生成）" -ForegroundColor Yellow
    } else {
        $outCfg = Join-Path $work "amione.DarkwoodCustomizer.cfg"
        Step "翻译配置分区名、键名与说明"
        & dotnet $exe.FullName cfg (Join-Path $OutDir "amione.DarkwoodCustomizer.cfg.orig") $outCfg --map $map
        if ($LASTEXITCODE -ne 0) { Write-Host "[!] 有未翻译的配置键，见上方 UNMAPPED-KEY（已写出结果）" -ForegroundColor Yellow }
    }
}

Step "写回游戏目录"
if (-not $ConfigOnly) { Copy-Item (Join-Path $work "amione.DarkwoodCustomizer.dll") $DllPath -Force }
if (-not $DllOnly -and (Test-Path (Join-Path $work "amione.DarkwoodCustomizer.cfg"))) { Copy-Item (Join-Path $work "amione.DarkwoodCustomizer.cfg") $ConfigPath -Force }

Write-Host ""
Write-Host "[ok] 已汉化完成" -ForegroundColor Green
Write-Host "     原文件备份在: $OutDir"
Write-Host "     上游戏按 F2 查看自定义面板；改动随插件更新会失效，更新后重跑本脚本即可。"
