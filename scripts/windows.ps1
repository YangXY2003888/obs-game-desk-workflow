param([Parameter(Mandatory = $true)][string] $Project, [switch] $Check)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dir = (Resolve-Path -LiteralPath $Project).Path
$allowed = (Resolve-Path -LiteralPath (Join-Path $root 'out')).Path + '\'
if (-not $dir.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase)) { throw 'Use an output directory under out.' }
$cc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$target = Join-Path $dir 'GameDesk'
$web = Join-Path $dir 'web'
if (-not (Test-Path -LiteralPath $cc -PathType Leaf)) { throw 'The .NET Framework compiler is required.' }
$source = @('Audio','Bridge','DeskControls','Envelope','Host','Input','Voice') | ForEach-Object {
  Join-Path $root "runtime\src\$_.cs"
}
$embed = @('index.html','stage.html','ui.css','avatar.js','favicon.png') | ForEach-Object {
  "/resource:$web\$_,site.$_"
}
$flags = @('/nologo','/utf8output','/optimize+','/unsafe','/platform:x64','/codepage:65001','/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll')
& $cc @flags /target:winexe "/out:$target\GameDesk.exe" "/win32icon:$dir\desk.ico" @source @embed
if ($LASTEXITCODE -ne 0) { throw 'Windows build failed.' }
if ($Check) {
  foreach ($test in @('TestDesktop','TestRegistration','TestVoice','TestAudioPull','TestInput','TestPanel')) {
    $dest = Join-Path $target "$test.exe"
    & $cc @flags /target:exe /reference:System.Web.Extensions.dll /define:CHECK "/main:GameDesk.$test" "/out:$dest" @source @embed "$root\tests\$test.cs"
    if ($LASTEXITCODE -ne 0) { throw "Cannot compile $test" }
    & $dest
    if ($LASTEXITCODE -ne 0) { throw "Check failed for $test" }
  }
}
