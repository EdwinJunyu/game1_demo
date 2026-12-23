# 在项目内引导固定版本工具链，无需修改系统 PATH 或安装全局软件。
[CmdletBinding()]
param([switch]$Setup, [switch]$Release, [switch]$Smoke, [switch]$Staging)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $editor = '.tools/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64.exe'
    $url = 'https://github.com/godotengine/godot-builds/releases/download/4.7.2-stable/Godot_v4.7.2-stable_mono_'
    function Get-VerifiedArchive([string]$Link,[string]$Target,[string]$Hash,[string]$Algorithm='SHA256') {
        if (!(Test-Path -LiteralPath $Target)) {
            curl.exe -fLsS --retry 3 $Link -o $Target
            if ($LASTEXITCODE -ne 0) { throw "下载失败 $Target" }
        }
        if ((Get-FileHash -LiteralPath $Target -Algorithm $Algorithm).Hash -ne $Hash) {
            throw "校验失败，原文件已保留 $Target"
        }
    }
    if ($Setup) {
        New-Item -ItemType Directory -Force .tools/sdk | Out-Null
        if (!(Test-Path $editor)) {
            Get-VerifiedArchive ($url+'win64.zip') .tools/editor.zip 'a2a48473a7414c5f19fab690518caebb738c09ef9601f6bd2388676a7f53b3c0'
            tar.exe -xf .tools/editor.zip -C .tools
            if ($LASTEXITCODE -ne 0) { throw '引擎解压失败' }
        }
        if (!(Test-Path .tools/sdk/dotnet.exe)) {
            Get-VerifiedArchive 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-win-x64.zip' .tools/sdk.zip '0F6F74B00A3A610520F722AE54EF00FDD5039DF797EAE23F42ED705A0D7D156759CA4AEDBF888F5039D60D75E9A547E330E03E3F73A567A06C519FB09237C282' SHA512
            tar.exe -xf .tools/sdk.zip -C .tools/sdk
            if ($LASTEXITCODE -ne 0) { throw 'SDK 解压失败' }
        }
        if ($Release -and !(Test-Path .tools/templates/windows_release_x86_64.exe)) {
            Get-VerifiedArchive ($url+'export_templates.tpz') .tools/templates.tpz '92f8681e349ef1f90891b792da95e3b2b0bd1ed610b78018c58feb2d87e15a9d'
            tar.exe -xf .tools/templates.tpz -C .tools 'templates/windows_release_x86_64*'
            if ($LASTEXITCODE -ne 0) { throw '模板解压失败' }
        }
    }
    $env:DOTNET_ROOT = (Resolve-Path .tools/sdk).Path
    $env:PATH = "$env:DOTNET_ROOT;$env:PATH"
    $env:DOTNET_CLI_HOME = (Resolve-Path .tools).Path
    $env:NUGET_PACKAGES = Join-Path $env:DOTNET_CLI_HOME 'packages'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_NOLOGO = '1'
    # 不让编译服务在导出进程结束后继续持有后台作业。
    $env:UseSharedCompilation = 'false'
    dotnet run --project checks -c Release
    if ($LASTEXITCODE -ne 0) { throw '规则回归失败' }
    dotnet build game/Tokyo.csproj
    if ($LASTEXITCODE -ne 0) { throw '游戏编译失败' }

    function Invoke-EngineJob([string]$Exe,[string]$Arguments,[string]$Name) {
        $p=Start-Process -FilePath $Exe -ArgumentList $Arguments -WindowStyle Hidden -PassThru -RedirectStandardOutput ".tools/$Name.out" -RedirectStandardError ".tools/$Name.err"
        $p.WaitForExit()
        Get-Content ".tools/$Name.out" -Tail 5
        Get-Content ".tools/$Name.err"
        if ($p.ExitCode -ne 0 -or (Select-String -Path ".tools/$Name.err" -Pattern 'ERROR:')) {
            throw "$Name 失败，详见 .tools 目录日志"
        }
    }
    Invoke-EngineJob $editor '--headless --path game --import' 'import'
    # 压测会占用当前程序，允许将候选版本独立导出并跑相同的场景检查。
    $target=if($Staging){'out/staging'}else{'out'}
    if ($Release) {
        New-Item -ItemType Directory -Force $target | Out-Null
        Invoke-EngineJob $editor "--headless --path game --export-release Windows ../$target/Tokyo.exe" 'export-win'
        if (!(Test-Path "$target/data_Tokyo_windows_x86_64/Tokyo.dll")) { throw '缺少自包含运行库' }
    }
    if ($Smoke) {
        Invoke-EngineJob "./$target/Tokyo.exe" '--audio-driver Dummy -- --smoke' 'smoke'
        if (!(Select-String .tools/smoke.out -Pattern 'M5 lab=True overtime=True isolated=True')) { throw '测试模式隔离失败' }
        if (!(Select-String .tools/smoke.out -Pattern 'M4 menus=True rates=True casting=True evolution=True')) { throw '双角色菜单回归失败' }
        if (!(Select-String .tools/smoke.out -Pattern 'M4 ledger=True wear=True repair=True')) { throw '结算与基地维修未通过' }
        if (!(Select-String .tools/smoke.out -Pattern 'M4 slots=True resume=True projects=True supply=True')) { throw '存档与补给回归失败' }
        if (!(Select-String .tools/smoke.out -Pattern 'escaped=True restarted=True death=True cancelled=True abandoned=True')) { throw '场景回归未全部通过' }
        if ((Select-String -Path .tools/smoke.out -Pattern '^Input pad=(True|False) combo=True shortTap=True resume=True$' | Measure-Object).Count -ne 2) {
            throw '输入组合或暂停恢复失败'
        }
        if ((Select-String -Path .tools/smoke.out -Pattern '^Drill pad=(True|False) perfect=10/10 crossed=10/10$' | Measure-Object).Count -ne 2) {
            throw '双输入演练未完成'
        }
    }
}
finally {
    Pop-Location
}
