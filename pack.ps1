param([string]$GameRoot,[switch]$TestInstall)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    & .\build.ps1
    & .\test-ui.ps1
    & .\check.ps1 -GameRoot $GameRoot
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $app=Join-Path $PSScriptRoot 'build\PvZTVHotkeys.exe'
    $setup=Join-Path $PSScriptRoot 'build\PvZTVHotkeys-Setup.exe'
    $hash=(Get-FileHash -LiteralPath $app -Algorithm SHA256).Hash
    $digest='namespace TVHotkeys.Setup {static partial class SetupApp {internal const string AppHash="'+$hash+'";}}'
    $generated=Join-Path $PSScriptRoot 'build\Digest.cs'
    [IO.File]::WriteAllText($generated,$digest,[Text.Encoding]::ASCII)
    if([IO.File]::ReadAllText($generated) -cne $digest){throw 'Digest file verification failed'}
    $common=@('/nologo','/platform:x64','/optimize+','/codepage:65001','/win32manifest:app.manifest',
              '/win32icon:build\hotkeys.ico','/r:System.Windows.Forms.dll','/r:System.Drawing.dll',
              '/resource:build\PvZTVHotkeys.exe,PvZTVHotkeys.exe','/resource:NOTICE.txt,NOTICE.txt','/resource:LICENSE,LICENSE',
              'Metadata.cs','Setup.cs','Theme.cs','build\Digest.cs')
    & $compiler /target:winexe "/out:$setup" @common
    if($LASTEXITCODE){throw 'Setup build failed'}
    $assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($setup))
    $stream=$assembly.GetManifestResourceStream('PvZTVHotkeys.exe')
    $sha=[Security.Cryptography.SHA256]::Create()
    try {
        if([BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') -cne $hash){throw 'Payload mismatch'}
    } finally {$stream.Dispose();$sha.Dispose()}
    if($TestInstall){
        & $compiler /main:InstallProbe /out:build\InstallProbe.exe @common Setup-install-test.cs
        if($LASTEXITCODE){throw 'Install test build failed'}
        & .\build\InstallProbe.exe $setup
        if($LASTEXITCODE){throw 'Install test failed'}
    }
    $release=Join-Path $PSScriptRoot 'release'
    [void][IO.Directory]::CreateDirectory($release)
    $sums=foreach($path in @($app,$setup)){
        $target=Join-Path $release ([IO.Path]::GetFileName($path))
        Copy-Item -LiteralPath $path -Destination $target -Force
        $sum=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
        if((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -cne $sum){throw 'Release file mismatch'}
        $sum+'  '+[IO.Path]::GetFileName($path)
    }
    $manifest=Join-Path $release 'SHA256SUMS.txt'
    [IO.File]::WriteAllLines($manifest,[string[]]$sums,[Text.Encoding]::ASCII)
    if(Compare-Object $sums ([IO.File]::ReadAllLines($manifest))){throw 'Release checksums mismatch'}
    $sums
} finally {Pop-Location}
