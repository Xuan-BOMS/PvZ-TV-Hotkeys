param([string]$GameRoot)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'build'))
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /out:build\Probe.exe /r:System.Runtime.Serialization.dll Core.cs Hotkeys.cs Probe.cs
    if($LASTEXITCODE){throw 'Probe build failed'}
    $options=@()
    if($GameRoot){$options+=(Resolve-Path -LiteralPath $GameRoot).Path}
    & .\build\Probe.exe @options
    if($LASTEXITCODE){throw 'Regression checks failed'}
} finally {Pop-Location}
