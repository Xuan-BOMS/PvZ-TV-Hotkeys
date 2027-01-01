$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location -LiteralPath $PSScriptRoot
try {
    & $compiler /nologo /platform:x64 /optimize+ /codepage:65001 /win32manifest:app.manifest /win32icon:build\hotkeys.ico /out:build\ViewTest.exe /main:TVHotkeys.ViewProbe /r:System.Runtime.Serialization.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll Core.cs Hotkeys.cs App.cs MainView.cs Theme.cs Probe.cs tests\ViewTest.cs
    if($LASTEXITCODE){throw 'View test build failed'}
    & .\build\ViewTest.exe
    if($LASTEXITCODE){throw 'Layout verification failed'}
} finally {Pop-Location}
