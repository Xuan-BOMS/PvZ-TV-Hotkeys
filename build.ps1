$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location -LiteralPath $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'build'))
    $common=@('/nologo','/platform:x64','/optimize+','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
    & $compiler @common /out:build\MakeIcon.exe Theme.cs MakeIcon.cs
    if($LASTEXITCODE){throw 'Icon generator build failed'}
    & .\build\MakeIcon.exe build\hotkeys.ico
    if($LASTEXITCODE){throw 'Icon build failed'}
    & $compiler @common /target:winexe /win32manifest:app.manifest /win32icon:build\hotkeys.ico /out:build\PvZTVHotkeys.exe /r:System.Runtime.Serialization.dll /resource:NOTICE.txt,NOTICE.txt /resource:LICENSE,LICENSE Metadata.cs Core.cs Hotkeys.cs App.cs MainView.cs Theme.cs
    if($LASTEXITCODE){throw 'App build failed'}
    Get-Item -LiteralPath 'build\PvZTVHotkeys.exe' | Select-Object Name,Length
} finally {Pop-Location}
