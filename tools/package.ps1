# 只分发可执行文件、PCK、自包含库、说明与许可。测试数据和工具链均不进入压缩包。
[CmdletBinding()]
param([string]$Name = 'OverlapTokyo-M0-win64.zip')
$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    if ($Name -ne [IO.Path]::GetFileName($Name) -or !$Name.EndsWith('.zip')) { throw '请使用 zip 文件名' }
    $target = Join-Path out $Name
    if (Test-Path -LiteralPath $target) { throw "目标已存在，请指定新文件名 $target" }
    $runtime=Get-Content out/data_Tokyo_windows_x86_64/Tokyo.runtimeconfig.json -Raw | ConvertFrom-Json
    $version=($runtime.runtimeOptions.includedFrameworks | Where-Object name -eq 'Microsoft.NETCore.App').version
    if (!$version) { throw '无法判定自包含运行库版本' }
    $src = ".tools/packages/microsoft.netcore.app.runtime.win-x64/$version"
    New-Item -ItemType Directory -Force out/notices/dotnet | Out-Null
    Copy-Item -LiteralPath "$src/LICENSE.TXT","$src/THIRD-PARTY-NOTICES.TXT" -Destination out/notices/dotnet
    Copy-Item -LiteralPath notices/Godot -Destination out/notices -Recurse -Force
    Copy-Item -LiteralPath docs/Play.txt -Destination out
    Compress-Archive -LiteralPath out/Tokyo.exe,out/Tokyo.pck,out/data_Tokyo_windows_x86_64,out/notices,out/Play.txt -DestinationPath $target
    Get-FileHash -LiteralPath $target
}
finally { Pop-Location }
