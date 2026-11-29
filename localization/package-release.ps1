<#
.SYNOPSIS
    把已汉化的 DLL 打成发布压缩包，命名与上游保持一致（DarkwoodCustomizer.zip，内层只有插件 DLL）。

.DESCRIPTION
    上游的 release 附件就是 `DarkwoodCustomizer.zip` → `amione.DarkwoodCustomizer.dll`，
    本分支沿用同一约定，方便直接对着 `BepInEx/plugins/` 解压。
    配置文件不进包（直接覆盖 cfg 会把玩家取值重置为默认），需要中文配置就覆盖安完再跑 apply-zh.ps1。

    传入 -UpstreamDll 时会先用汉化表重打一遍该 DLL，与 dist 里的成品比对哈希，不一致就报错，
    防止把旧成品错发到新版本。

.EXAMPLE
    .\package-release.ps1
    # 打包 dist\amione.DarkwoodCustomizer.dll

.EXAMPLE
    .\package-release.ps1 -UpstreamDll "D:\dwl\amione.DarkwoodCustomizer.dll"
    # 先校验这是该上游 DLL 的正确汉化结果，再打包
#>
param(
    [string]$Dll = "",
    [string]$OutDir = "",
    [string]$UpstreamDll = "",
    [string]$GameManaged = "",
    [string]$BepInExCore = ""
)

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path $here -Parent
if (-not $Dll) { $Dll = Join-Path $root "dist\amione.DarkwoodCustomizer.dll" }
if (-not $OutDir) { $OutDir = $root }
if (-not (Test-Path $Dll)) { Write-Host "[x] 找不到 DLL: $Dll" -ForegroundColor Red; exit 1 }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

if ($UpstreamDll) {
    if (-not (Test-Path $UpstreamDll)) { Write-Host "[x] 找不到上游 DLL: $UpstreamDll" -ForegroundColor Red; exit 1 }
    $parent = Split-Path (Split-Path $UpstreamDll -Parent) -Parent
    if (-not $BepInExCore) { $BepInExCore = Join-Path $parent "core" }
    if (-not $GameManaged) { $GameManaged = Join-Path $parent "Darkwood_Data\Managed" }
    if (Test-Path $BepInExCore) { $env:BEPINEX_CORE = $BepInExCore }
    if (Test-Path $GameManaged) { $env:GAME_MANAGED = $GameManaged }
    Write-Host "[*] 校验成品是否为该上游 DLL 的正确汉化结果"
    $project = Join-Path $here "patcher\zhpatch.csproj"
    & dotnet build $project -c Release -v q --nologo | Out-Null
    $exe = Get-ChildItem (Join-Path $here "patcher\bin\Release") -Recurse -Filter "zhpatch.dll" | Select-Object -First 1
    $tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("zhcheck-" + [guid]::NewGuid().ToString("N") + ".dll")
    & dotnet $exe.FullName apply $UpstreamDll $tmp --map (Join-Path $here "translations.tsv") | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Host "[x] 重打失败，见上方 UNUSED" -ForegroundColor Red; exit 1 }
    $a = (Get-FileHash $tmp -Algorithm SHA256).Hash
    $b = (Get-FileHash $Dll -Algorithm SHA256).Hash
    Remove-Item $tmp -Force
    if ($a -ne $b) {
        Write-Host "[x] dist 里的 DLL 不是该上游 DLL 的汉化结果（哈希不符）" -ForegroundColor Red
        Write-Host "    上游重打: $a" -ForegroundColor DarkGray
        Write-Host "    包里成品: $b" -ForegroundColor DarkGray
        exit 1
    }
    Write-Host "[ok] 校验通过" -ForegroundColor Green
}

$stage = Join-Path ([System.IO.Path]::GetTempPath()) ("zhpkg-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $stage | Out-Null
Copy-Item $Dll (Join-Path $stage "amione.DarkwoodCustomizer.dll")

$zip = Join-Path $OutDir "DarkwoodCustomizer.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage "amione.DarkwoodCustomizer.dll") -DestinationPath $zip
Remove-Item $stage -Recurse -Force

$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
$size = (Get-Item $zip).Length
Write-Host ""
Write-Host "[ok] $zip"
Write-Host "     大小: $size 字节"
Write-Host "     SHA256: $hash"
Write-Host ""
Write-Host "发布: gh release create <tag> `"$zip`" --title ... --notes ...（把上面的 SHA256 贴进说明）"
