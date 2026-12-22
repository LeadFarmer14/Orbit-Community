# Build a disposable source copy; no source in the checkout or resulting release
# is modified. Only calls at public OS-action sinks in Execute are intercepted.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$stage = Join-Path ([IO.Path]::GetTempPath()) ('OrbitLifecycleQC-'+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($stage)|Out-Null
try {
  Copy-Item (Join-Path $root 'src\*.cs') -Destination $stage
  $deck = Join-Path $stage 'Deck.cs'
  $source = [IO.File]::ReadAllText($deck)
  $begin = $source.IndexOf('void Execute(Tile t){',[StringComparison]::Ordinal)
  $end = $source.IndexOf('void EditTile(int n){',[StringComparison]::Ordinal)
  if($begin -lt 0 -or $end -le $begin){throw 'Action entry point changed; update and review the QC sink interception.'}
  $body = $source.Substring($begin,$end-$begin)
  $sinks = @(
    @('Process.Start(', 'QcStartProcess('),
    @('LaunchSpooner(t)', 'QcLaunchSpooner(t)'),
    @('GetForegroundWindow()', 'QcForegroundWindow()')
  )
  foreach($sink in $sinks){
    if(-not $body.Contains($sink[0])){throw ('Expected action sink not found: '+$sink[0])}
    $body = $body.Replace($sink[0],$sink[1])
  }
  if(-not [Regex]::IsMatch($body,'\bKey\(')){throw 'Expected key sink not found.'}
  $body=[Regex]::Replace($body,'\bKey\(','QcKey(')
  if($body.Contains('Process.Start(') -or $body.Contains('LaunchSpooner(t)') -or
      [Regex]::IsMatch($body,'\bKey\(')){
    # QcLaunchSpooner contains the old name as a suffix. Match exact calls below.
    if($body.Contains('Process.Start(') -or [Regex]::IsMatch($body,'\bLaunchSpooner\(t\)|\bKey\(')){throw 'Unintercepted external action sink.'}
  }
  $source=$source.Substring(0,$begin)+$body+$source.Substring($end)
  [IO.File]::WriteAllText($deck,$source,(New-Object Text.UTF8Encoding($true)))
  $exe=Join-Path $stage 'OrbitDeckLifecycleQc.exe'
  $csc=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
  $args=@('/nologo','/target:exe','/main:OrbitDeckLifecycleQc','/platform:x64','/codepage:65001',
    '/r:System.Management.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:Accessibility.dll',
    '/r:System.Runtime.Serialization.dll','/r:System.IO.Compression.dll',('/out:'+$exe),
    (Join-Path $stage '*.cs'),(Join-Path $PSScriptRoot 'DeckLifecycleQc.cs'))
  & $csc @args
  if($LASTEXITCODE -ne 0){throw 'QC compile failed.'}
  & $exe
  if($LASTEXITCODE -ne 0){throw 'Deck lifecycle QC failed.'}
} finally {
  Remove-Item $stage -Recurse -Force
}
