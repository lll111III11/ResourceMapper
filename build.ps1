$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if (-not $root) { $root = Split-Path -Parent $MyInvocation.MyCommand.Path }

$managedCandidates = @(
  'D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed',
  'C:\Program Files (x86)\Steam\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed',
  'C:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed'
)
$managed = $null
foreach ($p in $managedCandidates) {
  if (Test-Path (Join-Path $p 'LabApi.dll')) { $managed = $p; break }
}
if (-not $managed) { throw 'Managed folder with LabApi.dll not found; edit managedCandidates in build.ps1' }

$csc = @(Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" -ErrorAction SilentlyContinue)
if ($csc.Count -eq 0) { throw 'csc.dll not found; install a .NET SDK' }
$cscPath = $csc[0].FullName

$outDir = Join-Path $root 'dist'
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }
$out = Join-Path $outDir 'ResourceMapper.dll'

$refs = @(
  'mscorlib', 'netstandard', 'System', 'System.Core',
  'Assembly-CSharp', 'LabApi', 'CommandSystem.Core', '0Harmony',
  'UnityEngine.CoreModule', 'UnityEngine.AssetBundleModule',
  'UnityEngine.AudioModule', 'UnityEngine.ImageConversionModule',
  'Mirror', 'NorthwoodLib'
)

$srcs = @(Get-ChildItem -LiteralPath $root -Filter '*.cs' -File | Sort-Object Name)
if ($srcs.Count -eq 0) { throw 'no source files found' }

$argsList = @(
  $cscPath, '-noconfig', '-nostdlib+', '-target:library', '-warn:3',
  '-langversion:7.3', '-codepage:65001', "-out:$out", "-lib:$managed"
)
foreach ($r in $refs) { $argsList += "-r:$r.dll" }
foreach ($s in $srcs) { $argsList += $s.FullName }

Write-Host ("managed: " + $managed)
Write-Host ("source : " + (($srcs | ForEach-Object { $_.Name }) -join ', '))
& dotnet @argsList
if ($LASTEXITCODE -ne 0) { throw "compile failed (exit $LASTEXITCODE)" }

$dll = Get-Item -LiteralPath $out
Write-Host ("BUILD OK -> " + $dll.FullName + " (" + $dll.Length + " bytes)")
